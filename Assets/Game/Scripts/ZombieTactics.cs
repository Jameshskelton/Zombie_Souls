using System;

namespace LastBlock
{
    // Only observations available in the world. No access to input, stamina or buffers.
    public readonly struct DuelObservation
    {
        public readonly float Distance, RadialSpeed, LateralSpeed;
        public readonly bool Recovering, LeapClear;
        public DuelObservation(float distance, float radial = 0, float lateral = 0,
            bool recovering = false, bool leapClear = true)
        {
            Distance = distance;
            RadialSpeed = radial;
            LateralSpeed = Math.Abs(lateral);
            Recovering = recovering;
            LeapClear = leapClear;
        }
    }

    public sealed class ZombieTactics
    {
        readonly int[] ready = new int[6];
        readonly int[] weights = new int[6];
        uint random;
        public StrikeKind Last { get; private set; }
        public StrikeKind Previous { get; private set; }
        public bool Exposed { get; private set; }
        public int ReadyAt { get; private set; }
        public string Reason { get; private set; }

        public void Reset(int seed, int reaction)
        {
            Array.Clear(ready, 0, ready.Length);
            random = seed == 0 ? 1u : unchecked((uint)seed);
            Last = Previous = StrikeKind.None;
            ReadyAt = Math.Max(1, reaction);
            Exposed = false;
            Reason = "Observing";
        }

        public static int Weight(StrikeKind kind, DuelObservation o)
        {
            if (o.Distance < .01f) return 0;
            bool circling = o.LateralSpeed > 1.3f;
            bool still = Math.Abs(o.RadialSpeed) < .45f && o.LateralSpeed < .45f;
            switch (kind)
            {
                case StrikeKind.Bite: return o.Distance<=1.06f ? 60 : 0;
                case StrikeKind.Sweep: return o.Distance <= 1.06f ? (circling ? 85 : 21) : 0;
                case StrikeKind.Swipe: return o.Distance <= 1.09f ? (o.Recovering ? 100 : 40) : 0;
                case StrikeKind.Overhead: return o.Distance <= 1.03f ? (still ? 60 : 8) : 0;
                case StrikeKind.JumpStrike:
                    return o.LeapClear && o.Distance >= 1.85f && o.Distance <= 3.25f
                        ? (o.RadialSpeed > .65f ? 90 : 28) : 0;
                default: return 0;
            }
        }

        // Integer xorshift keeps encounter replay independent of Unity's global RNG.
        int Draw(int limit)
        {
            random ^= random << 13;
            random ^= random >> 17;
            random ^= random << 5;
            return (int)(random % (uint)limit);
        }

        public StrikeKind Choose(int tick, DuelObservation o, MoveData[] moves, float aggression,DuelDamage injury=null)
        {
            if (tick < ReadyAt || aggression <= 0) return StrikeKind.None;
            int total = 0;
            Array.Clear(weights, 0, weights.Length);
            foreach (var move in moves)
            {
                if (move == null || (injury!=null && !injury.Allows(move))) continue;
                int i = (int)move.strikeKind;
                if (i == 0 || tick < ready[i] || weights[i] != 0) continue;
                int score = Weight(move.strikeKind, o);
                if (move.strikeKind == Last) score /= 5;
                else if (move.strikeKind == Previous) score /= 2;
                weights[i] = score;
                total += score;
            }
            if (total == 0) return StrikeKind.None;
            // At mid-range, closing on foot competes with leaping.
            int roll = Draw(total + (o.Distance >= 1.85f ? 65 : 0));
            if (roll >= total) return StrikeKind.None;
            for (int i = 1; i < weights.Length; i++)
            {
                roll -= weights[i];
                if (roll >= 0) continue;
                var kind = (StrikeKind)i;
                Reason = kind == StrikeKind.JumpStrike ? (o.RadialSpeed > .65f ? "Chase retreat" : "Close gap")
                    : kind == StrikeKind.Sweep && o.LateralSpeed > 1.3f ? "Catch circle"
                    : kind == StrikeKind.Swipe && o.Recovering ? "Punish recovery"
                    : kind == StrikeKind.Overhead ? "Committed slam" : "Close pressure";
                return kind;
            }
            return StrikeKind.None;
        }

        public void Commit(StrikeKind kind, int tick, int duration)
        {
            Previous = Last;
            Last = kind;
            ready[(int)kind] = tick + duration + (kind == StrikeKind.JumpStrike ? 240 : 55);
        }

        public void Recover(int tick, bool missed, float aggression, int reaction)
        {
            int pause = (int)((1 - Math.Clamp(aggression, 0f, 1f)) * 30);
            ReadyAt = tick + Math.Max(1, reaction) + pause + (missed ? 16 : 0);
            Exposed = missed;
            Reason = missed ? "Missed - exposed" : "Regroup";
        }
    }
}
