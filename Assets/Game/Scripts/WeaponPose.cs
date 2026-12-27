using UnityEngine;

namespace LastBlock
{
    public sealed partial class BodyPose
    {
        // The model's local +Z axis runs from the grip to the tip.
        // The same hand transform supplies both rendering and contact.
        public void ArmedPose(MoveData move,int tick)
        {
            EnterAttack(move,tick);
            float wind=Mathf.Clamp01((float)tick/move.startupTicks);
            float t=Mathf.Clamp01((tick-move.startupTicks+1f)/move.activeTicks);
            float recover=Mathf.Clamp01((tick-move.startupTicks-move.activeTicks)/(float)move.recoveryTicks);
            float weight=1-Mathf.SmoothStep(0,1,recover);
            float drive=Mathf.SmoothStep(0,1,wind)*weight;
            float thrust=Mathf.SmoothStep(0,1,t)*weight;
            float yaw=0,pitch=0,reach=.24f+.34f*thrust,height=1.32f,x=.09f;
            bool spear=move.swing==Swing.Poke || move.swing==Swing.Brace;
            switch (move.swing)
            {
                case Swing.Outward: case Swing.Return: case Swing.Cut:
                    float arc=move.swing==Swing.Cut ? 52 : 82;
                    yaw=(move.swing==Swing.Return ? -1 : 1)*arc*(drive-2*t*weight);
                    reach=.48f; height+=.10f*(1-2*t); break;
                case Swing.Slam:
                    pitch=-78*drive+115*t*weight;
                    reach=.49f; height=1.42f; break;
                case Swing.Reverse:
                    height=1.48f; pitch=18*drive; x=.18f-.10f*thrust; break;
                case Swing.Lunge:
                    height=1.23f; x=.07f; break;
                case Swing.Brace:
                    reach=.19f+.35f*Mathf.Clamp01(t*4)*weight; height=1.22f; break;
            }
            float yawBody=yaw*.24f;
            hips.localPosition=new Vector3(0,.95f-(move.swing==Swing.Brace ? .10f : 0)*drive,
                MotionTree.LocalReach(move,tick,drive));
            hips.localRotation=Quaternion.identity;
            spine.localRotation=Quaternion.Euler(9*drive,yawBody-12*thrust,0);
            head.localRotation=Quaternion.Euler(-5*drive,-yawBody,0);
            for (int i=0;i<2;i++)
            {
                thighs[i].localRotation=Quaternion.Euler((i==0?-20:6)*drive,0,0);
                shins[i].localRotation=Quaternion.Euler((i==0?22:9)*drive,0,0);
                feet[i].localRotation=Quaternion.identity;
            }
            var direction=Quaternion.Euler(pitch,yaw,0)*Vector3.forward;
            var grip=hips.localPosition+new Vector3(x,height-.95f,0)+direction*reach;
            grip=Vector3.Lerp(new Vector3(.34f,1.05f,.24f),grip,weight);
            var rotation=transform.rotation*Quaternion.Euler(Mathf.Lerp(-25,pitch,weight),yaw,0);
            ReachArm(1,transform.TransformPoint(grip),rotation);
            if (spear)
                ReachArm(0,hands[1].position+rotation*Vector3.forward*.20f,rotation);
            else
            {
                arms[0].localRotation=Quaternion.Euler(-35,0,-16);
                elbows[0].localRotation=Quaternion.Euler(-64,0,0);
                hands[0].localRotation=Quaternion.identity;
            }
            BlendAttack(move,tick);
        }

        void ReachArm(int i,Vector3 target,Quaternion rotation)
        {
            var upper=arms[i]; var fore=elbows[i]; var hand=hands[i];
            var delta=target-upper.position;
            float a=fore.localPosition.magnitude,b=hand.localPosition.magnitude;
            float d=Mathf.Clamp(delta.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
            float along=(a*a-b*b+d*d)/(2*d);
            var pole=Vector3.ProjectOnPlane(Vector3.down+transform.right*(i==0?-.55f:.55f),delta).normalized;
            var bend=delta.normalized*along+pole*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            upper.localRotation=fore.localRotation=Quaternion.identity;
            upper.rotation=Quaternion.FromToRotation(fore.position-upper.position,bend)*upper.rotation;
            fore.rotation=Quaternion.FromToRotation(hand.position-fore.position,delta.normalized*d-bend)*fore.rotation;
            hand.rotation=rotation;
        }
    }
}
