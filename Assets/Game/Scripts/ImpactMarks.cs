using UnityEngine;

namespace LastBlock
{
    // Fixed pools for short ballistic droplets and joint-local wound marks.
    // Keep them out of the actor hierarchy so debug swaps never hide them.
    internal sealed class ImpactMarks
    {
        struct Drop { public Transform shape; public Vector3 velocity; public float life; }
        struct Mark { public Transform shape,bone; public Vector3 local; }
        readonly Drop[] drops=new Drop[48];
        readonly Mark[] marks=new Mark[16];
        readonly GameObject pool;
        readonly Material blood;
        int nextDrop,nextMark;
        public int Count {get;private set;}

        public ImpactMarks(Survivor player)
        {
            pool=new GameObject("Impact effects");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(pool,player.gameObject.scene);
            blood=new Material(player.pose.hips.GetComponentInChildren<MeshRenderer>().sharedMaterial);
            blood.SetColor("_BaseColor",new Color(.62f,.024f,.012f));
            var prototype=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            prototype.SetActive(false);
            var mesh=prototype.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(prototype);
            Transform Shape(string label)
            {
                var g=new GameObject(label){layer=2};
                g.SetActive(false);
                g.transform.SetParent(pool.transform,false);
                g.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=g.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=blood;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                return g.transform;
            }
            for(int i=0;i<drops.Length;i++) drops[i].shape=Shape("Droplet");
            for(int i=0;i<marks.Length;i++) marks[i].shape=Shape("Wound");
        }

        public void Emit(Transform bone,Vector3 local,Vector3 point,Vector3 direction,bool heavy)
        {
            ref var mark=ref marks[nextMark];
            nextMark=(nextMark+1)%marks.Length;
            Count=Mathf.Min(Count+1,marks.Length);
            mark.bone=bone;
            mark.local=local;
            mark.shape.localScale=Vector3.one*(heavy ? .105f:.074f);
            mark.shape.position=bone.TransformPoint(local);
            mark.shape.gameObject.SetActive(true);
            var side=Vector3.Cross(Vector3.up,direction);
            int count=heavy?14:8;
            for (int i=0;i<count;i++)
            {
                ref var d=ref drops[nextDrop];
                nextDrop=(nextDrop+1)%drops.Length;
                float phase=i*2.4f;
                d.life=.19f+.038f*(i%5);
                d.velocity=direction*(.8f+.31f*(i%6))+side*Mathf.Sin(phase)*1.2f+Vector3.up*(.75f+Mathf.Cos(phase)*1.3f);
                d.shape.position=point;
                d.shape.localScale=new Vector3(.018f,.018f,.055f);
                d.shape.gameObject.SetActive(true);
            }
        }

        public void Update(float dt)
        {
            for (int i=0;i<marks.Length;i++)
            {
                ref var m=ref marks[i];
                if (m.bone && m.bone.gameObject.activeInHierarchy) m.shape.position=m.bone.TransformPoint(m.local);
                else if (m.shape.gameObject.activeSelf) m.shape.gameObject.SetActive(false);
            }
            for (int i=0;i<drops.Length;i++)
            {
                ref var d=ref drops[i];
                if (d.life<=0) continue;
                d.life-=dt;
                d.velocity+=Vector3.down*(9.81f*dt);
                d.shape.SetPositionAndRotation(d.shape.position+d.velocity*dt,Quaternion.LookRotation(d.velocity));
                if (d.life<=0) d.shape.gameObject.SetActive(false);
            }
        }

        public void Clear()
        {
            Count=nextDrop=nextMark=0;
            for (int i=0;i<marks.Length;i++) { marks[i].bone=null; marks[i].shape.gameObject.SetActive(false); }
            for (int i=0;i<drops.Length;i++) { drops[i].life=0; drops[i].shape.gameObject.SetActive(false); }
        }

        public void Dispose()
        {
            if (pool) Object.Destroy(pool);
            Object.Destroy(blood);
        }
    }
}
