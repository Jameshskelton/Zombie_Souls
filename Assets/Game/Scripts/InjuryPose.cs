using UnityEngine;

namespace LastBlock
{
    public sealed partial class BodyPose
    {
        float crawlPhase;

        // Lower the chain itself before sampling, preserving true hand/weapon reach.
        public void LowStrike(MoveData move,int tick,float pitch)
        {
            float blend=Mathf.Clamp01((float)tick/move.startupTicks)*
                Mathf.Clamp01((move.TotalTicks-tick)/(float)move.recoveryTicks);
            hips.localPosition-=Vector3.up*(.28f*blend);
            spine.localRotation=Quaternion.Euler(pitch*blend,0,0)*spine.localRotation;
            head.localRotation*=Quaternion.Euler(-pitch*.6f*blend,0,0);
            for (int i=0;i<2;i++)
            {
                thighs[i].localRotation=Quaternion.Euler(-48*blend,0,0);
                shins[i].localRotation=Quaternion.Euler(96*blend,0,0);
                feet[i].localRotation=Quaternion.Euler(-48*blend,0,0);
            }
        }

        public void Injuries(DuelDamage body,bool moving,float bite,bool recoiling)
        {
            if (body.Crawling)
            {
                if (moving) crawlPhase+=.18f;
                float reach=Mathf.Sin(crawlPhase);
                hips.localPosition=new Vector3(0,.32f,.19f*bite);
                hips.localRotation=Quaternion.Euler(76,0,0);
                spine.localRotation=Quaternion.Euler(recoiling ? -19 : -6,4*reach,0);
                head.localRotation=Quaternion.Euler(-53+26*bite,0,0);
                for (int i=0;i<2;i++)
                {
                    float side=i==0?-1:1;
                    thighs[i].localRotation=Quaternion.Euler(-6,0,side*9);
                    shins[i].localRotation=Quaternion.Euler(24,0,0);
                    feet[i].localRotation=Quaternion.identity;
                    arms[i].localRotation=Quaternion.Euler(-87+side*reach*24,0,side*16);
                    elbows[i].localRotation=Quaternion.Euler(52,0,0);
                    hands[i].localRotation=Quaternion.identity;
                }
            }
            else if (body.Broken)
            {
                hips.localPosition=Vector3.up*.83f;
                spine.localRotation=Quaternion.Euler(28,0,0);
                head.localRotation=Quaternion.Euler(16,0,0);
                for (int i=0;i<2;i++)
                {
                    thighs[i].localRotation=Quaternion.Euler(-32,0,0);
                    shins[i].localRotation=Quaternion.Euler(64,0,0);
                }
            }
            else if (moving && body.Limping)
            {
                int weak=body.Disabled(BodyPart.LeftLeg)?0:1;
                thighs[weak].localRotation=Quaternion.Euler(-12,0,0);
                shins[weak].localRotation=Quaternion.Euler(22,0,0);
                spine.localRotation*=Quaternion.Euler(0,0,weak==0?9:-9);
            }
            for(int i=0;i<2;i++)
                if (body.Disabled(i==0?BodyPart.LeftArm:BodyPart.RightArm))
                {
                    arms[i].localRotation=Quaternion.Euler(body.Crawling?5:-4,0,i==0?-9:9);
                    elbows[i].localRotation=Quaternion.Euler(-10,0,0);
                }
        }

        public void BitePose(float extension)
        {
            RestPose();
            spine.localRotation=Quaternion.Euler(14+41*extension,0,0);
            head.localRotation=Quaternion.Euler(-12+10*extension,0,0);
        }
    }
}
