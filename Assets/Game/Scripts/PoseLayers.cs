using UnityEngine;

namespace LastBlock
{
    public sealed partial class BodyPose
    {
        CharacterSkin skin;
        DeathRig death;
        bool infected;
        float breath,air,blendSpeed,aimYaw,aimPitch;
        Vector3 gaitDirection=Vector3.forward;
        readonly float[] floorOffset=new float[2];
        readonly Vector3[] normals=new Vector3[2];
        readonly float[] footLift=new float[2];
        readonly Quaternion[] previous=new Quaternion[15];
        Transform[] joints;
        int transition;
        bool outsideGait;
        public bool RagdollActive => death!=null;
        public bool DebugModel {get;private set;}

        void Awake()
        {
            if (!hips || !spine || !head || feet==null || feet.Length!=2) return;
            infected=GetComponent<Zombie>()!=null;
            joints=new[]{hips,spine,head,arms[0],arms[1],elbows[0],elbows[1],hands[0],hands[1],
                thighs[0],thighs[1],shins[0],shins[1],feet[0],feet[1]};
            skin=new CharacterSkin(this);
        }

        public void SetDebug(bool value)
        {
            DebugModel=value;
            skin?.ShowDebug(value);
        }

        void OnDestroy()
        {
            death?.Dispose();
            skin?.Dispose();
        }

        public void Collapse(Vector3 impulse)
        {
            if (joints==null) { DeadPose(); return; }
            death ??= new DeathRig(this,impulse);
        }

        void LateUpdate() => death?.Copy();

        void ClearLayers()
        {
            death?.Dispose();
            death=null;
            aimPitch=aimYaw=air=blendSpeed=breath=0;
            floorOffset[0]=floorOffset[1]=0;
            gaitDirection=Vector3.forward;
            crawlPhase=0;
            entering=null;
            transition=0;
            outsideGait=false;
        }

        public void Recoil(Vector3 impulse,int ticks)
        {
            outsideGait=true;
            RestPose();
            var d=transform.InverseTransformDirection(impulse);
            float f=Mathf.SmoothStep(0,1,ticks/10f);
            spine.localRotation=Quaternion.Euler(d.z*6*f,0,-d.x*7*f);
            head.localRotation=Quaternion.Euler(d.z*4*f,0,-d.x*5*f);
            hips.localPosition-=Vector3.up*.085f*f;
            for (int i=0;i<2;i++)
                arms[i].localRotation=Quaternion.Euler(-36*f,0,(i==0?-1:1)*(6+23*f));
        }

        void Gait(Vector3 velocity,bool airborne,bool locked,bool stepping,float dt,Transform target)
        {
            if (joints==null) return;
            if (outsideGait)
            {
                for (int i=0;i<joints.Length;i++) previous[i]=joints[i].localRotation;
                transition=6;
                outsideGait=false;
            }
            float speed=velocity.magnitude;
            float desired=locked && speed>.1f ? MotionMath.Stance(Mathf.Atan2(velocity.x,velocity.z)*Mathf.Rad2Deg) : 0;
            stance=Mathf.MoveTowardsAngle(stance,desired,320*dt);
            blendSpeed=Mathf.MoveTowards(blendSpeed,speed,40*dt);
            air=Mathf.MoveTowards(air,airborne?1:0,dt*12);
            cycle=Mathf.Repeat(cycle+blendSpeed*dt*3.1f,Mathf.PI*2);
            breath=Mathf.Repeat(breath+dt*(infected?3.4f:2.2f),Mathf.PI*2);
            var turn=Quaternion.Euler(0,stance,0);
            if (speed>.1f) gaitDirection=Quaternion.Inverse(turn)*velocity.normalized;
            float effort=Mathf.Clamp01(blendSpeed/5);
            float bob=.032f*Mathf.Abs(Mathf.Sin(cycle))*effort;
            hips.localPosition=Vector3.up*(.95f+bob-(stepping ? .08f : 0));
            hips.localRotation=turn;
            var aim=target ? transform.InverseTransformDirection(target.position-transform.position) : Vector3.zero;
            float yaw=Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg;
            float pitch=-Mathf.Atan2(aim.y,new Vector2(aim.x,aim.z).magnitude)*Mathf.Rad2Deg;
            aimYaw=Mathf.MoveTowards(aimYaw,Mathf.Clamp(yaw,-25,25),160*dt);
            aimPitch=Mathf.MoveTowards(aimPitch,Mathf.Clamp(pitch,-22,22),120*dt);
            float lean=(infected?13:0)+7*effort+(stepping?-10:0)+1.6f*Mathf.Sin(breath);
            spine.localRotation=Quaternion.Inverse(turn)*Quaternion.Euler(lean+aimPitch*.65f,aimYaw*.65f+7*effort*Mathf.Sin(cycle),0);
            head.localRotation=Quaternion.Euler(-lean*.8f+aimPitch*.35f,aimYaw*.35f,infected?-9:0);
            for (int i=0;i<2;i++)
            {
                float side=i==0?-1:1;
                var leaf=MotionTree.Sample(gaitDirection,cycle,side,blendSpeed,air);
                thighs[i].localRotation=Quaternion.Euler(leaf.x,0,leaf.y);
                shins[i].localRotation=Quaternion.Euler(leaf.z,0,0);
                feet[i].localRotation=Quaternion.Euler(-.3f*leaf.z,0,0);
                arms[i].localRotation=Quaternion.Euler(infected?-49+side*14+leaf.w*.35f:leaf.w,0,side*(6+24*air));
                elbows[i].localRotation=Quaternion.Euler(-12-44*effort,0,0);
                hands[i].localRotation=Quaternion.identity;
            }
            if (transition>0)
            {
                float alpha=Mathf.SmoothStep(0,1,(7-transition--)/6f);
                for (int i=0;i<joints.Length;i++)
                    joints[i].localRotation=Quaternion.Slerp(previous[i],joints[i].localRotation,alpha);
            }
            if (!airborne && !stepping) PlantFeet(dt);
        }

