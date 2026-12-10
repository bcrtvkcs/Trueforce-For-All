using TrueforceForAll.Core;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    // The takeover soft lock's blend inputs (CSP's shape): where the band opens,
    // where it saturates, which way the wall points, and what speed does to it;
    // plus RaceRoom's axis mapping and the physical-sign helper.
    public class IRacingSoftLockTests
    {
        // A 540 degree lock-to-lock car: 270 per side.
        private const float Lock = 270f;
        private const float Pad = IRacingSoftLock.PaddingDeg / Lock;

        [Fact]
        public void NothingWellInsideTheLimit()
        {
            IRacingSoftLock.Compute(0.5f, 3f, Lock, 1f, out var amount, out var target);
            Assert.Equal(0f, amount);
            Assert.Equal(0f, target);
        }

        [Fact]
        public void BandOpensJustBeforeTheLimit()
        {
            // Closed at 1 - 0.2 pad, open a hair past it.
            IRacingSoftLock.Compute(1f - 0.2f * Pad - 0.001f, 0f, Lock, 1f, out var closed, out _);
            IRacingSoftLock.Compute(1f - 0.2f * Pad + 0.001f, 0f, Lock, 1f, out var open, out _);
            Assert.Equal(0f, closed);
            Assert.True(open > 0f && open < 0.1f);
        }

        [Fact]
        public void SaturatesPastTheBand()
        {
            IRacingSoftLock.Compute(1f + 1.8f * Pad + 0.001f, 0f, Lock, 1f, out var amount, out _);
            Assert.Equal(1f, amount);
        }

        [Fact]
        public void TargetFollowsTheSteerSign()
        {
            IRacingSoftLock.Compute(1.2f, 0f, Lock, 1f, out _, out var left);
            IRacingSoftLock.Compute(-1.2f, 0f, Lock, 1f, out _, out var right);
            Assert.Equal(1f, left);
            Assert.Equal(-1f, right);
        }

        [Fact]
        public void StrengthSetsTheWallOnceSpeedHasFaded()
        {
            // Past two band widths the speed term is gone: even a fast push
            // into the wall leaves the target at strength.
            IRacingSoftLock.Compute(1.2f, 5f, Lock, 0.5f, out _, out var target);
            Assert.Equal(0.5f, target, 3);
        }

        [Fact]
        public void LeavingTheWallEasesIt()
        {
            // Just past the limit and coming back out: the target drops below
            // strength so the wall lets go rather than shoving the wheel back.
            IRacingSoftLock.Compute(1.02f, -1f, Lock, 1f, out var amount, out var target);
            Assert.True(amount > 0f);
            Assert.True(target < 1f && target > 0f);
        }

        [Fact]
        public void PushingInHoldsTheWallAtReducedStrength()
        {
            // Speed in the wall's direction adds to a partial strength.
            IRacingSoftLock.Compute(1.02f, 1f, Lock, 0.5f, out _, out var target);
            Assert.True(target > 0.5f);
        }

        [Fact]
        public void StrengthClampsToFullScale()
        {
            IRacingSoftLock.Compute(1.2f, 0f, Lock, 3f, out _, out var target);
            Assert.Equal(1f, target);
        }

        [Fact]
        public void NoLockWithoutARange()
        {
            IRacingSoftLock.Compute(1.5f, 0f, 0f, 1f, out var amount, out var target);
            Assert.Equal(0f, amount);
            Assert.Equal(0f, target);
        }

        [Fact]
        public void R3ESteerMapsTheAxisOntoTheCarsLock()
        {
            // A 1080 degree wheel driving a 350 degree car (the Formula RaceRoom
            // 3): the car's lock sits at 350/1080 of the axis, and the full axis
            // is 3.09 of the lock.
            Assert.Equal(1080f / 350f, IRacingSoftLock.R3ESteer(1f, 350, 1080), 3);
            Assert.Equal(1f, IRacingSoftLock.R3ESteer(350f / 1080f, 350, 1080), 4);
            // Left of centre keeps the axis sign; the lock is then re-signed
            // from the physical wheel.
            Assert.Equal(-0.5f, IRacingSoftLock.R3ESteer(-0.25f, 540, 1080), 4);
            // A car whose rotation exceeds the wheel's never reaches its lock:
            // the full axis is still inside it, so no wall.
            Assert.True(IRacingSoftLock.R3ESteer(1f, 1080, 900) < 1f);
        }

        [Fact]
        public void R3ESteerIsNaNOnAutoOrUnusableRotation()
        {
            Assert.True(float.IsNaN(IRacingSoftLock.R3ESteer(0.5f, 350, 0)));     // Auto
            Assert.True(float.IsNaN(IRacingSoftLock.R3ESteer(0.5f, 350, -1)));    // N/A
            Assert.True(float.IsNaN(IRacingSoftLock.R3ESteer(0.5f, 350, 100)));   // below the game's own floor
            Assert.True(float.IsNaN(IRacingSoftLock.R3ESteer(0.5f, 0, 1080)));    // car rotation not filled
            Assert.True(float.IsNaN(IRacingSoftLock.R3ESteer(float.NaN, 350, 1080)));
        }

        [Fact]
        public void SignedByPhysicalPointsBackTowardCentre()
        {
            // Wheel physically right (positive on the HID axis): the lock pulls
            // left, negative, whatever sign the sim's own axis carried.
            Assert.Equal(-1.2f, IRacingSoftLock.SignedByPhysical(1.2f, 0.8f), 4);
            Assert.Equal(-1.2f, IRacingSoftLock.SignedByPhysical(-1.2f, 0.8f), 4);
            // Wheel physically left: the lock pulls right, positive, again
            // whatever sign the sim's axis carried.
            Assert.Equal(1.2f, IRacingSoftLock.SignedByPhysical(1.2f, -0.3f), 4);
            Assert.Equal(1.2f, IRacingSoftLock.SignedByPhysical(-1.2f, -0.3f), 4);
            // Unknown or centred physical position: no lock rather than a guess.
            Assert.Equal(0f, IRacingSoftLock.SignedByPhysical(1.2f, 0f));
            Assert.Equal(0f, IRacingSoftLock.SignedByPhysical(1.2f, float.NaN));
        }

        [Fact]
        public void InvLerpSatRunsBothWays()
        {
            Assert.Equal(0.5f, IRacingSoftLock.InvLerpSat(5f, 0f, 10f), 5);
            Assert.Equal(0.5f, IRacingSoftLock.InvLerpSat(5f, 10f, 0f), 5);
            Assert.Equal(1f, IRacingSoftLock.InvLerpSat(20f, 0f, 10f));
            Assert.Equal(0f, IRacingSoftLock.InvLerpSat(-1f, 0f, 10f));
        }

        [Fact]
        public void AxisEndStopIsZeroInsideStartThreshold()
        {
            IRacingSoftLock.ComputeAxisEndStop(0f, 1f, 0.94f, out var a0, out var t0);
            IRacingSoftLock.ComputeAxisEndStop(0.94f, 1f, 0.94f, out var aEdge, out var tEdge);
            IRacingSoftLock.ComputeAxisEndStop(-0.5f, 1f, 0.94f, out var aMid, out var tMid);
            Assert.Equal(0f, a0);
            Assert.Equal(0f, t0);
            Assert.Equal(0f, aEdge);
            Assert.Equal(0f, tEdge);
            Assert.Equal(0f, aMid);
            Assert.Equal(0f, tMid);
        }

        [Fact]
        public void AxisEndStopRampsLinearlyToFullLockAndHoldsPastIt()
        {
            IRacingSoftLock.ComputeAxisEndStop(0.97f, 1f, 0.94f, out var aHalf, out var tHalf);
            Assert.Equal(0.5f, aHalf, 3);
            Assert.Equal(1f, tHalf, 3);

            IRacingSoftLock.ComputeAxisEndStop(1.0f, 1f, 0.94f, out var aFull, out var tFull);
            Assert.Equal(1f, aFull, 4);
            Assert.Equal(1f, tFull, 4);

            // Clamped past 1.0 still holds full wall.
            IRacingSoftLock.ComputeAxisEndStop(-1.2f, 0.75f, 0.94f, out var aPast, out var tPast);
            Assert.Equal(1f, aPast, 4);
            Assert.Equal(-0.75f, tPast, 4);
        }

        [Fact]
        public void AxisEndStopFollowsAxisSignAndGuardsInvalidInputs()
        {
            IRacingSoftLock.ComputeAxisEndStop(0.99f, 0.8f, 0.94f, out var aPos, out var tPos);
            IRacingSoftLock.ComputeAxisEndStop(-0.99f, 0.8f, 0.94f, out var aNeg, out var tNeg);
            Assert.True(aPos > 0f && aNeg > 0f);
            Assert.Equal(0.8f, tPos, 4);
            Assert.Equal(-0.8f, tNeg, 4);

            IRacingSoftLock.ComputeAxisEndStop(float.NaN, 1f, 0.94f, out var aNan, out var tNan);
            Assert.Equal(0f, aNan);
            Assert.Equal(0f, tNan);

            IRacingSoftLock.ComputeAxisEndStop(1f, 3f, 0.94f, out _, out var tClamp);
            Assert.Equal(1f, tClamp, 4);
        }
    }
}
