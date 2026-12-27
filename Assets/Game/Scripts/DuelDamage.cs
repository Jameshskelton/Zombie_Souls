using System;

namespace LastBlock
{
    // All durations are advancing combat ticks. Wounds persist for this life.
    public sealed class DuelDamage
    {
        public const int OpenTicks=108, CounterTicks=78, RegenDelay=96;
        public const float Stability=50, LimbThreshold=18;
        readonly float[] wounds=new float[6];
        int delay;
        public float Poise {get;private set;}=Stability;
        public int Opening {get;private set;}
        public bool Broken => Opening>0;
        public bool Disabled(BodyPart part) => part>=BodyPart.LeftArm && wounds[(int)part]>=LimbThreshold;
        public bool Crawling => Disabled(BodyPart.LeftLeg) && Disabled(BodyPart.RightLeg);
        public bool Limping => Disabled(BodyPart.LeftLeg) || Disabled(BodyPart.RightLeg);
        public bool NeedsBite => Crawling || Disabled(BodyPart.RightArm);
        public float Speed => Crawling ? .32f : Limping ? .62f : 1;
        public bool Allows(MoveData move)
        {
            if (move==null || Broken) return false;
            if (move.strikeKind==StrikeKind.Bite) return NeedsBite;
            if (NeedsBite) return false;
            bool both=move.strikeKind==StrikeKind.Overhead || move.strikeKind==StrikeKind.JumpStrike;
            if (both && (Disabled(BodyPart.LeftArm) || Disabled(BodyPart.RightArm))) return false;
            if (move.strikeKind==StrikeKind.JumpStrike && Limping) return false;
            return !Disabled(move.hand==StrikeHand.Right ? BodyPart.RightArm : BodyPart.LeftArm);
        }

        public static bool Perfect(int rollTick) => rollTick>=CombatMath.RollProtectedFirstTick &&
            rollTick<CombatMath.RollProtectedFirstTick+4 && CombatMath.RollInvulnerableAt(rollTick);
        public static float Amount(BodyPart part,float raw,bool critical,bool counter)
            => Math.Max(0,raw)*(part==BodyPart.Head ? 1.5f : 1)*(critical ? 2.25f : counter ? 1.75f : 1);
        public static int Stun(bool heavy,BodyPart part) => ImpactRules.StunTicks(heavy)+(part==BodyPart.Head ? 6 : 0);

        public void Apply(BodyPart part,float amount,bool heavy,bool critical)
        {
            if (amount<=0) return;
            if (part>=BodyPart.LeftArm) wounds[(int)part]+=amount;
            if (critical) { Recover(); return; }
            if (Broken) return;
            delay=RegenDelay;
            Poise=Math.Max(0,Poise-(heavy ? Math.Max(32,amount*1.5f) : Math.Max(11,amount)));
            if (Poise<=0) Opening=OpenTicks;
        }

        public void Tick()
        {
            if (Broken) { if (--Opening==0) Recover(); return; }
            if (delay>0) delay--;
            else Poise=Math.Min(Stability,Poise+.4f);
        }

        void Recover() { Opening=delay=0; Poise=Stability; }
        public void Reset() { Recover(); Array.Clear(wounds,0,wounds.Length); }
    }
}
