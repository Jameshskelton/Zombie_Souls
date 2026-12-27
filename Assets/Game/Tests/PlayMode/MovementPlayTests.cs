using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastBlock.Tests
{
    public sealed class MovementPlayTests : LabInputFixture
    {
        Survivor player;
        Zombie zombie;
        OrbitRig rig;
        Keyboard keyboard;
        Mouse mouse;

        // RouteTestInput must run before devices are created and actions enabled.
        [SetUp]
        public void SetUpDevices()
        {
            Time.timeScale = 1;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
        }

        IEnumerator OpenLab()
        {
            yield return SceneManager.LoadSceneAsync("Assets/Game/Scenes/CombatLab.unity");
            yield return null;
            yield return null;
            player = Object.FindAnyObjectByType<Survivor>();
            rig = player.cameraRig;
            zombie = player.zombie;
            zombie.SetAutonomous(false);
            zombie.approachSpeed = 0;
            Place(player,0,-6);
            Place(zombie,0,-2);
            rig.Snap();
            yield return null;
        }

        [TearDown]
        public void Cleanup()
        {
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            Time.timeScale = 1;
        }

        static void Place(Component actor,float x,float z)
        {
            var cc = actor.GetComponent<CharacterController>();
            cc.enabled = false;
            actor.transform.SetPositionAndRotation(new Vector3(x,.04f,z),Quaternion.identity);
            cc.enabled = true;
            cc.Move(Vector3.down*.08f);
        }

        void Keys(params Key[] keys)
        {
            var state = new KeyboardState();
            foreach (var key in keys) state.Set(key,true);
            InputSystem.QueueStateEvent(keyboard,state);
        }

        IEnumerator Lock()
        {
            Keys(Key.Q);
            yield return null;
            Keys();
            yield return null;
            Assert.True(player.LockedTarget == zombie.transform, "Q must acquire the visible zombie");
        }

        [UnityTest]
        public IEnumerator LockedStrafeTurnsHipsButFacesOpponent()
        {
            yield return OpenLab();
            yield return Lock();
            Keys(Key.D);
            yield return new WaitForSeconds(.35f);
            Assert.Greater(player.transform.position.x,.5f);
            var direction = (zombie.transform.position-player.transform.position).normalized;
            Assert.Greater(Vector3.Dot(direction,player.pose.spine.forward),.9f);
            Assert.Greater(Quaternion.Angle(player.pose.hips.localRotation,Quaternion.identity),10);
            Assert.GreaterOrEqual(player.LastInputDelayMs,0);
        }

        [UnityTest]
        public IEnumerator LockedRetreatAndDiagonalKeepFacing()
        {
            yield return OpenLab();
            yield return Lock();
            Keys(Key.S,Key.A);
            yield return new WaitForSeconds(.25f);
            Assert.Less(player.transform.position.z,-6.2f);
            Assert.Less(player.transform.position.x,-.2f);
            Assert.Greater(player.transform.forward.z,.9f);
        }

        [UnityTest]
        public IEnumerator NeutralBackstepCostsStaminaWithoutImmunity()
        {
            yield return OpenLab();
            Keys(Key.LeftCtrl);
            yield return null;
            Keys();
            Assert.AreEqual(CombatState.Backstep,player.State);
            Assert.False(player.Invulnerable);
            Assert.AreEqual(86,player.Vitals.Stamina,.01f);
            yield return new WaitForSeconds(.36f);
            Assert.AreEqual(-7.65f,player.transform.position.z,.04f);
            Assert.AreEqual(CombatState.Free,player.State);
        }

        [UnityTest]
        public IEnumerator SideBackstepKeepsFacingAndCanBeInterrupted()
        {
            yield return OpenLab();
            Keys(Key.D,Key.LeftCtrl);
            yield return new WaitForSeconds(.1f);
            Assert.Greater(player.transform.position.x,.3f);
            Assert.Greater(player.transform.forward.z,.99f);
            player.TakeHit(new HitInfo(BodyPart.Torso,6,false,Vector3.zero,Vector3.zero));
            Assert.AreEqual(94,player.Vitals.Health);
            Assert.AreEqual(CombatState.HitStun,player.State);
        }

        [UnityTest]
        public IEnumerator BackstepRequiresGroundAndStamina()
        {
            yield return OpenLab();
            Assert.True(player.Vitals.Spend(87));
            Keys(Key.LeftCtrl);
            yield return null;
            Assert.AreEqual(CombatState.Free,player.State);
            Keys(Key.F);
            yield return null;
            Keys(Key.LeftCtrl);
            yield return null;
            Assert.AreEqual(CombatState.Free,player.State);
            Assert.False(player.GetComponent<CharacterController>().isGrounded);
        }

        [UnityTest]
        public IEnumerator SprintCarriesThroughJabStartup()
        {
            yield return OpenLab();
            Keys(Key.W,Key.LeftShift);
            yield return new WaitForSeconds(.32f);
            Assert.True(player.Sprinting);
            Assert.Greater(rig.CurrentDistance,rig.distance);
            float before = player.transform.position.z;
            InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left,true));
            yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState());
            Keys();
            yield return null;
            Assert.AreEqual("Jab",player.Action);
            Assert.Greater(player.transform.position.z,before+.05f);
            Assert.False(player.Sprinting);
        }

        [UnityTest]
        public IEnumerator ObstructionGraceThenRelease()
        {
            yield return OpenLab();
            yield return Lock();
            Place(player,2.3f,2.25f);
            Place(zombie,2.3f,3.75f);
            yield return new WaitForSeconds(.2f);
            Assert.True(player.LockOnActive);
            yield return new WaitForSeconds(player.obstructionGrace);
            Assert.False(player.LockOnActive);
        }

        [UnityTest]
        public IEnumerator WheelSwitchesByScreenSide()
        {
            yield return OpenLab();
            Place(zombie,-.6f,-3);
            player.dummy.transform.position = new Vector3(1,.04f,-2);
            yield return Lock();
            InputSystem.QueueStateEvent(mouse,new MouseState{scroll = new Vector2(0,120)});
            yield return null;
            yield return null;
            Assert.AreSame(player.dummy.transform,player.LockedTarget);
        }

        [UnityTest]
        public IEnumerator BoomRecoversAfterMovingOffWall()
        {
            yield return OpenLab();
            Place(player,0,-11.7f);
            rig.Snap();
            yield return null;
            float compressed = rig.CurrentDistance;
            Assert.Less(compressed,1.1f);
            Place(player,0,-6);
            yield return null;
            Assert.Less(rig.CurrentDistance,rig.distance);
            yield return new WaitForSeconds(1);
            Assert.AreEqual(rig.distance,rig.CurrentDistance,.05f);
        }

        [UnityTest]
        public IEnumerator RecenterAndSensitivity()
        {
            yield return OpenLab();
            rig.sensitivity = .2f;
            rig.Aim(new Vector2(300,0));
            Assert.AreEqual(60,rig.Yaw,.1f);
            rig.Center();
            yield return new WaitForSeconds(.65f);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(rig.Yaw,0)),1);
        }
    }
}
