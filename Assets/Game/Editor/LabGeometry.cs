using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastBlock.Editor
{
    public static partial class LabSetup
    {
        const string Ink = "232C31", Concrete = "93948C", Rust = "AF492D", Paint = "F4B94F";

        static Transform Joint(Transform parent, string name, float x, float y, float z)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent,false);
            t.localPosition = new Vector3(x,y,z);
            return t;
        }

        static Transform Part(Transform parent, string name, float x,float y,float z,
            float width,float height,float depth,string hex,bool solid = false,
            PrimitiveType shape = PrimitiveType.Cube)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = name;
            var t = part.transform;
            t.SetParent(parent,false);
            t.localPosition = new Vector3(x,y,z);
            t.localScale = new Vector3(width,height,depth);
            if (!solid) UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
            var path = Root + "/M_" + hex + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader == null) throw new InvalidOperationException("No Lit shader available for generated materials.");
                material = new Material(shader);
                ColorUtility.TryParseHtmlString("#" + hex,out var color);
                material.SetColor("_BaseColor",color);
                material.SetFloat("_Smoothness",.15f);
                AssetDatabase.CreateAsset(material,path);
            }
            part.GetComponent<Renderer>().sharedMaterial = material;
            return t;
        }

        /// <summary>Stationary hurtbox target placed just beyond the doorway at (0, 0, 5.5),
        /// facing the spawn. Distance markers sit 1.0, 1.5 and 2.0 m in front of it.</summary>
        static GameObject BuildDummy()
        {
            var actor = new GameObject("Training Dummy");
            actor.layer = 2; // Ignore Raycast, like the survivor.
            actor.transform.position = new Vector3(0, .04f, 5.5f);
            actor.transform.rotation = Quaternion.Euler(0, 180, 0);
            var dummy = actor.AddComponent<TrainingDummy>();
            var hips = Joint(actor.transform, "Pelvis", 0, .95f, 0);
            Part(hips, "Belt", 0, 0, 0, .42f, .18f, .3f, "232C31");
            var spine = dummy.torsoJoint = Joint(hips, "Spine", 0, .06f, 0);
            Part(spine, "Torso", 0, .26f, 0, .48f, .52f, .34f, "6E2B2B");
            Part(spine, "Target plate", 0, .28f, .18f, .3f, .3f, .04f, Paint);
            var head = Joint(spine, "Head", 0, .56f, 0);
            Part(head, "Head", 0, .13f, 0, .27f, .3f, .27f, "8A8F96");
            var headBox = head.gameObject.AddComponent<Hurtbox>();
            headBox.part = BodyPart.Head; headBox.radius = .16f; headBox.halfLength = .045f; headBox.offset = Vector3.up * .12f;
            var torsoBox = spine.gameObject.AddComponent<Hurtbox>();
            torsoBox.part = BodyPart.Torso; torsoBox.radius = .24f; torsoBox.halfLength = .12f; torsoBox.offset = Vector3.up * .24f;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1 : 1;
                string side = i == 0 ? "Left " : "Right ";
                var arm = Joint(spine, side + "shoulder", s * .32f, .42f, 0);
                Part(arm, "Upper arm", 0, -.13f, 0, .16f, .32f, .18f, "6E2B2B");
                var elbow = Joint(arm, side + "elbow", 0, -.29f, 0);
                Part(elbow, "Forearm", 0, -.13f, 0, .14f, .28f, .16f, "8A8F96");
                var hand = Joint(elbow, side + "hand", 0, -.3f, 0);
                Part(hand, "Glove", 0, 0, 0, .15f, .16f, .15f, "232C31");
                var armBox = hand.gameObject.AddComponent<Hurtbox>();
                armBox.part = i == 0 ? BodyPart.LeftArm : BodyPart.RightArm;
                armBox.radius = .11f; armBox.halfLength = 0;
                Segment(arm, armBox.part, -.14f, .075f);
                Segment(elbow, armBox.part, -.14f, .075f);
                var leg = Joint(hips, side + "hip", s * .12f, -.015f, 0);
                Part(leg, "Thigh", 0, -.2f, 0, .2f, .42f, .24f, "4A392D");
                var shin = Joint(leg, side + "knee", 0, -.41f, 0);
                Part(shin, "Shin", 0, -.2f, 0, .18f, .42f, .19f, "8A8F96");
                Part(shin, "Boot", 0, -.41f, .05f, .19f, .15f, .3f, "232C31");
                var legBox = shin.gameObject.AddComponent<Hurtbox>();
                legBox.part = i == 0 ? BodyPart.LeftLeg : BodyPart.RightLeg;
                legBox.radius = .12f; legBox.halfLength = .1f; legBox.offset = Vector3.down * .2f;
                Segment(leg, legBox.part, -.2f, .1f);
                Segment(shin, legBox.part, -.41f, 0);
            }
            dummy.ResetDummy();
            return actor;
        }

        static void BuildDummyMarkers(Transform root)
        {
            foreach (float d in new[] { 1.0f, 1.5f, 2.0f })
                Part(root, "Reach mark " + d + " m", 0, .006f, 5.5f - d, 1.6f, .012f, .06f, Paint);
        }

        static GameObject BuildSurvivor()
        {
            var actor = new GameObject("Survivor");
            actor.layer = 2; // Ignore Raycast. Camera only queries world layer 0.
            var cc = actor.AddComponent<CharacterController>();
            cc.height = 1.86f;
            cc.radius = .32f;
            cc.center = Vector3.up * .93f;
            cc.stepOffset = .29f;
            cc.skinWidth = .032f;
            cc.minMoveDistance = 0;
            var pose = actor.AddComponent<BodyPose>();
            actor.AddComponent<Survivor>().pose = pose;
            var hips = pose.hips = Joint(actor.transform,"Pelvis",0,.95f,0);
            Part(hips,"Belt",0,0,0,.4f,.17f,.29f,Ink);
            var spine = pose.spine = Joint(hips,"Spine",0,.06f,0);
            Part(spine,"Field jacket",0,.241f,0,.46f,.49f,.32f,"376060");
            Part(spine,"Pack",0,.26f,-.19f,.34f,.4f,.16f,"4A392D");
            Part(spine,"Rescue stripe",0,.29f,-.276f,.33f,.047f,.02f,Paint);
            Part(spine,"Collar",0,.49f,0,.39f,.11f,.35f,Rust);
            var head = pose.head = Joint(spine,"Head",0,.54f,0);
            Part(head,"Face",0,.12f,.02f,.255f,.295f,.26f,"A57154");
            Part(head,"Beanie",0,.24f,0,.285f,.145f,.31f,Ink);
            Part(head,"Mask",0,.064f,.101f,.265f,.131f,.14f,"354345");

            pose.arms = new Transform[2]; pose.elbows = new Transform[2]; pose.hands = new Transform[2];
            pose.thighs = new Transform[2]; pose.shins = new Transform[2]; pose.feet = new Transform[2];
            for (int i=0; i<2; i++)
            {
                float s = i == 0 ? -1 : 1;
                string side = i == 0 ? "Left " : "Right ";
                var arm = pose.arms[i] = Joint(spine,side+"shoulder",s*.295f,.414f,0);
                Part(arm,"Sleeve",0,-.12f,0,.158f,.35f,.192f,"376060");
                Part(arm,"Patch",0,-.156f,0,.165f,.055f,.201f,Paint);
                var elbow = pose.elbows[i] = Joint(arm,side+"elbow",0,-.29f,0);
                Part(elbow,"Forearm",0,-.13f,0,.138f,.27f,.158f,"305053");
                pose.hands[i] = Joint(elbow,side+"hand",0,-.32f,0);
                Part(pose.hands[i],"Glove",0,0,0,.14f,.17f,.164f,Ink);
                var leg = pose.thighs[i] = Joint(hips,side+"hip",s*.115f,-.015f,0);
                Part(leg,"Thigh",0,-.206f,0,.201f,.432f,.244f,"3A434B");
                var shin = pose.shins[i] = Joint(leg,side+"knee",0,-.417f,0);
                Part(shin,"Shin",0,-.208f,0,.175f,.42f,.19f,"303942");
                Part(shin,"Pad",0,-.04f,.091f,.18f,.16f,.071f,Ink);
                pose.feet[i] = Joint(shin,side+"foot",0,-.414f,0);
                Part(pose.feet[i],"Boot",0,-.025f,.053f,.192f,.15f,.32f,Ink);
            }
            pose.Rest();
            AddHurtboxes(pose);
            return actor;
        }

        /// <summary>Attach head/torso/arm/leg hurtboxes to a body rig built
        /// around a <see cref="BodyPose"/> (survivor or zombie).</summary>
        static void Segment(Transform joint, BodyPart part, float y, float half)
        {
            var box = joint.gameObject.AddComponent<Hurtbox>();
            box.part = part;
            box.offset = Vector3.up * y;
            box.halfLength = half;
            box.radius = .11f;
        }

        static void AddHurtboxes(BodyPose pose)
        {
            var headBox = pose.head.gameObject.AddComponent<Hurtbox>();
            headBox.part = BodyPart.Head; headBox.radius = .16f; headBox.halfLength = .045f; headBox.offset = Vector3.up * .12f;
            var torsoBox = pose.spine.gameObject.AddComponent<Hurtbox>();
            torsoBox.part = BodyPart.Torso; torsoBox.radius = .24f; torsoBox.halfLength = .12f; torsoBox.offset = Vector3.up * .24f;
            for (int i = 0; i < 2; i++)
            {
                var armBox = pose.hands[i].gameObject.AddComponent<Hurtbox>();
                armBox.part = i == 0 ? BodyPart.LeftArm : BodyPart.RightArm;
                armBox.radius = .11f; armBox.halfLength = 0;
                Segment(pose.arms[i], armBox.part, -.14f, .075f);
                Segment(pose.elbows[i], armBox.part, -.14f, .075f);
                var legBox = pose.shins[i].gameObject.AddComponent<Hurtbox>();
                legBox.part = i == 0 ? BodyPart.LeftLeg : BodyPart.RightLeg;
                legBox.radius = .12f; legBox.halfLength = .1f; legBox.offset = Vector3.down * .2f;
                Segment(pose.thighs[i], legBox.part, -.2f, .1f);
                Segment(pose.feet[i], legBox.part, 0, 0);
            }
        }

        /// <summary>Add player hurtboxes to a survivor built before V0.3.</summary>
        static void EnsurePlayerHurtboxes(Survivor survivor)
        {
            if (survivor.pose == null || survivor.GetComponentsInChildren<Hurtbox>().Length >= 6) return;
            AddHurtboxes(survivor.pose);
        }

        /// <summary>Scripted-attack zombie placed beyond the doorway at
        /// (-2.2, 0, 7.5), facing the player spawn.</summary>
        static GameObject BuildZombie()
        {
            var actor = new GameObject("Zombie");
            actor.layer = 2; // Ignore Raycast. Camera only queries world layer 0.
            actor.transform.position = new Vector3(-2.2f, .04f, 7.5f);
            actor.transform.rotation = Quaternion.LookRotation(new Vector3(2.2f, 0, -15.5f));
            var cc = actor.AddComponent<CharacterController>();
            cc.height = 1.86f; cc.radius = .32f; cc.center = Vector3.up * .93f;
            cc.stepOffset = .29f; cc.skinWidth = .032f; cc.minMoveDistance = 0;
            var pose = actor.AddComponent<BodyPose>();
            actor.AddComponent<Zombie>().pose = pose;
            var hips = pose.hips = Joint(actor.transform, "Pelvis", 0, .95f, 0);
            Part(hips, "Belt", 0, 0, 0, .4f, .17f, .29f, "232C31");
            var spine = pose.spine = Joint(hips, "Spine", 0, .06f, 0);
            Part(spine, "Torn coat", 0, .241f, 0, .46f, .49f, .32f, "4A5340");
            Part(spine, "Ribs", 0, .26f, .17f, .34f, .36f, .03f, "8A8F96");
            var head = pose.head = Joint(spine, "Head", 0, .54f, 0);
            Part(head, "Face", 0, .12f, .02f, .255f, .295f, .26f, "7A8B6B");
            Part(head, "Bald head", 0, .24f, 0, .28f, .14f, .3f, "8F9A82");
            pose.arms = new Transform[2]; pose.elbows = new Transform[2]; pose.hands = new Transform[2];
            pose.thighs = new Transform[2]; pose.shins = new Transform[2]; pose.feet = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1 : 1;
                string side = i == 0 ? "Left " : "Right ";
                var arm = pose.arms[i] = Joint(spine, side + "shoulder", s * .295f, .414f, 0);
                Part(arm, "Sleeve", 0, -.12f, 0, .158f, .35f, .192f, "4A5340");
                var elbow = pose.elbows[i] = Joint(arm, side + "elbow", 0, -.29f, 0);
                Part(elbow, "Forearm", 0, -.13f, 0, .138f, .27f, .158f, "7A8B6B");
                pose.hands[i] = Joint(elbow, side + "hand", 0, -.32f, 0);
                Part(pose.hands[i], "Claw", 0, 0, 0, .14f, .17f, .164f, "C9C2B2");
                var leg = pose.thighs[i] = Joint(hips, side + "hip", s * .115f, -.015f, 0);
                Part(leg, "Thigh", 0, -.206f, 0, .201f, .432f, .244f, "3A3F3A");
                var shin = pose.shins[i] = Joint(leg, side + "knee", 0, -.417f, 0);
                Part(shin, "Shin", 0, -.208f, 0, .175f, .42f, .19f, "333833");
                pose.feet[i] = Joint(shin, side + "foot", 0, -.414f, 0);
                Part(pose.feet[i], "Boot", 0, -.025f, .053f, .192f, .15f, .32f, "232C31");
            }
            pose.Rest();
            for (int i = 0; i < 2; i++) // shambling reach-forward rest
            {
                float s = i == 0 ? -1 : 1;
                pose.arms[i].localRotation = Quaternion.Euler(-80, 0, s * 8);
                pose.elbows[i].localRotation = Quaternion.Euler(-15, 0, 0);
            }
            AddHurtboxes(pose);
            return actor;
        }

        static Transform BuildLot()
        {
            var root = Joint(null,"CombatLab | 25 m",0,0,0);
            Part(root,"Asphalt",0,-.15f,0,25,.3f,25,"505960",true);
            for (int i=-12; i<=12; i++)
            {
                var color = i%5 == 0 ? "83887F" : "656E70";
                Part(root,"Metre",i,.002f,0,.016f,.003f,25,color);
                Part(root,"Metre",0,.002f,i,25,.003f,.016f,color);
            }
            foreach(int s in new[]{-1,1})
            {
                Part(root,"Perimeter",s*12.65f,1.55f,0,.3f,3.1f,25,Concrete,true);
                Part(root,"Perimeter",0,1.55f,s*12.65f,25,3.1f,.3f,Concrete,true);
                Part(root,"Safety band",s*12.49f,.75f,0,.03f,.18f,25,Paint);
                Part(root,"Safety band",0,.75f,s*12.49f,25,.18f,.03f,Paint);
                Part(root,"Door wall",s*2.3f,1.6f,3,3.4f,3.2f,.4f,"778482",true);
                Part(root,"Jamb",s*.7f,1.1f,2.79f,.2f,2.2f,.03f,Paint);
            }
            Part(root,"Header",0,2.7f,3,1.2f,1,.4f,"778482",true);
            for (int i=0; i<8; i++)
            {
                float h = .18f*(i+1);
                Part(root,"Step",7,h/2,-1+i*.5f,3,h,.5f,Concrete,true);
                Part(root,"Edge",7,h+.004f,-1.22f+i*.5f,3,.006f,.052f,Paint);
            }
            Part(root,"Landing",7,.72f,4.75f,3,1.44f,4,Concrete,true);
            Part(root,"Vault block",-3,.32f,-2,2,.64f,.75f,Rust,true);
            Part(root,"Barrier",4,.6f,-5,1,1.2f,3,Concrete,true);
            Part(root,"Cargo",-6,1.25f,7,6,2.5f,2.4f,Rust,true);
            for(int i=0;i<18;i++) Part(root,"Rib",-8.8f+i*.33f,1.25f,5.78f,.09f,2.48f,.065f,"963F2B");
            var car = Joint(root,"Abandoned sedan",-7,0,-2);
            Part(car,"Body",0,.61f,0,2,.7f,4.6f,"78392C",true);
            Part(car,"Glass",0,1.2f,-.23f,1.75f,.59f,2.43f,"283D47",true);
            Part(car,"Roof",0,1.53f,-.23f,1.84f,.1f,2.5f,"78392C",true);
            foreach(int x in new[]{-1,1})
            {
                Part(car,"Brake light",.71f*x,.69f,-2.31f,.42f,.21f,.05f,"DA4827");
                Part(car,"Parking line",1.52f*x,.006f,0,.09f,.005f,5.6f,"E3D8AF");
                foreach(int z in new[]{-1,1})
                    Part(car,"Wheel",.96f*x,.37f,1.42f*z,.74f,.12f,.74f,Ink,false,
                        PrimitiveType.Cylinder).localRotation = Quaternion.Euler(0,0,90);
            }
            var sun = new GameObject("Afternoon").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(39,-46,0);
            sun.shadows = LightShadows.Soft;
            sun.color = new Color(1,.88f,.73f);
            sun.intensity = 1.65f;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.59f,.67f,.78f);
            return root;
        }
    }
}
