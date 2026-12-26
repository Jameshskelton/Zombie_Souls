using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;

namespace LastBlock.Tests
{
    // Batch mode has no focused Game view. Keep synthetic input in the
    // player loop without changing the project's saved input preferences.
    public abstract class LabInputFixture
    {
        InputSettings.BackgroundBehavior previousBackground;
        InputSettings.EditorInputBehaviorInPlayMode previousRouting;
        bool background;
        float captureDelta;

        [SetUp]
        public void RouteTestInput()
        {
            if (!Application.isBatchMode) return;
            // A virtual button tap spans two rendered frames. Make sure
            // those frames include physics movement even on a fast batch runner.
            captureDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = CombatMath.TickDuration;
            background = Application.runInBackground;
            Application.runInBackground = true;
            // Replacing InputSystem.settings destroys Unity's temporary default
            // settings immediately. Change only the two values this fixture owns.
            var settings = InputSystem.settings;
            previousBackground = settings.backgroundBehavior;
            previousRouting = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        [TearDown]
        public void RestoreInput()
        {
            if (!Application.isBatchMode) return;
            try
            {
                var settings = InputSystem.settings;
                settings.editorInputBehaviorInPlayMode = previousRouting;
                settings.backgroundBehavior = previousBackground;
                Assert.AreEqual(previousRouting, InputSystem.settings.editorInputBehaviorInPlayMode);
                Assert.AreEqual(previousBackground, InputSystem.settings.backgroundBehavior);
            }
            finally
            {
                Application.runInBackground = background;
                Time.captureDeltaTime = captureDelta;
            }
        }
    }

    public sealed class AuditTests
    {
        [Test]
        public void ActiveWindowsAreHalfOpen()
        {
            foreach (var set in new[]{ FistMoves.Defaults(), ZombieMoves.Defaults() })
            foreach (var move in set)
            {
                Assert.AreEqual(MovePhase.Startup, move.PhaseAt(move.startupTicks - 1));
                Assert.AreEqual(MovePhase.Active, move.PhaseAt(move.startupTicks));
                Assert.AreEqual(MovePhase.Active, move.PhaseAt(move.startupTicks + move.activeTicks - 1));
                Assert.AreEqual(MovePhase.Recovery, move.PhaseAt(move.TotalTicks - move.recoveryTicks));
                Assert.AreEqual(MovePhase.Done, move.PhaseAt(move.TotalTicks));
            }
        }

        [Test]
        public void RollClockAndDistanceAtThreeFrameRates()
        {
            foreach (int rate in new[]{30,60,120})
            {
                int tick = 0, immune = 0;
                float distance = 0, acc = 0;
                for (int frame = 0; frame < rate; frame++)
                {
                    int count = CombatMath.Advance(ref acc, 1f / rate);
                    for (int i = 0; i < count; i++, tick++)
                    {
                        if (CombatMath.RollInvulnerableAt(tick)) immune++;
                        if (tick < 36)
                            distance += 3.7f * (CombatMath.RollFraction(tick + 1) - CombatMath.RollFraction(tick));
                    }
                }
                Assert.AreEqual(60, tick);
                Assert.AreEqual(14, immune);
                Assert.AreEqual(3.7f, distance, .0001f);
            }
        }

        [Test]
        public void FastSweepCrossesThinTarget()
        {
            var a = new Vector3(-3,0,0);
            var b = new Vector3(3,0,0);
            var point = new Vector3(.7f,0,0);
            Assert.Less((CombatResolver.Closest(a,b,point)-point).sqrMagnitude,.00001f);
            Assert.AreEqual(3f,CombatResolver.Closest(a,b,new Vector3(4,0,0)).x);
            Assert.AreEqual(-3f,CombatResolver.Closest(a,a,point).x);
        }

        [UnityTest]
        public IEnumerator ForcedContactAtRollBoundaries()
        {
            yield return SceneManager.LoadSceneAsync("Assets/Game/Scenes/CombatLab.unity");
            yield return null;
            var player = Object.FindAnyObjectByType<Survivor>();
            foreach (int tick in new[]{4,5,18,19})
            {
                player.Restart();
                player.SendMessage("StartRoll", Vector3.forward);
                for (int i=0; i<tick; i++) player.SendMessage("StepCombat");
                Assert.AreEqual(tick, player.RollTicks);
                player.TakeHit(new HitInfo(BodyPart.Torso,10,false,player.transform.position,Vector3.forward));
                Assert.AreEqual(tick == 5 || tick == 18 ? 100f : 90f, player.Vitals.Health);
            }
            player.Restart();
        }

        [UnityTest]
        public IEnumerator ResolveByOwnerAndRespectCover()
        {
            yield return SceneManager.LoadSceneAsync("Assets/Game/Scenes/CombatLab.unity");
            yield return null;
            var player = Object.FindAnyObjectByType<Survivor>();
            var dummy = player.dummy;
            Assert.NotNull(dummy);
            var log = new HitLog();
            var seen = new HashSet<Object>();
            var move = FistMoves.Defaults()[0];
            var chest = player.transform.position + Vector3.up * 1.3f;
            CombatResolver.Resolve(player,chest,move,chest,chest,6,chest,log,seen,null);
            Assert.AreEqual(100f,player.Vitals.Health);
            var center = dummy.transform.position + Vector3.up * 1.3f;
            var from = center - Vector3.forward;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = center - Vector3.forward * .5f;
            wall.transform.localScale = new Vector3(2,2,.05f);
            Physics.SyncTransforms();
            CombatResolver.Resolve(player,from,move,from,center,6,from,log,seen,null);
            Assert.AreEqual(0,dummy.HitCount);
            wall.SetActive(false);
            Object.Destroy(wall);
            for (int tick=6;tick<=8;tick++)
                CombatResolver.Resolve(player,from,move,center-Vector3.right,center+Vector3.right,tick,from,log,seen,null);
            Assert.AreEqual(1,dummy.HitCount);
            Assert.AreEqual(94f,dummy.Vitals.Health);
            Assert.AreEqual(1,log.Records.Count);
        }
    }
}
