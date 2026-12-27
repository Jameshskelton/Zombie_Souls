using UnityEngine;
using UnityEngine.InputSystem;

namespace LastBlock
{
    public enum ImpactWeight { Light, Heavy, Critical }

    public static class ImpactRules
    {
        public static ImpactWeight Weight(MoveData move) => move.critical ? ImpactWeight.Critical :
            move.stagger || move.swing==Swing.Lunge || move.strikeKind==StrikeKind.JumpStrike ?
                ImpactWeight.Heavy : ImpactWeight.Light;
        public static int StopTicks(ImpactWeight weight) => weight switch
            { ImpactWeight.Light=>3, ImpactWeight.Heavy=>5, _=>7 };
        public static int StunTicks(bool heavy) => heavy ? 24 : 12;
        public static float Displacement(ImpactWeight weight) => weight switch
            { ImpactWeight.Light=>.032f, ImpactWeight.Heavy=>.06f, _=>.08f };
        public static ImpactCue Material(Swing swing) => swing switch
        {
            Swing.Punch=>ImpactCue.Fist,
            Swing.Outward or Swing.Return or Swing.Slam=>ImpactCue.Wood,
            _=>ImpactCue.Steel
        };
        public static bool Winded(float fraction,bool already) => fraction<(already ? .32f : .20f);
    }

    public sealed class CombatImpact
    {
        readonly Survivor player;
        readonly ImpactAudio audio;
        readonly ImpactMarks marks;
        Gamepad motor;
        float rumble;
        public int Remaining {get;private set;}
        public int Wounds => marks.Count;
        public bool Breathing => audio.Breathing;
        public int Contacts {get;private set;}
        public int Swings {get;private set;}
        public int Misses {get;private set;}
        public ImpactCue LastCue {get;private set;}

        internal CombatImpact(Survivor owner)
        {
            player=owner;
            audio=new ImpactAudio(owner.gameObject);
            marks=new ImpactMarks(owner);
        }

        internal void AttackTick(MoveData move,int tick,bool connected,bool blocked)
        {
            if (tick==Mathf.Max(1,move.startupTicks-3))
            {
                Swings++;
                LastCue=ImpactCue.Swing;
                audio.Play(LastCue,ImpactRules.Weight(move)!=ImpactWeight.Light);
            }
            if (tick==move.startupTicks+move.activeTicks && !connected)
            {
                if (!blocked) Misses++;
                LastCue=blocked ? ImpactCue.Block : ImpactCue.Miss;
                audio.Play(LastCue,false);
            }
        }

        internal void Contact(MoveData move,Transform bone,Vector3 local,Vector3 point,Vector3 direction,bool living,bool critical=false)
        {
            Contacts++;
            var weight=critical ? ImpactWeight.Critical : ImpactRules.Weight(move);
            bool heavy=weight!=ImpactWeight.Light;
            Remaining=Mathf.Max(Remaining,ImpactRules.StopTicks(weight));
            LastCue=ImpactRules.Material(move.swing);
            audio.Play(LastCue,heavy);
            if (living) marks.Emit(bone,local,point,direction,heavy);
            if (player.cameraRig) player.cameraRig.Kick(direction,ImpactRules.Displacement(weight));
            if (!player.Paused && player.vibration && Gamepad.current!=null)
            {
                StopMotor();
                motor=Gamepad.current;
                motor.SetMotorSpeeds(heavy ? .65f : .22f,heavy ? .36f : .16f);
                rumble=heavy ? .12f : .065f;
            }
        }

        internal bool HoldTick()
        {
            if (Remaining<=0) return false;
            Remaining--;
            return true;
        }

        internal void Present(float dt)
        {
            marks.Update(dt);
            if (motor!=null && ((rumble-=Time.unscaledDeltaTime)<=0 || !player.vibration)) StopMotor();
            var v=player.Vitals;
            audio.Breathe(!player.IsDead && ImpactRules.Winded(v.Stamina/Mathf.Max(1,v.maxStamina),Breathing));
        }

        void StopMotor()
        {
            if (motor!=null && motor.added) motor.ResetHaptics();
            motor=null;
            rumble=0;
        }

        internal void Pause(bool value)
        {
            if (value) StopMotor();
            audio.Pause(value);
        }

        internal void Reset()
        {
            Remaining=Contacts=Swings=Misses=0;
            StopMotor();
            marks.Clear();
            audio.Reset();
        }

        internal void Dispose()
        {
            StopMotor();
            marks.Dispose();
            audio.Dispose();
        }
    }
}
