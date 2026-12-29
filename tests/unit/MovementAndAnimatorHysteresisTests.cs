using Gravebound.Actors;
using Xunit;

namespace Gravebound.Tests;

public class MovementAndAnimatorHysteresisTests
{
    [Theory]
    [InlineData(0.00f, false)]
    [InlineData(0.15f, false)]
    [InlineData(0.249f, false)]
    [InlineData(0.25f, true)]
    [InlineData(0.30f, true)]
    [InlineData(0.85f, true)]
    public void MovementHysteresis_IdleSingleClick_RespectsStartDeadzone(float flatDist, bool expected)
    {
        bool result = HeroController.MovementHysteresis.ShouldStartGroundMove(
            flatDist,
            isNavigating: false,
            isHoldRepath: false);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(0.20f, false)]
    [InlineData(0.30f, false)]
    [InlineData(0.379f, false)]
    [InlineData(0.38f, true)]
    [InlineData(0.65f, true)]
    public void MovementHysteresis_IdleHoldRepath_RequiresLargerThresholdToDefeatCameraCatchup(
        float flatDist,
        bool expected)
    {
        bool result = HeroController.MovementHysteresis.ShouldStartGroundMove(
            flatDist,
            isNavigating: false,
            isHoldRepath: true);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(0.20f, false, true)]
    [InlineData(0.20f, true, true)]
    [InlineData(0.151f, false, true)]
    [InlineData(0.15f, false, false)]
    [InlineData(0.10f, true, false)]
    public void MovementHysteresis_AlreadyNavigating_ContinuesUntilGroundStopDistance(
        float flatDist,
        bool isHoldRepath,
        bool expected)
    {
        bool result = HeroController.MovementHysteresis.ShouldStartGroundMove(
            flatDist,
            isNavigating: true,
            isHoldRepath: isHoldRepath);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void MovementHysteresis_ComputeTargetSpeed_RampsSmoothlyInSlowdownBand()
    {
        float stop = HeroController.MovementHysteresis.GroundStopDistance;
        float speedAtStop = HeroController.MovementHysteresis.ComputeTargetSpeed(5.0f, stop, stop);
        float speedNearStop = HeroController.MovementHysteresis.ComputeTargetSpeed(5.0f, stop + 0.10f, stop);
        float speedMidBand = HeroController.MovementHysteresis.ComputeTargetSpeed(5.0f, stop + 0.25f, stop);
        float speedFull = HeroController.MovementHysteresis.ComputeTargetSpeed(5.0f, stop + 0.50f, stop);

        Assert.Equal(0.0f, speedAtStop, 3);
        Assert.True(speedNearStop > 0.0f && speedNearStop < speedMidBand,
            $"Expected monotonic ramp: near={speedNearStop}, mid={speedMidBand}");
        Assert.True(speedMidBand < speedFull,
            $"Expected mid={speedMidBand} < full={speedFull}");
        Assert.Equal(5.0f, speedFull, 3);
    }

    [Fact]
    public void AnimatorHysteresis_SchmittTriggerAndMinRunHold_PreventsFlickering()
    {
        float holdTimer = 0.0f;

        // Stays Idle below EnterRunSpeed (0.65)
        Assert.False(HeroAnimator.AnimatorHysteresis.NextState(false, 0.20f, ref holdTimer, 0.016f));
        Assert.False(HeroAnimator.AnimatorHysteresis.NextState(false, 0.64f, ref holdTimer, 0.016f));

        // Enters Run at >= 0.65 and latches MinRunHoldDuration (0.16s)
        bool running = HeroAnimator.AnimatorHysteresis.NextState(false, 0.70f, ref holdTimer, 0.016f);
        Assert.True(running);
        Assert.Equal(HeroAnimator.AnimatorHysteresis.DefaultMinRunHoldDuration, holdTimer, 3);

        // Stays Run even if speed drops to 0 while holdTimer > 0
        running = HeroAnimator.AnimatorHysteresis.NextState(true, 0.0f, ref holdTimer, 0.08f);
        Assert.True(running);
        Assert.True(holdTimer > 0.0f);

        // Hold timer expires, but speed 0.30 is still above ExitRunSpeed (0.25) -> stays Run
        running = HeroAnimator.AnimatorHysteresis.NextState(true, 0.30f, ref holdTimer, 0.10f);
        Assert.True(running);
        Assert.Equal(0.0f, holdTimer, 3);

        // Once hold expired and speed <= ExitRunSpeed (0.25) -> transitions cleanly back to Idle
        running = HeroAnimator.AnimatorHysteresis.NextState(true, 0.25f, ref holdTimer, 0.016f);
        Assert.False(running);
    }

    [Fact]
    public void AnimatorHysteresis_SmoothSpeed_ConvergesWithoutOvershoot()
    {
        float smoothed = 0.0f;
        for (int i = 0; i < 30; i++)
        {
            smoothed = HeroAnimator.AnimatorHysteresis.SmoothSpeed(smoothed, 4.5f, 1.0f / 60.0f);
            Assert.InRange(smoothed, 0.0f, 4.5f);
        }

        Assert.True(smoothed > 4.4f, $"Expected convergence near 4.5, got {smoothed}");
        Assert.Equal(smoothed, HeroAnimator.AnimatorHysteresis.SmoothSpeed(smoothed, 0.0f, 0.0f), 4);
    }

    [Theory]
    [InlineData(0.0f, 0.75f)]
    [InlineData(2.0f, 0.75f)]
    [InlineData(3.4f, 1.00f)]
    [InlineData(5.0f, 1.4706f)]
    [InlineData(8.0f, 1.65f)]
    public void AnimatorHysteresis_ComputeRunSpeedScale_ClampsToExpectedBand(float speed, float expected)
    {
        float actual = HeroAnimator.AnimatorHysteresis.ComputeRunSpeedScale(speed);
        Assert.Equal(expected, actual, 3);
    }

    [Fact]
    public void AnimatorHysteresis_AttackCombo_AlternatesWithinWindowAndResetsAfterExpiry()
    {
        double lastAttack = -10.0;
        int step = 0;

        step = HeroAnimator.AnimatorHysteresis.NextAttackComboStep(1.0, ref lastAttack, step);
        Assert.Equal(0, step); // First attack -> Sword_Regular_A

        step = HeroAnimator.AnimatorHysteresis.NextAttackComboStep(1.8, ref lastAttack, step);
        Assert.Equal(1, step); // Within 1.4s -> Sword_Regular_B

        step = HeroAnimator.AnimatorHysteresis.NextAttackComboStep(2.6, ref lastAttack, step);
        Assert.Equal(0, step); // Within 1.4s -> back to Sword_Regular_A

        step = HeroAnimator.AnimatorHysteresis.NextAttackComboStep(4.5, ref lastAttack, step);
        Assert.Equal(0, step); // > 1.4s idle gap -> resets to Sword_Regular_A
    }

    [Fact]
    public void AnimatorHysteresis_ResetLocomotionState_PreventsPhantomRunAfterPostRunOneShot()
    {
        float smoothed = 0.0f;
        float holdTimer = 0.0f;
        bool isRunning = false;
        const float dt = 1.0f / 60.0f;

        // Run at 5.0 m/s until smoothed speed saturates near 5.0 and running is active
        for (int i = 0; i < 30; i++)
        {
            smoothed = HeroAnimator.AnimatorHysteresis.SmoothSpeed(smoothed, 5.0f, dt);
            isRunning = HeroAnimator.AnimatorHysteresis.NextState(isRunning, smoothed, ref holdTimer, dt);
        }

        Assert.True(isRunning);
        Assert.True(smoothed > 4.9f, $"Expected smoothed speed near 5.0, got {smoothed}");

        // Enter / finish one-shot (Attack, Cleave, or Dash) -> must zero smoothedSpeed too
        HeroAnimator.AnimatorHysteresis.ResetLocomotionState(ref isRunning, ref smoothed, ref holdTimer);
        Assert.False(isRunning);
        Assert.Equal(0.0f, smoothed);
        Assert.Equal(0.0f, holdTimer);

        // Next frames with Hero stationary (rawSpeed = 0): zero phantom Jog_Fwd
        for (int i = 0; i < 30; i++)
        {
            smoothed = HeroAnimator.AnimatorHysteresis.SmoothSpeed(smoothed, 0.0f, dt);
            isRunning = HeroAnimator.AnimatorHysteresis.NextState(isRunning, smoothed, ref holdTimer, dt);
            Assert.False(isRunning);
            Assert.Equal(0.0f, smoothed, 4);
        }
    }

    [Fact]
    public void AnimatorHysteresis_ResetLocomotionState_AllowsImmediateRunIfMovingAfterOneShot()
    {
        float smoothed = 5.0f;
        float holdTimer = 0.16f;
        bool isRunning = true;
        const float dt = 1.0f / 60.0f;

        HeroAnimator.AnimatorHysteresis.ResetLocomotionState(ref isRunning, ref smoothed, ref holdTimer);

        // If player keeps holding move at 5.0 m/s when one-shot finishes, first frame crosses EnterRunSpeed (0.65)
        smoothed = HeroAnimator.AnimatorHysteresis.SmoothSpeed(smoothed, 5.0f, dt);
        isRunning = HeroAnimator.AnimatorHysteresis.NextState(isRunning, smoothed, ref holdTimer, dt);

        Assert.True(smoothed >= HeroAnimator.AnimatorHysteresis.DefaultEnterRunSpeed,
            $"Expected immediate recovery above EnterRunSpeed, got {smoothed}");
        Assert.True(isRunning);
    }

    [Theory]
    [InlineData(1.00f, 0.0f, 0.1f, false)]   // Flat ground
    [InlineData(0.75f, 1.5f, 0.3f, false)]   // Gentle walkable hillside
    [InlineData(0.55f, 2.0f, 0.4f, false)]   // Boundary walkable slope
    [InlineData(0.68f, 5.5f, 0.5f, false)]   // Elevated walkable ramp/road on NavMesh
    [InlineData(0.95f, 0.5f, 3.5f, false)]   // Low ground near edge (below height delta threshold)
    [InlineData(0.54f, 0.5f, 0.2f, true)]    // Steep cliff face (< 0.55 normal.Y)
    [InlineData(0.15f, 2.0f, 0.5f, true)]    // Near-vertical rock wall
    [InlineData(-0.20f, 1.0f, 0.5f, true)]   // Underside/overhang normal
    [InlineData(0.92f, 4.5f, 2.6f, true)]    // High unwalkable foreground cliff top/shoulder
    public void MovementHysteresis_ShouldRejectTerrainClick_FiltersSteepAndUnwalkableCliffs(
        float hitNormalY,
        float hitHeightDeltaFromHero,
        float navClosestDistance,
        bool expectedReject)
    {
        bool rejected = HeroController.MovementHysteresis.ShouldRejectTerrainClick(
            hitNormalY,
            hitHeightDeltaFromHero,
            navClosestDistance);

        Assert.Equal(expectedReject, rejected);
    }
}
