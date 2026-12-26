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
    /// PlayMode validation for V0.3: the scripted zombie on the shared 60 Hz
    /// timeline, physical contact against player hurtboxes, roll i-frames
    /// against a live attack, lock-on acquisition/release, and cover.
    /// </summary>
    public sealed class ZombiePlayTests : LabInputFixture
    {
        const string ScenePath = "Assets/Game/Scenes/CombatLab.unity";
        Keyboard keyboard;
        Mouse mouse;
        Survivor player;
        Zombie zombie;
        Vitals vitals;
        CharacterController capsule;
        CharacterController zombieCapsule;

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
            vitals = player.GetComponent<Vitals>();
            capsule = player.GetComponent<CharacterController>();
            zombie = player.zombie ?? Object.FindAnyObjectByType<Zombie>();
            Assert.NotNull(zombie, "Zombie present in CombatLab");
            zombie.SetAutonomous(false);
            zombie.approachSpeed = 0; // Keep distance fixtures fixed while injecting input.
            zombieCapsule = zombie.GetComponent<CharacterController>();
            Assert.AreEqual(100f, vitals.Health, 0.01f);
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

        IEnumerator TeleportZombie(Vector3 position, float yawDegrees)
        {
            zombieCapsule.enabled = false;
            zombie.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yawDegrees, 0));
            zombieCapsule.enabled = true;
            zombieCapsule.Move(Vector3.down * .08f);
            yield return null;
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

        IEnumerator Click(MouseButton button)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(button, true));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(button, false));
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

        IEnumerator WaitZombieFree(float timeout)
            => WaitUntil(() => zombie.State == ZombieState.Free, timeout, "zombie attack to finish");

        [Test]
        public void ZombieMoveDataMatchesRoadmap()
        {
            var moves = ZombieMoves.Defaults();
            Assert.AreEqual(4, moves.Length);
            Assert.AreEqual(36, moves[0].startupTicks, "Ankle sweep startup");
            Assert.AreEqual(12, moves[0].activeTicks, "Ankle sweep active");
            Assert.AreEqual(42, moves[0].recoveryTicks, "Ankle sweep recovery");
            Assert.AreEqual(24, moves[1].startupTicks, "Chest swipe startup");
            Assert.AreEqual(8, moves[1].activeTicks, "Chest swipe active");
            Assert.AreEqual(32, moves[1].recoveryTicks, "Chest swipe recovery");
            Assert.AreEqual(58, moves[2].startupTicks, "Overhead startup");
            Assert.AreEqual(7, moves[2].activeTicks, "Overhead active");
            Assert.AreEqual(50, moves[2].recoveryTicks, "Overhead recovery");
            Assert.True(moves[2].stagger, "Overhead staggers");
            Assert.AreEqual(StrikeKind.JumpStrike, moves[3].strikeKind);
            foreach (var move in moves)
                Assert.Greater(move.TotalTicks, 0, move.id + " has positive total");
        }

        [UnityTest]
        public IEnumerator ChestSwipeHitsPlayerAtCloseRange()
        {
            yield return LoadLab();
            yield return TeleportZombie(new Vector3(0, .04f, 1.0f), 180); // facing -z
            yield return TeleportFacing(new Vector3(0, .04f, 0), 0);      // facing +z, 1.0 m away
            Assert.True(zombie.TriggerAttack(1), "Swipe should trigger from Free");
            yield return WaitZombieFree(2f);
            Assert.Less(vitals.Health, 100f, "Swipe should damage the player");
        }

        [UnityTest]
        public IEnumerator AnkleSweepHitsPlantedFoot()
        {
            yield return LoadLab();
            yield return TeleportZombie(new Vector3(0, .04f, 1.0f), 180);
            yield return TeleportFacing(new Vector3(0, .04f, 0), 0);
            Assert.True(zombie.TriggerAttack(0), "Sweep should trigger from Free");
            yield return WaitZombieFree(3f);
            Assert.Less(vitals.Health, 100f, "Planted feet take the sweep");
        }

        [UnityTest]
        public IEnumerator JumpPhysicallyClearsAnkleSweep()
        {
            yield return LoadLab();
            yield return TeleportZombie(new Vector3(0,.04f,1),180);
            yield return TeleportFacing(new Vector3(0,.04f,0),0);
            Assert.True(zombie.TriggerAttack(0));
            yield return WaitUntil(() => zombie.ActionTick >= 20, 2f, "sweep windup");
            yield return TapKey(Key.F);
            yield return WaitUntil(() => zombie.ActionTick >= 36, 2f, "active sweep");
            Assert.Greater(player.transform.position.y, .5f);
            Assert.False(player.Invulnerable);
            yield return WaitZombieFree(3f);
            Assert.AreEqual(100f,vitals.Health);
        }

        [UnityTest]
        public IEnumerator RollThroughSwipeIsImmune()
        {
            yield return LoadLab();
            yield return TeleportZombie(new Vector3(0, .04f, 1.0f), 180);
            yield return TeleportFacing(new Vector3(0, .04f, 0), 0);
            Assert.True(zombie.TriggerAttack(1), "Swipe should trigger from Free");
            // Roll as the swipe reaches active frames: i-frames (ticks 5-18)
            // must cover the contact window.
            yield return WaitUntil(() => zombie.ActionTick >= 16, 2f, "swipe startup to end");
            yield return TapKey(Key.Space);
            yield return WaitZombieFree(2f);
            Assert.AreEqual(100f, vitals.Health, 0.01f, "Roll i-frames must block the swipe");
        }

        [UnityTest]
        public IEnumerator ZombieAttackMissesOutOfReach()
        {
            yield return LoadLab();
            yield return TeleportZombie(new Vector3(0, .04f, 2.5f), 180);
            yield return TeleportFacing(new Vector3(0, .04f, 0), 0); // 2.5 m away
            Assert.True(zombie.TriggerAttack(1), "Swipe should trigger from Free");
            yield return WaitZombieFree(2f);
            Assert.AreEqual(100f, vitals.Health, 0.01f, "No contact beyond reach");
        }

        [UnityTest]
        public IEnumerator JumpingStrikeLeapsAndHits()
        {
            yield return LoadLab();
            // Keep the 3 m approach away from the doorway header at z=3.
            yield return TeleportZombie(new Vector3(0, .04f, 0), 180);
            yield return TeleportFacing(new Vector3(0, .04f, -3f), 0);
            Assert.False(Physics.SphereCast(zombie.transform.position + Vector3.up * 1.54f,
                .32f, Vector3.up, out _, .8f, 1, QueryTriggerInteraction.Ignore),
                "Jump fixture requires unobstructed takeoff");
            Assert.True(zombie.TriggerAttack(3), "Jumping strike should trigger from Free");
            bool sawAirborne = false;
            float end = Time.time + 2f;
            while (Time.time < end && zombie.State != ZombieState.Free)
            {
                if (zombie.transform.position.y > .5f) sawAirborne = true;
                yield return null;
            }
            Assert.True(sawAirborne, "Jumping strike should leave the ground");
            Assert.Less(vitals.Health, 100f, "Jumping strike should damage the player");
        }

        [UnityTest]
        public IEnumerator CoverBlocksZombieSwipe()
        {
            yield return LoadLab();
            // Door wall at x = 2.3, z = 3 (thickness .4). Zombie on one side,
            // player on the other; the chest ray must stop at the wall.
            yield return TeleportZombie(new Vector3(2.3f, .04f, 2.4f), 0); // facing +z
            yield return TeleportFacing(new Vector3(2.3f, .04f, 3.7f), 180);
            Assert.True(zombie.TriggerAttack(1), "Swipe should trigger from Free");
            yield return WaitZombieFree(2f);
            Assert.AreEqual(100f, vitals.Health, 0.01f, "Cover must block zombie contact");
        }

        [UnityTest]
        public IEnumerator PlayerPunchHitsZombie()
        {
            yield return LoadLab();
            yield return TeleportZombie(new Vector3(0, .04f, 1.1f), 180);
            yield return TeleportFacing(new Vector3(0, .04f, 0), 0); // 1.1 m in front
            yield return Click(MouseButton.Left);
            yield return WaitUntil(() => player.State == CombatState.Free, 2f, "jab to finish");
            Assert.Less(zombie.Vitals.Health, 100f, "Fist contact should damage the zombie");
        }

        [UnityTest]
        public IEnumerator HitZombieEntersHitStun()
        {
            yield return LoadLab();
            zombie.TakeHit(new HitInfo(BodyPart.Torso, 10, false,
                zombie.transform.position + Vector3.up, Vector3.forward));
            Assert.AreEqual(ZombieState.HitStun, zombie.State);
            Assert.False(zombie.TriggerAttack(1), "Hit-stunned zombie cannot attack");
            Assert.AreEqual(90f, zombie.Vitals.Health, 0.01f);
            yield return WaitZombieFree(2f);
        }

        [UnityTest]
        public IEnumerator LockOnAcquiresNearestAndReleasesOnDeath()
        {
            yield return LoadLab();
            yield return TeleportZombie(new Vector3(1f, .04f, 0), 270); // 1 m to the +x
            yield return TeleportFacing(new Vector3(0, .04f, -1), 90);  // facing +x
            yield return TapKey(Key.Q);
            yield return null;
            Assert.IsNotNull(player.LockedTarget, "Q should lock onto the zombie");
            Assert.AreEqual(zombie.transform, player.LockedTarget);
            zombie.TakeHit(new HitInfo(BodyPart.Head, 999, true,
                zombie.transform.position + Vector3.up * 1.5f, Vector3.forward));
            Assert.True(zombie.IsDead);
            yield return null;
            yield return null;
            Assert.IsNull(player.LockedTarget, "Lock-on must release when the target dies");
        }

        [UnityTest]
        public IEnumerator ResetRevivesZombieAndPlayer()
        {
            yield return LoadLab();
            zombie.TakeHit(new HitInfo(BodyPart.Head, 999, true,
                zombie.transform.position + Vector3.up * 1.5f, Vector3.forward));
            Assert.True(zombie.IsDead);
            yield return TapKey(Key.R);
            Assert.False(zombie.IsDead);
            Assert.AreEqual(100f, zombie.Vitals.Health, 0.01f);
            Assert.AreEqual(100f, vitals.Health, 0.01f);
            Assert.Less(Vector3.Distance(zombie.transform.position, new Vector3(-2.2f, .04f, 7.5f)), .15f,
                "Zombie returns to spawn");
        }
    }
}