        // Capture once at action entry. A committed attack never blends past
        // the last startup tick, even for a one-tick wind-up.
        MoveData entering;
        void EnterAttack(MoveData move,int tick)
        {
            outsideGait=true;
            if (tick!=0 || joints==null) return;
            entering=move;
            for (int i=0;i<joints.Length;i++) previous[i]=joints[i].localRotation;
        }

        void BlendAttack(MoveData move,int tick)
        {
            if (entering!=move || joints==null) return;
            int duration=Mathf.Clamp(move.startupTicks-1,1,5);
            if (tick>=duration) { entering=null; return; }
            float alpha=Mathf.SmoothStep(0,1,(float)tick/duration);
            for (int i=0;i<joints.Length;i++)
                joints[i].localRotation=Quaternion.Slerp(previous[i],joints[i].localRotation,alpha);
        }

        void PlantFeet(float dt)
        {
            float sole=transform.position.y+.104f;
            float drop=0;
            for (int i=0;i<2;i++)
            {
                var origin=feet[i].position;
                footLift[i]=Mathf.Max(0,origin.y-sole);
                origin.y=transform.position.y+.42f;
                if (!Physics.Raycast(origin,Vector3.down,out var ground,.8f,1,QueryTriggerInteraction.Ignore)
                    || ground.normal.y<.55f)
                {
                    normals[i]=Vector3.zero;
                    floorOffset[i]=0;
                    continue;
                }
                normals[i]=ground.normal;
                float offset=Mathf.Clamp(ground.point.y-transform.position.y,-.23f,.23f);
                floorOffset[i]=Mathf.MoveTowards(floorOffset[i],offset,dt*3);
                drop=Mathf.Min(drop,floorOffset[i]+footLift[i]);
            }
            hips.localPosition+=Vector3.up*drop;
            for (int i=0;i<2;i++)
            {
                if (normals[i]==Vector3.zero) continue;
                var foot=feet[i];
                var target=foot.position;
                float swing=Mathf.Clamp01(footLift[i]/.16f);
                target.y=sole+footLift[i]+Mathf.Lerp(floorOffset[i],drop,swing);
                SolveLeg(thighs[i],shins[i],foot,target);
                var flat=Quaternion.FromToRotation(Vector3.up,normals[i])*transform.rotation;
                foot.rotation=Quaternion.Slerp(foot.rotation,flat,1-swing);
            }
        }

        static void SolveLeg(Transform hip,Transform knee,Transform ankle,Vector3 target)
        {
            float a=knee.localPosition.magnitude,b=ankle.localPosition.magnitude;
            var d=target-hip.position;
            float length=Mathf.Clamp(d.magnitude,Mathf.Abs(a-b)+.001f,a+b-.0001f);
            var axis=d.normalized;
            var pole=Vector3.ProjectOnPlane(hip.parent.forward,axis).normalized;
            float along=(a*a-b*b+length*length)/(2*length);
            var bend=axis*along+pole*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            hip.rotation=Quaternion.FromToRotation(knee.position-hip.position,bend)*hip.rotation;
            knee.rotation=Quaternion.FromToRotation(ankle.position-knee.position,axis*length-bend)*knee.rotation;
        }
    }
}
