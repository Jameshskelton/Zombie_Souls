using System;
using UnityEngine;

namespace LastBlock
{
    /// <summary>Phases of a data-driven combat action, measured in 60 Hz ticks.</summary>
    public enum MovePhase { Startup, Active, Recovery, Done }

    /// <summary>Which hand drives a punch volume.</summary>
    public enum StrikeHand { Left, Right }

    /// <summary>Zombie strike shape, selecting the procedural pose family.</summary>
    public enum StrikeKind { None, Sweep, Swipe, Overhead, JumpStrike, Bite }

    /// <summary>
    /// Data for one authored move. Timings are 60 Hz ticks counted from zero,
    /// matching the roadmap combat contract. Contact is resolved by sampling
    /// the striking hand pose once per tick while the move is Active.
    /// </summary>
    [Serializable]
    public sealed class MoveData
    {
        public string id = "move";
        public Swing swing;
        public float tracking = 1;
        [Min(1)] public int startupTicks = 6;
        [Min(1)] public int activeTicks = 3;
        [Min(1)] public int recoveryTicks = 12;
        [Min(0)] public float damage = 6;
        [Min(0)] public float staminaCost = 8;
        [Min(0)] public float fistRadius = 0.14f;
        public StrikeHand hand = StrikeHand.Right;
        /// <summary>Only deliberately timed multi-hit moves may strike a target twice.</summary>
        public bool allowMultiHit;
        [Min(1)] public int hitIntervalTicks = 6;
        /// <summary>Heavy or committed moves stagger the target on a hit.</summary>
        public bool stagger;
        public bool critical;
        /// <summary>Allow a roll cancel during the last 40% of recovery.</summary>
        public bool allowRollCancel;
        /// <summary>Forward travel shared between collision-constrained root and hips (metres).</summary>
        public float stepDistance;
        /// <summary>Zombie pose family for this move; None for fist punches.</summary>
        public StrikeKind strikeKind;
        public bool IsStagger => stagger;
        public int TotalTicks => startupTicks + activeTicks + recoveryTicks;
        public MovePhase PhaseAt(int tick) =>
            tick < startupTicks ? MovePhase.Startup :
            tick < startupTicks + activeTicks ? MovePhase.Active :
            tick < TotalTicks ? MovePhase.Recovery : MovePhase.Done;
    }

    /// <summary>Shared 60 Hz combat constants and pure tick rules.</summary>
    public static class CombatMath
    {
        public const float TickRate = 60f;
        public const float TickDuration = 1f / TickRate;
        public const int BufferTicks = 7; // 120 ms at 60 Hz, rounded down.
        public const int RollTotalTicks = 36;

        public static float RollFraction(int tick)
        {
            float t = (float)tick / RollTotalTicks;
            return t * (2 - t);
        }

        public static int Advance(ref float accumulator, float dt)
        {
            accumulator += dt;
            int ticks = (int)(accumulator / TickDuration);
            accumulator -= ticks * TickDuration;
            return ticks;
        }
        public const int RollProtectedFirstTick = 5;
        public const int RollProtectedLastTick = 18;
        public static bool RollInvulnerableAt(int tick) =>
            tick >= RollProtectedFirstTick && tick <= RollProtectedLastTick;
        /// <summary>Max distance a sampled segment may travel before subdivision.</summary>
        public const float MaxSweepStep = 0.15f;
    }

    /// <summary>Scripted zombie attacks from the combat roadmap, in lab order.</summary>
    public static class ZombieMoves
    {
        public static MoveData[] Defaults() => new[]
        {
            new MoveData
            {
                id = "AnkleSweep", startupTicks = 36, activeTicks = 12, recoveryTicks = 42,
                damage = 10, staminaCost = 0, hand = StrikeHand.Right, fistRadius = .18f,
                strikeKind = StrikeKind.Sweep, stepDistance = .35f
            },
            new MoveData
            {
                id = "ChestSwipe", startupTicks = 24, activeTicks = 8, recoveryTicks = 32,
                damage = 12, staminaCost = 0, hand = StrikeHand.Right, fistRadius = .18f,
                strikeKind = StrikeKind.Swipe, stepDistance = .2f
            },
            new MoveData
            {
                id = "Overhead", startupTicks = 58, activeTicks = 7, recoveryTicks = 50,
                damage = 18, staminaCost = 0, hand = StrikeHand.Right, fistRadius = .2f,
                stagger = true, strikeKind = StrikeKind.Overhead, stepDistance = .3f
            },
            new MoveData
            {
                id = "JumpingStrike", startupTicks = 20, activeTicks = 6, recoveryTicks = 30,
                damage = 14, staminaCost = 0, hand = StrikeHand.Right, fistRadius = .18f,
                strikeKind = StrikeKind.JumpStrike
            }
        };
    }

    /// <summary>Built-in fist definitions used until an inspector override exists.</summary>
    public static class FistMoves
    {
        public static MoveData[] Defaults() => new[]
        {
            new MoveData
            {
                id = "Jab", startupTicks = 6, activeTicks = 3, recoveryTicks = 10,
                damage = 6, staminaCost = 8, hand = StrikeHand.Right,
                allowRollCancel = true, stepDistance = 0.08f
            },
            new MoveData
            {
                id = "Cross", startupTicks = 8, activeTicks = 3, recoveryTicks = 14,
                damage = 9, staminaCost = 10, hand = StrikeHand.Left,
                allowRollCancel = true, stepDistance = 0.12f
            },
            new MoveData
            {
                id = "HeavyHook", startupTicks = 14, activeTicks = 4, recoveryTicks = 24,
                damage = 16, staminaCost = 20, hand = StrikeHand.Right,
                stagger = true, allowRollCancel = false, stepDistance = 0.22f
            }
        };
    }
}
