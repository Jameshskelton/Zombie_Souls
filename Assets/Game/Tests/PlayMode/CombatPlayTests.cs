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
    /// PlayMode validation for V0.2 combat foundation: tick-based punches,
    /// swept damage volumes against dummy hurtboxes, roll i-frames, input
    /// buffering, hit reaction and death. Input is injected through virtual
    /// Keyboard/Mouse devices through the real LabInput map.
    /// </summary>
    public sealed class CombatPlayTests : LabInputFixture
    {
        const string ScenePath = "Assets/Game/Scenes/CombatLab.unity";
        Keyboard keyboard;
        Mouse mouse;
        Survivor player;
        Vitals vitals;
        TrainingDummy dummy;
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
            capsule = player.GetComponent<CharacterController>();
            dummy = player.dummy ?? Object.FindAnyObjectByType<TrainingDummy>();
            Assert.NotNull(dummy, "Training Dummy present in CombatLab");
            Assert.AreEqual(100f, dummy.Vitals.Health, 0.01f);
        }

        IEnumerator TeleportFacing(Vector3 position, float yawDegrees)
        {
            capsule.enabled = false;
            player.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yawDegrees, 0));
            capsule.enabled = true;
            capsule.Move(Vector3.down * .08f);
            yield return null;
            yield return null;
        }

        IEnumerator Click(MouseButton button)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(button, true));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(button, false));
            yield return null;
        }

        IEnumerator TapKey(Key key)
        {
            var state = new KeyboardState();
            state.Set(key, true);
            InputSystem.QueueStateEvent(keyboard, state);
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        IEnumerator WaitUntil(System.Func<bool> condition, float timeout, string what)
        {
            float end = Time.time + timeout;
            while (Time.time < end)
            {
                if (condition()) yield break;
                yield return null;
            }
            Assert.Fail("Timed out waiting for " + what);
        }

        IEnumerator WaitAttackEnd(float timeout)
            => WaitUntil(() => player.State == CombatState.Free, timeout, "attack to finish");

        [Test]
        public void RollInvulnerableWindowTicks()
        {
            Assert.False(CombatMath.RollInvulnerableAt(4));
            Assert.True(CombatMath.RollInvulnerableAt(5));
            Assert.True(CombatMath.RollInvulnerableAt(18));
            Assert.False(CombatMath.RollInvulnerableAt(19));
        }

        [Test]
        public void FistMoveDataDefaults()
        {
            var moves = FistMoves.Defaults();
            Assert.AreEqual(3, moves.Length);
            Assert.AreEqual(8f, moves[0].staminaCost, 0.01f, "Jab stamina");
            Assert.AreEqual(20f, moves[2].staminaCost, 0.01f, "Heavy stamina");
            Assert.True(moves[2].stagger, "Heavy staggers");
            Assert.False(moves[0].allowMultiHit, "Single-hit by default");
        }

        [UnityTest]
        public IEnumerator PunchHitsDummyOnceAtMarkedDistance()
        {
            yield return LoadLab();
            yield return TeleportFacing(new Vector3(0, .04f, 4.5f), 0); // 1.0 m in front of the dummy
            yield return Click(MouseButton.Left);
            yield return WaitAttackEnd(2f);
            Assert.AreEqual(1, dummy.HitCount, "Dummy should be struck once");
            Assert.AreEqual(100f, player.Vitals.Health, "No self-hit");
            Assert.Less(dummy.Vitals.Health, 100f);
            Assert.AreEqual(1, player.HitLog.Records.Count, "One hit per attack, per target");
            Assert.Greater(player.LastReach, 0.5f, "Reach recorded from starting foot");
            Assert.Less(player.LastReach, 2.5f);
        }

        [UnityTest]
        public IEnumerator PunchMissesOutOfReach()
        {
            yield return LoadLab();
            yield return TeleportFacing(new Vector3(0, .04f, 2.5f), 0); // 3.0 m away
            yield return Click(MouseButton.Left);
            yield return WaitAttackEnd(2f);
            Assert.AreEqual(0, dummy.HitCount, "No contact beyond reach");
            Assert.AreEqual(100f, dummy.Vitals.Health, 0.01f);
        }

        [UnityTest]
        public IEnumerator LightPunchCostsEightStamina()
        {
            yield return LoadLab();
            yield return Click(MouseButton.Left);
            Assert.AreEqual(92f, vitals.Stamina, .01f, "Jab spends 8 before regeneration");
        }

        [UnityTest]
        public IEnumerator HeavyPunchStaggersDummy()
        {
            yield return LoadLab();
            yield return TeleportFacing(new Vector3(0, .04f, 4.4f), 0); // 1.1 m in front
            yield return Click(MouseButton.Right);
            bool sawStagger = false;
            float end = Time.time + 2f;
            while (Time.time < end && player.State != CombatState.Free)
            {
                if (dummy.Staggered) sawStagger = true;
                yield return null;
            }
            Assert.GreaterOrEqual(dummy.HitCount, 1, "Heavy punch should connect");
            Assert.LessOrEqual(dummy.Vitals.Health, 84f, "Heavy deals 16 damage");
            Assert.True(sawStagger || dummy.LastHit.Stagger, "Heavy should stagger");
        }

        [UnityTest]
        public IEnumerator BufferedHeavyFiresAfterJab()
        {
            yield return LoadLab();
            yield return TeleportFacing(new Vector3(0, .04f, 4.5f), 0);
            yield return Click(MouseButton.Left); // jab
            yield return WaitUntil(() => player.ActionTick >= 13, 1f, "late jab recovery");
            yield return Click(MouseButton.Right); // buffered
            Assert.AreEqual(BufferedAction.Heavy, player.BufferedInput);
            yield return WaitUntil(() => player.Action == "HeavyHook", 2f, "buffered heavy to fire");
            yield return WaitAttackEnd(2f);
        }

        [UnityTest]
        public IEnumerator RollHasInvulnerableWindow()
        {
            yield return LoadLab();
            yield return TapKey(Key.Space);
            bool sawInvulnerable = false;
            float end = Time.time + 1.0f;
            while (Time.time < end && player.State == CombatState.Rolling)
            {
                if (player.Invulnerable) sawInvulnerable = true;
                yield return null;
            }
            Assert.True(sawInvulnerable, "Roll should become invulnerable during ticks 5-18");
            Assert.False(player.Invulnerable, "Invulnerability ends after the roll window");
        }

        [UnityTest]
        public IEnumerator JumpGrantsNoInvulnerability()
        {
            yield return LoadLab();
            yield return TapKey(Key.F);
            yield return null;
            Assert.False(capsule.isGrounded, "Should be airborne");
            Assert.False(player.Invulnerable, "Jump never grants immunity");
        }

        [UnityTest]
        public IEnumerator HitReactionStunsAndRestoresControl()
        {
            yield return LoadLab();
            player.TakeHit(new HitInfo(BodyPart.Torso, 10, false,
                player.transform.position + player.transform.forward, player.transform.forward));
            Assert.AreEqual(CombatState.HitStun, player.State);
            Assert.AreEqual(90f, vitals.Health, 0.01f);
            yield return WaitUntil(() => player.State == CombatState.Free, 2f, "hit stun to end");
        }

        [UnityTest]
        public IEnumerator DeathBlocksInputUntilReset()
        {
            yield return LoadLab();
            player.TakeHit(new HitInfo(BodyPart.Head, 200, true,
                player.transform.position + Vector3.up * 1.5f, player.transform.forward));
            Assert.True(player.IsDead);
            Assert.AreEqual("Dead", player.Action);
            var keys = new KeyboardState();
            keys.Set(Key.W, true);
            InputSystem.QueueStateEvent(keyboard, keys);
            var before = player.transform.position;
            yield return new WaitForSeconds(.3f);
            Assert.Less(Vector3.Distance(player.transform.position, before), .1f, "Dead player must not move");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return TapKey(Key.R);
            Assert.False(player.IsDead);
            Assert.AreEqual(100f, vitals.Health, 0.01f);
            Assert.Less(Vector3.Distance(player.transform.position, new Vector3(0, .04f, -8)), .15f);
        }

        [UnityTest]
        public IEnumerator InterruptedStartupCannotDamageDummy()
        {
            yield return LoadLab();
            yield return TeleportFacing(new Vector3(0,.04f,4.5f),0);
            yield return Click(MouseButton.Right);
            Assert.AreEqual(MovePhase.Startup, player.CurrentPhase);
            player.TakeHit(new HitInfo(BodyPart.Torso, 1, false, Vector3.zero, Vector3.zero));
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(0,dummy.HitCount);
            Assert.AreEqual(BufferedAction.None,player.BufferedInput);
        }

        [UnityTest]
        public IEnumerator FailedLightDoesNotAdvanceCombo()
        {
            yield return LoadLab();
            Assert.IsTrue(vitals.Spend(94));
            yield return Click(MouseButton.Left);
            Assert.AreEqual(CombatState.Free,player.State);
            vitals.Restore();
            yield return Click(MouseButton.Left);
            Assert.AreEqual("Jab", player.Action);
            yield return WaitAttackEnd(2);
            yield return Click(MouseButton.Left);
            Assert.AreEqual("Cross", player.Action);
            player.Restart();
            yield return Click(MouseButton.Left);
            Assert.AreEqual("Jab", player.Action);
        }

        [UnityTest]
        public IEnumerator CoverBlocksDamageRay()
        {
            yield return LoadLab();
            Assert.True(CombatResolver.Occluded(new Vector3(2.3f, 1.3f, 2.5f), new Vector3(2.3f, 1.3f, 3.5f), 1),
                "Door wall stops contact");
            Assert.False(CombatResolver.Occluded(new Vector3(0, 1.3f, 2.5f), new Vector3(0, 1.3f, 3.5f), 1),
                "Doorway gap does not block");
        }
    }
}
