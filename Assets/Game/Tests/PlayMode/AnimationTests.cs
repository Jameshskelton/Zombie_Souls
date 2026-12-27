using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastBlock.Tests
{
    public sealed class AnimationMathTests
    {
        [Test]
        public void SpeedWeightsPartitionUnity()
        {
            for (int i=0;i<=90;i++)
            {
                var w=MotionTree.Weights(i*.1f);
                Assert.That(w.idle+w.walk+w.run,Is.EqualTo(1).Within(.0001f));
                Assert.That(System.Math.Min(w.idle,System.Math.Min(w.walk,w.run)),Is.GreaterThanOrEqualTo(0));
            }
            Assert.AreEqual(1,MotionTree.Weights(3.4f).walk);
            Assert.AreEqual(1,MotionTree.Weights(6).run);
        }

        [Test]
        public void ReverseAndStrafeMirrorTheStride()
        {
            var a=MotionTree.Sample(Vector3.forward,1.5f,1,4,0);
            var b=MotionTree.Sample(Vector3.back,1.5f,1,4,0);
            var c=MotionTree.Sample(Vector3.left,1.5f,1,4,0);
            var d=MotionTree.Sample(Vector3.right,1.5f,1,4,0);
            Assert.Less(a.x,-20); Assert.AreEqual(-a.x,b.x,.001f);
            Assert.Less(c.y,-15); Assert.AreEqual(-c.y,d.y,.001f);
        }

        [Test]
        public void AttackRootDoesNotDoubleReachOrReverseInRecovery()
        {
            foreach (var set in new[]{FistMoves.Defaults(),ZombieMoves.Defaults()})
                foreach (var m in set)
                {
                    float cumulative=0;
                    for (int i=1;i<=m.TotalTicks;i++)
                    {
                        var delta=MotionTree.Root(m,i)-MotionTree.Root(m,i-1);
                        Assert.GreaterOrEqual(delta,0);
                        cumulative+=delta;
                        if (m.PhaseAt(i)==MovePhase.Active)
                            Assert.AreEqual(m.stepDistance,cumulative+MotionTree.LocalReach(m,i,1),.00001f);
                        if (i>m.startupTicks) Assert.AreEqual(0,delta);
                    }
                    if (m.strikeKind==StrikeKind.JumpStrike) Assert.AreEqual(0,cumulative);
                    else Assert.Greater(cumulative,0);
                }
        }

        [Test]
        public void KnockbackIsHorizontalAndBounded()
        {
            var hit=MotionTree.Impulse(new Vector3(100,20,0),true);
            Assert.AreEqual(4.5f,hit.x,.001f);
            Assert.AreEqual(0,hit.y);
            Assert.AreEqual(0,MotionTree.Impulse(Vector3.up,false).magnitude);
        }
    }

    public sealed class AnimationPlayTests : LabInputFixture
    {
        Survivor player;
        Zombie zombie;

        IEnumerator OpenLab()
        {
            Time.timeScale=1;
            yield return SceneManager.LoadSceneAsync("Assets/Game/Scenes/CombatLab.unity");
            yield return null;
            player=Object.FindAnyObjectByType<Survivor>();
            zombie=player.zombie;
            zombie.SetAutonomous(false);
            zombie.approachSpeed=0;
            yield return null;
        }

        [UnityTest]
        public IEnumerator BothSkinsShareTheirDamageSkeleton()
        {
            yield return OpenLab();
            foreach (var p in new[]{player.pose,zombie.pose})
            {
                var skin=p.GetComponentInChildren<SkinnedMeshRenderer>();
                Assert.IsTrue(skin.enabled);
                Assert.AreEqual(15,skin.bones.Length);
                Assert.AreEqual(15,skin.sharedMesh.bindposes.Length);
                Assert.IsTrue(System.Array.Exists(skin.sharedMesh.boneWeights,w=>w.weight1>.05f));
                foreach (var box in p.GetComponentsInChildren<Hurtbox>())
                    CollectionAssert.Contains(skin.bones,box.transform);
            }
        }

        [UnityTest]
        public IEnumerator DebugSwapPreservesStrikePose()
        {
            yield return OpenLab();
            var p=player.pose;
            p.AnimateAttack(player.moves[0],player.moves[0].startupTicks);
            var hand=p.hands[1].position;
            p.SetDebug(true);
            Assert.IsFalse(p.GetComponentInChildren<SkinnedMeshRenderer>().enabled);
            Assert.IsTrue(p.hips.GetComponentInChildren<MeshRenderer>().enabled);
            p.SetDebug(false);
            Assert.AreEqual(hand,p.hands[1].position);
            Assert.IsFalse(p.hips.GetComponentInChildren<MeshRenderer>().enabled);
        }

        [UnityTest]
        public IEnumerator BreathingAndAimLeaveTheControllerStill()
        {
            yield return OpenLab();
            var p=player.pose;
            p.Rest();
            var root=p.transform.rotation;
            for (int i=0;i<36;i++) p.Locomotion(Vector3.zero,false,false,false,CombatMath.TickDuration);
            Assert.Greater(Quaternion.Angle(Quaternion.identity,p.spine.localRotation),1);
            var target=new GameObject("Aim test");
            target.transform.position=p.transform.TransformPoint(3,2,4);
            for (int i=0;i<20;i++) p.Locomotion(Vector3.zero,false,true,false,CombatMath.TickDuration,target.transform);
            Object.Destroy(target);
            Assert.Greater(Vector3.Dot(p.head.forward,p.transform.right),.25f);
            Assert.Greater(p.head.forward.y,.2f);
            Assert.AreEqual(root,p.transform.rotation);
        }

        [UnityTest]
        public IEnumerator RaisedSurfaceBendsOnlyThePlantedLeg()
        {
            yield return OpenLab();
            var p=player.pose;
            p.Rest();
            var step=GameObject.CreatePrimitive(PrimitiveType.Cube);
            step.transform.position=p.feet[0].position-Vector3.up*.05f;
            step.transform.localScale=new Vector3(.14f,.2f,.18f);
            Physics.SyncTransforms();
            for (int i=0;i<8;i++) p.Locomotion(Vector3.zero,false,false,false,CombatMath.TickDuration);
            Object.Destroy(step);
            Assert.Greater(p.feet[0].position.y-p.feet[1].position.y,.09f);
            Assert.Greater(Quaternion.Angle(p.shins[0].localRotation,Quaternion.identity),30);
        }

        [UnityTest]
        public IEnumerator RecoilMirrorsAndBlendsToRest()
        {
            yield return OpenLab();
            var p=player.pose;
            p.Recoil(p.transform.right*3,12);
            float lean=Vector3.Dot(p.spine.up,p.transform.right);
            Assert.Greater(lean,.25f);
            p.Recoil(-p.transform.right*3,12);
            Assert.AreEqual(-lean,Vector3.Dot(p.spine.up,p.transform.right),.001f);
            p.Locomotion(Vector3.zero,false,false,false,CombatMath.TickDuration);
            Assert.Greater(Quaternion.Angle(p.spine.localRotation,Quaternion.identity),10);
            for (int i=0;i<6;i++) p.Locomotion(Vector3.zero,false,false,false,CombatMath.TickDuration);
            Assert.Less(Quaternion.Angle(p.spine.localRotation,Quaternion.identity),2);
        }

        [UnityTest]
        public IEnumerator SwipeMovesRootAndPreservesItsWindow()
        {
            yield return OpenLab();
            var start=zombie.transform.position;
            Assert.IsTrue(zombie.TriggerAttack(1));
            var move=zombie.moves[1];
            for (int i=0;i<120 && zombie.CurrentPhase==MovePhase.Startup;i++) yield return null;
            Assert.AreEqual(MovePhase.Active,zombie.CurrentPhase);
            Assert.AreEqual(MovePhase.Active,move.PhaseAt(zombie.ActionTick));
            var delta=zombie.transform.position-start;
            delta.y=0;
            Assert.AreEqual(MotionTree.Root(move,move.startupTicks),delta.magnitude,.015f);
        }

        [UnityTest]
        public IEnumerator LethalHitsSimulateAndRestartDisposesBothRigs()
        {
            yield return OpenLab();
            var lethal=new HitInfo(BodyPart.Torso,999,true,Vector3.zero,Vector3.forward);
            var origin=player.transform.position;
            var chest=player.pose.spine.position;
            var plantedHeight=player.pose.hips.localPosition.y;
            player.TakeHit(lethal);
            zombie.TakeHit(lethal);
            Assert.IsTrue(player.pose.RagdollActive && zombie.pose.RagdollActive);
            for (int i=0;i<12;i++) yield return new WaitForFixedUpdate();
            yield return null;
            Assert.Greater(Vector3.Distance(chest,player.pose.spine.position),.04f);
            Assert.Less(Vector3.Distance(origin,player.transform.position),.05f);
            player.Restart();
            // Rest is synchronous. The next tick compensates for controller
            // skin width when placing the soles on the floor.
            Assert.AreEqual(.95f,player.pose.hips.localPosition.y,.01f);
            yield return null;
            Assert.IsFalse(player.pose.RagdollActive || zombie.pose.RagdollActive);
            Assert.IsNull(GameObject.Find("Death physics"));
            Assert.AreEqual(plantedHeight,player.pose.hips.localPosition.y,.01f);
        }
    }
}
