using System.Collections.Generic;
using UnityEngine;

namespace LastBlock
{
    // Dynamic bodies are siblings outside the controller hierarchy. Only the
    // pelvis position and joint rotations are copied to the visible skeleton.
    internal sealed class DeathRig
    {
        readonly GameObject group = new("Death physics");
        readonly List<(Transform bone,Rigidbody body)> links = new();
        readonly List<Collider> shapes = new();

        public DeathRig(BodyPose p,Vector3 direction)
        {
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(group,p.gameObject.scene);
            var pelvis = Add(p.hips,null,0,.24f,.14f,9);
            var chest = Add(p.spine,pelvis,.245f,.51f,.18f,12);
            Add(p.head,chest,.13f,.29f,.13f,4);
            for (int i=0;i<2;i++)
            {
                var arm = Add(p.arms[i],chest,-.145f,.29f,.08f,3);
                Add(p.elbows[i],arm,-.18f,.39f,.07f,2);
                var leg = Add(p.thighs[i],pelvis,-.21f,.42f,.103f,6);
                Add(p.shins[i],leg,-.24f,.49f,.086f,4);
            }
            var controllers = Object.FindObjectsByType<CharacterController>();
            foreach (var shape in shapes)
                foreach (var cc in controllers) if (cc.enabled) Physics.IgnoreCollision(shape,cc);
            chest.AddForce((direction.normalized*3f+Vector3.up*.55f),ForceMode.VelocityChange);
        }

        Rigidbody Add(Transform bone,Rigidbody parent,float y,float height,float radius,float mass)
        {
            var obj = new GameObject(bone.name) {layer=2};
            obj.transform.SetParent(group.transform,false);
            obj.transform.SetPositionAndRotation(bone.position,bone.rotation);
            var shape = obj.AddComponent<CapsuleCollider>();
            shape.center = Vector3.up*y; shape.radius=radius; shape.height=height;
            var body = obj.AddComponent<Rigidbody>();
            body.mass=mass;
            body.interpolation=RigidbodyInterpolation.Interpolate;
            body.solverIterations=12;
            foreach (var other in shapes) Physics.IgnoreCollision(other,shape);
            shapes.Add(shape);
            if (parent)
            {
                var joint = obj.AddComponent<CharacterJoint>();
                joint.connectedBody=parent;
                joint.enableProjection=true;
                joint.lowTwistLimit=new SoftJointLimit {limit=-38};
                joint.highTwistLimit=new SoftJointLimit {limit=55};
                joint.swing1Limit=new SoftJointLimit {limit=35};
                joint.swing2Limit=new SoftJointLimit {limit=30};
            }
            links.Add((bone,body));
            return body;
        }

        public void Copy()
        {
            if (!group) return;
            links[0].bone.position=links[0].body.transform.position;
            foreach (var link in links) link.bone.rotation=link.body.transform.rotation;
        }

        public void Dispose()
        {
            if (!group) return;
            group.SetActive(false);
            Object.Destroy(group);
        }
    }
}
