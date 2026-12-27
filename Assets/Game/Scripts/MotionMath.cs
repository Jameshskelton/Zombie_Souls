using System;
using UnityEngine;

namespace LastBlock
{
    public static class MotionMath
    {
        public const int StepTicks = 18;
        public static float StepFraction(int tick)
        {
            float t = Math.Clamp((float)tick / StepTicks, 0, 1);
            return t * (2 - t);
        }

        public static float Damp(float rate, float dt) => 1f - MathF.Exp(-rate * dt);

        public static float JumpVelocity(float gravity, float height) => MathF.Sqrt(2 * gravity * height);

        // Shortest-axis stance lets a backward diagonal drive a reverse stride
        // instead of turning the survivor's back on the opponent.
        public static float Stance(float degrees)
        {
            if (degrees > 90) degrees -= 180;
            if (degrees < -90) degrees += 180;
            return Math.Clamp(degrees, -40, 40);
        }

        public static float SwitchScore(float dx, float dy, int direction)
        {
            if (direction * dx <= .001f) return float.PositiveInfinity;
            return Math.Abs(dx) + Math.Abs(dy) * .65f;
        }

        public static Vector3 CameraOffset(Vector3 lastStep, float remainder)
        {
            // Never predict a teleport. Collision queries still start at the true pivot.
            return lastStep.sqrMagnitude > .04f ? Vector3.zero
                : lastStep * Math.Clamp(remainder * CombatMath.TickRate, 0, 1);
        }
    }
}
