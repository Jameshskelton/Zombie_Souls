using System;
using UnityEngine;

namespace LastBlock
{
    // Tick-sampled blend tree. All gait leaves share phase, even on reversal.
    public static class MotionTree
    {
        public static (float idle,float walk,float run) Weights(float speed)
        {
            float move = Math.Clamp(speed/3.4f,0,1);
            float run = Math.Clamp((speed-3.4f)/2.6f,0,1);
            return (1-move,move-run,run);
        }

        // x = thigh pitch, y = thigh roll, z = knee pitch, w = arm pitch.
        static Vector4 Cycle(float swing,float lift,float forward,float lateral,float reach)
            => new Vector4(-reach*swing*forward-18*lift,reach*swing*lateral,
                reach*1.28f*lift,.85f*reach*swing*forward);

        static Vector4 Direction(Vector3 dir,float swing,float lift,float reach)
        {
            float side = MathF.Abs(dir.x), front = MathF.Abs(dir.z);
            var longitudinal=Cycle(swing,lift,dir.z<0?-1:1,0,reach);
            var lateral=Cycle(swing,lift,0,dir.x<0?-1:1,reach*.8f);
            return Vector4.Lerp(longitudinal,lateral,side/MathF.Max(.001f,side+front));
        }

        public static Vector4 Sample(Vector3 direction,float phase,float side,float speed,float air)
        {
            var w=Weights(speed);
            float swing=MathF.Sin(phase)*side, lift=MathF.Max(0,-MathF.Cos(phase)*side);
            var walk=Direction(direction,swing,lift,30);
            var run=Direction(direction,swing,lift,52);
            return Vector4.Lerp(w.walk*walk+w.run*run,new Vector4(-54+side*19,0,72,-20),air);
        }

        // Cumulative animation root track, in metres. Only the controller may
        // apply its deltas. The remaining reach is local weight transfer.
        public static float Root(MoveData move,int tick)
        {
            if (move.strikeKind==StrikeKind.JumpStrike) return 0;
            float t=Math.Clamp((float)tick/Math.Max(1,move.startupTicks),0,1);
            return .55f*move.stepDistance*t*t*(3-2*t);
        }

        public static float LocalReach(MoveData move,int tick,float extension)
        {
            float root = Root(move,tick);
            return move.stepDistance*extension - root*(tick<move.startupTicks ? 1 : extension);
        }

        public static Vector3 Impulse(Vector3 direction,bool heavy)
        {
            direction.y=0;
            return direction.normalized*(heavy ? 4.5f : 3);
        }
    }
}
