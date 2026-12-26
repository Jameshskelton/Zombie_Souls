using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastBlock.Tests
{
    /// <summary>
    /// PlayMode validation for V0.1: movement, camera, jump, roll, stamina,
    /// collision, animation wiring, HUD wiring, pause and reset. Input is
    /// injected through virtual Keyboard/Mouse devices so the real
    /// LabInput action map is exercised end to end.
    /// </summary>
    public sealed class LabPlayTests : LabInputFixture
    {
        const string ScenePath = "Assets/Game/Scenes/CombatLab.unity";
        Keyboard keyboard;
        Mouse mouse;
        Survivor player;
        Vitals vitals;
        OrbitRig rig;
        CharacterController capsule;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
        }

        [TearDown]
        public void TearDown()
        {
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            keyboard = null;
            mouse = null;
            Time.timeScale = 1;
        }

        IEnumerator LoadLab()
        {
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            yield return null;
            player = Object.FindAnyObjectByType<Survivor>();
            Assert.NotNull(player, "Survivor present in CombatLab");
            if (player.zombie) player.zombie.gameObject.SetActive(false);
            vitals = player.GetComponent<Vitals>();
            rig = player.cameraRig;
            capsule = player.GetComponent<CharacterController>();
            Assert.NotNull(vitals);
            Assert.NotNull(rig);
            Assert.NotNull(capsule);
        }

        void SetKeys(params Key[] down)
        {
            var state = new KeyboardState();
            foreach (var key in down) state.Set(key, true);
            InputSystem.QueueStateEvent(keyboard, state);
        }

        void Release() => SetKeys();

        IEnumerator Tap(Key key)
        {
            SetKeys(key);
            yield return null;
            Release();
            yield return null;
        }

        IEnumerator Hold(params Key[] keys)
        {
            SetKeys(keys);
            yield return null;
        }

        IEnumerator HoldFor(float seconds, params Key[] keys)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                SetKeys(keys);
                yield return null;
            }
            Release();
            yield return null;
        }

        IEnumerator WaitUntil(System.Func<bool> condition, float timeout)
        {
            float end = Time.time + timeout;
            while (Time.time < end)
            {
                if (condition()) yield break;
                yield return null;
            }
            Assert.Fail("Condition not met within " + timeout + "s");
        }

        IEnumerator Teleport(Vector3 position)
        {
            capsule.enabled = false;
            player.transform.position = position;
            capsule.enabled = true;
            capsule.Move(Vector3.down * .08f);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator WiringAndSpawn()
        {
            yield return LoadLab();
            Assert.AreEqual(1, Object.FindObjectsByType<Survivor>().Length);
            Assert.NotNull(rig);
            Assert.AreSame(player.transform, rig.target);
            Assert.NotNull(player.pose);
            Assert.AreEqual(2, player.pose.feet.Length);
            Assert.NotNull(Camera.main);
            var hud = Object.FindAnyObjectByType<LabHud>();
            Assert.NotNull(hud);
            Assert.AreSame(player, hud.player);
            Assert.AreSame(vitals, hud.vitals);
            Assert.AreEqual(100, vitals.Health, 0.01f);
            Assert.AreEqual(100, vitals.Stamina, 0.01f);
            Assert.Less(Vector3.Distance(player.transform.position, new Vector3(0, .04f, -8)), 0.15f, "Spawn position");
            Assert.False(player.Paused);
            Assert.False(player.Rolling);
            Assert.AreEqual("Idle", player.Action);
        }

        [UnityTest]
        public IEnumerator WalkMovesForward()
        {
            yield return LoadLab();
            float startZ = player.transform.position.z;
            yield return HoldFor(1.0f, Key.W);
            float moved = player.transform.position.z - startZ;
            Assert.Greater(moved, 1.5f, "W should move forward at walk speed");
            Assert.IsTrue(player.Action == "Walk" || player.Action == "Sprint" || player.Action == "Idle",
                "Action after walking: " + player.Action);
            float stopZ = player.transform.position.z;
            yield return HoldFor(0.6f);
            Assert.Less(player.transform.position.z - stopZ, 0.6f, "Movement should decay after key release");
        }

        [UnityTest]
        public IEnumerator SprintDrainsStamina()
        {
            yield return LoadLab();
            bool sawSprint = false;
            float end = Time.time + 1.5f;
            while (Time.time < end)
            {
                SetKeys(Key.W, Key.LeftShift);
                yield return null;
                if (player.Action == "Sprint") sawSprint = true;
            }
            Release();
            yield return null;
            Assert.True(sawSprint, "Expected Sprint action while holding W+Shift");
            Assert.Less(vitals.Stamina, 92f, "Sprinting should drain stamina");
        }

        [UnityTest]
        public IEnumerator DoorwayPassage()
        {
            yield return LoadLab();
            float end = Time.time + 6f;
            while (Time.time < end && player.transform.position.z <= 3.5f)
            {
                SetKeys(Key.W);
                yield return null;
            }
            Release();
            yield return null;
            Assert.Greater(player.transform.position.z, 3.5f, "Player should pass through the doorway gap");
        }

        [UnityTest]
        public IEnumerator PerimeterWallBlocks()
        {
            yield return LoadLab();
            yield return Teleport(new Vector3(0, .04f, 10.5f));
            yield return HoldFor(1.5f, Key.W);
            Assert.Less(player.transform.position.z, 12.3f, "Perimeter wall must block travel");
        }

        [UnityTest]
        public IEnumerator SedanBlocks()
        {
            yield return LoadLab();
            yield return Teleport(new Vector3(-7, .04f, -5.6f));
            yield return HoldFor(1.5f, Key.W);
            Assert.LessOrEqual(player.transform.position.z, -3.9f,
                "Sedan body must block travel, z=" + player.transform.position.z);
        }

        [UnityTest]
        public IEnumerator StairsClimbToLanding()
        {
            yield return LoadLab();
            yield return Teleport(new Vector3(7, .04f, -1.5f));
            float end = Time.time + 5f;
            while (Time.time < end && player.transform.position.z <= 3.2f)
            {
                SetKeys(Key.W);
                yield return null;
            }
            Release();
            yield return null;
            Assert.Greater(player.transform.position.z, 3.2f, "Should reach the landing");
            Assert.Greater(player.transform.position.y, 1.2f, "Should climb to landing height");
        }

        [UnityTest]
        public IEnumerator JumpApexAndCost()
        {
            yield return LoadLab();
            yield return Tap(Key.F);
            Assert.LessOrEqual(vitals.Stamina, 89f, "Jump should spend 12 stamina");
            float maxY = player.transform.position.y;
            float end = Time.time + 1.2f;
            while (Time.time < end)
            {
                maxY = Mathf.Max(maxY, player.transform.position.y);
                yield return null;
            }
            Assert.Greater(maxY, 0.5f, "Jump apex should exceed 0.5 m, got " + maxY);
            yield return WaitUntil(() => capsule.isGrounded, 2f);
        }

        [UnityTest]
        public IEnumerator JumpRefusedBelowCost()
        {
            yield return LoadLab();
            Assert.True(vitals.Spend(89), "Drain stamina to 11");
            yield return Tap(Key.F);
            yield return HoldFor(0.4f);
            Assert.Less(player.transform.position.y, 0.2f, "Jump below 12 stamina must not launch");
        }

        [UnityTest]
        public IEnumerator RollTravelsAndCosts()
        {
            yield return LoadLab();
            Vector3 start = player.transform.position;
            bool sawRoll = false;
            yield return Tap(Key.Space);
            float end = Time.time + 1.2f;
            while (Time.time < end && player.Rolling)
            {
                sawRoll = true;
                yield return null;
            }
            yield return null;
            Assert.True(sawRoll || player.Action == "Roll", "Roll action should occur");
            float travelled = Vector3.Distance(player.transform.position, start);
            Assert.Greater(travelled, 3.2f, "Roll should travel ~3.7 m, got " + travelled);
            Assert.Less(vitals.Stamina, 85f, "Roll should spend 24 stamina");
        }

        [UnityTest]
        public IEnumerator RollMidairDoesNotStart()
        {
            yield return LoadLab();
            yield return Tap(Key.F);
            yield return null;
            yield return Tap(Key.Space);
            Assert.False(player.Rolling, "Roll must not start midair");
            yield return WaitUntil(() => capsule.isGrounded, 2f);
            Assert.False(player.Rolling);
        }

        [UnityTest]
        public IEnumerator CameraAimAndWallRetract()
        {
            yield return LoadLab();
            float yawBefore = rig.Yaw;
            rig.Aim(new Vector2(200, 0));
            Assert.AreEqual(yawBefore + 26f, rig.Yaw, 1f, "Aim should rotate yaw by delta * sensitivity");
            yield return Teleport(new Vector3(0, .04f, 11.8f));
            rig.Aim(new Vector2((180f - rig.Yaw) / rig.sensitivity, 0));
            yield return null;
            yield return null;
            var pivot = player.transform.position + Vector3.up * rig.pivotHeight;
            float dist = Vector3.Distance(rig.transform.position, pivot);
            Assert.Less(dist, 3.9f, "Camera should retract against the wall, distance=" + dist);
            Assert.Greater(dist, 0.05f);
        }

        [UnityTest]
        public IEnumerator PauseAndResume()
        {
            yield return LoadLab();
            yield return Tap(Key.Escape);
            yield return null;
            Assert.True(player.Paused);
            Assert.AreEqual(0f, Time.timeScale);
            yield return Tap(Key.Escape);
            yield return null;
            Assert.False(player.Paused);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator ResetRestoresSpawnAndVitals()
        {
            yield return LoadLab();
            yield return HoldFor(0.6f, Key.W);
            Assert.True(vitals.Spend(40), "Spend stamina before reset");
            yield return Tap(Key.R);
            yield return null;
            Assert.Less(Vector3.Distance(player.transform.position, new Vector3(0, .04f, -8)), 0.15f, "Reset position");
            Assert.AreEqual(100f, vitals.Health, 0.01f);
            Assert.AreEqual(100f, vitals.Stamina, 0.01f);
            Assert.False(player.Paused);
            Assert.False(player.Rolling);
        }
    }
}
