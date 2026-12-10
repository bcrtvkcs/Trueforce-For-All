using TrueforceForAll.Core;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    public class WheelRangeChannelTests
    {
        [Fact]
        public void SupportsOnlyVerifiedClassicG923Pid()
        {
            Assert.True(WheelRangeChannel.SupportsHardwareRange(0xC266));
            Assert.False(WheelRangeChannel.SupportsHardwareRange(0xC26D));
            Assert.False(WheelRangeChannel.SupportsHardwareRange(0xC26E));
            Assert.False(WheelRangeChannel.SupportsHardwareRange(0xC272));
            Assert.False(WheelRangeChannel.SupportsHardwareRange(0xC268));
            Assert.False(WheelRangeChannel.SupportsHardwareRange(0xC276));
            Assert.False(WheelRangeChannel.SupportsHardwareRange(0));
        }

        [Fact]
        public void ClampDegreesEnforcesHardwareBounds()
        {
            Assert.Equal(40, WheelRangeChannel.ClampDegrees(0));
            Assert.Equal(40, WheelRangeChannel.ClampDegrees(-180));
            Assert.Equal(180, WheelRangeChannel.ClampDegrees(180));
            Assert.Equal(540, WheelRangeChannel.ClampDegrees(540));
            Assert.Equal(900, WheelRangeChannel.ClampDegrees(900));
            Assert.Equal(900, WheelRangeChannel.ClampDegrees(1080));
        }

        [Fact]
        public void BuildClassicRangeReportEncodesLittleEndianDegreesAndPadsToLength()
        {
            // 180 = 0x00B4 -> low 0xB4, high 0x00; G923 PS/PC MI_00 output report is 17 bytes.
            byte[] r180 = WheelRangeChannel.BuildClassicRangeReport(180, 17);
            Assert.Equal(17, r180.Length);
            Assert.Equal(0x00, r180[0]);
            Assert.Equal(0xF8, r180[1]);
            Assert.Equal(0x81, r180[2]);
            Assert.Equal(0xB4, r180[3]);
            Assert.Equal(0x00, r180[4]);
            for (int i = 5; i < r180.Length; i++) Assert.Equal(0x00, r180[i]);

            // 900 = 0x0384 -> low 0x84, high 0x03.
            byte[] r900 = WheelRangeChannel.BuildClassicRangeReport(900, 17);
            Assert.Equal(0x84, r900[3]);
            Assert.Equal(0x03, r900[4]);

            // Report length floors at 8 bytes.
            byte[] rShort = WheelRangeChannel.BuildClassicRangeReport(360, 4);
            Assert.Equal(8, rShort.Length);
            Assert.Equal(0x68, rShort[3]); // 360 = 0x0168
            Assert.Equal(0x01, rShort[4]);
        }

        [Fact]
        public void TrySetRangeReturnsUnsupportedForNonClassicPid()
        {
            Assert.Equal(WheelRangeChannel.Result.Unsupported,
                         WheelRangeChannel.TrySetRange(0xC272, 180, null));
        }
    }
}
