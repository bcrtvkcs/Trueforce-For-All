// Sets the hardware operating rotation range (lock-to-lock, in degrees) on
// supported Logitech wheels without G HUB.
//
// Classic Logitech protocol (Logitech G923 PlayStation/PC, PID 0xC266):
//   Output report on the Generic Desktop Joystick HID collection (MI_00,
//   UsagePage 0x01 / Usage 0x04, report ID 0x00, padded to the collection's
//   output report length — 17 bytes on G923 PS/PC):
//     [00, F8, 81, lowByte, highByte, 00, ...]
//   Same command as Linux hid-lg4ff (lg4ff_set_range_g25), hardware-verified
//   on Windows with G923 PS/PC (PID 0xC266).
//
// The setting is volatile in wheel RAM: unplugging or power-cycling the wheel
// restores its power-on default (900 degrees). The plugin re-applies the
// active game's configured range on wheel bring-up and on game switch, and
// restores 900 degrees when switching away to a game with no override.
//
// HID++ wheels (G923 Xbox 0xC26D/0xC26E, G PRO, RS50) use HID++ 0x8123 fn6
// SET_APERTURE instead of F8 81. That path is intentionally not written here
// until hardware-verified; SupportsHardwareRange returns false for them while
// the software end-of-range soft lock still works on every wheel.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HidSharp;

namespace TrueforceForAll.Core
{
    public static class WheelRangeChannel
    {
        public const int MinDegrees            = 40;
        public const int MaxDegrees            = 900;
        public const int DefaultRestoreDegrees = 900;

        /// <summary>G923 PlayStation/PC mode PID (classic F8 81 range command).</summary>
        public const ushort G923PsPcPid = 0xC266;

        private const byte CmdPrefix   = 0xF8;
        private const byte CmdSetRange = 0x81;

        private const ushort UsagePageGenericDesktop = 0x01;
        private static readonly HashSet<ushort> JoystickUsages =
            new HashSet<ushort> { 0x04 /*Joystick*/, 0x05 /*Gamepad*/, 0x08 /*Multi-axis*/ };

        public enum Result
        {
            Sent,
            Unsupported,
            NoDevice,
            Failed,
        }

        /// <summary>True when we have a hardware-verified HID range write for
        /// this wheel PID.</summary>
        public static bool SupportsHardwareRange(ushort pid) => pid == G923PsPcPid;

        /// <summary>Clamp a requested rotation range to the wheel's valid
        /// hardware bounds (40..900 degrees).</summary>
        public static int ClampDegrees(int degrees)
        {
            if (degrees < MinDegrees) return MinDegrees;
            if (degrees > MaxDegrees) return MaxDegrees;
            return degrees;
        }

        /// <summary>Build the classic Logitech F8 81 range output report
        /// (report ID 0x00 + 7-byte command, zero-padded to the collection's
        /// output report length).</summary>
        public static byte[] BuildClassicRangeReport(int degrees, int reportLen)
        {
            int d = ClampDegrees(degrees);
            int len = reportLen >= 8 ? reportLen : 8;
            var report = new byte[len];
            report[0] = 0x00;
            report[1] = CmdPrefix;
            report[2] = CmdSetRange;
            report[3] = (byte)(d & 0xFF);
            report[4] = (byte)((d >> 8) & 0xFF);
            return report;
        }

        /// <summary>Send the hardware operating range command to the connected
        /// wheel. Opens the joystick HID collection, writes one report, and
        /// closes the handle immediately so it never contends with the
        /// steering reader, LED channel, or DirectInput.</summary>
        public static Result TrySetRange(ushort pid, int degrees, Action<string> log)
        {
            if (!SupportsHardwareRange(pid))
                return Result.Unsupported;
            return TrySetClassicRange(pid, ClampDegrees(degrees), log);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Result TrySetClassicRange(ushort pid, int clamped, Action<string> log)
        {
            HidDevice chosen = null, firstNonAudio = null;
            try
            {
                foreach (var dev in DeviceList.Local.GetHidDevices(WheelDiscovery.LogitechVid, pid))
                {
                    string path = dev.DevicePath ?? string.Empty;
                    if (path.IndexOf("mi_02", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    if (SafeOutLen(dev) <= 0) continue;
                    if (firstNonAudio == null) firstNonAudio = dev;
                    if (chosen == null && IsJoystickCollection(dev)) chosen = dev;
                }
            }
            catch (Exception ex)
            {
                Log(log, $"enumeration failed: {ex.Message}");
                return Result.Failed;
            }

            if (chosen == null) chosen = firstNonAudio;
            if (chosen == null)
            {
                Log(log, $"no writable joystick HID collection found for PID 0x{pid:X4}.");
                return Result.NoDevice;
            }

            int outLen = Math.Max(8, SafeOutLen(chosen));
            byte[] report = BuildClassicRangeReport(clamped, outLen);
            try
            {
                using (var s = chosen.Open(new OpenConfiguration()))
                {
                    s.WriteTimeout = 250;
                    s.Write(report);
                }
                Log(log, $"set hardware rotation range to {clamped}° (PID 0x{pid:X4}, {outLen} bytes).");
                return Result.Sent;
            }
            catch (Exception ex)
            {
                Log(log, $"write failed ({clamped}°, PID 0x{pid:X4}): {ex.Message}");
                return Result.Failed;
            }
        }

        private static bool IsJoystickCollection(HidDevice dev)
        {
            try
            {
                var desc = dev.GetReportDescriptor();
                foreach (var item in desc.DeviceItems)
                {
                    foreach (uint usage in item.Usages.GetAllValues())
                    {
                        ushort page = (ushort)((usage >> 16) & 0xFFFF);
                        ushort id   = (ushort)(usage & 0xFFFF);
                        if (page == UsagePageGenericDesktop && JoystickUsages.Contains(id))
                            return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static int SafeOutLen(HidDevice d)
        {
            try { return d.GetMaxOutputReportLength(); } catch { return -1; }
        }

        private static void Log(Action<string> log, string msg)
        {
            try { log?.Invoke("[Range] " + msg); } catch { }
        }
    }
}
