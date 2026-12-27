using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastBlock.Tests
{
    public sealed class ImpactRuleTests
    {
        [Test]
        public void ContactPausesUseAuthoredRanges()
        {
            double ms=1000d/CombatMath.TickRate;
            Assert.That(ms*ImpactRules.StopTicks(ImpactWeight.Light),Is.InRange(35d,50.001d));
            Assert.That(ms*ImpactRules.StopTicks(ImpactWeight.Heavy),Is.InRange(65d,90d));
            Assert.That(ms*ImpactRules.StopTicks(ImpactWeight.Critical),Is.InRange(100d,130d));
        }

        [Test]
        public void HeavyClassIncludesNonStaggeringLunge()
        {
            foreach (var w in Melee.Set(FistMoves.Defaults()))
                for (int i=0;i<w.moves.Length;i++)
                    Assert.AreEqual(i==w.moves.Length-1 ? ImpactWeight.Heavy : ImpactWeight.Light,
                        ImpactRules.Weight(w.moves[i]),w.moves[i].id);
        }

        [Test]
        public void CriticalFlagChangesFeedbackWithoutChangingTiming()
        {
            var m=FistMoves.Defaults()[0];
            int ticks=m.TotalTicks;
            float damage=m.damage;
            m.critical=true;
            Assert.AreEqual(ImpactWeight.Critical,ImpactRules.Weight(m));
            Assert.AreEqual(ticks,m.TotalTicks);
            Assert.AreEqual(damage,m.damage);
        }

        [Test]
        public void ImpactSoundsFollowStrikingMaterial()
        {
            foreach (var w in Melee.Set(FistMoves.Defaults()))
                foreach (var move in w.moves)
                    Assert.AreEqual(w.kind switch { WeaponKind.Fists=>ImpactCue.Fist,WeaponKind.Plank=>ImpactCue.Wood,
                        _=>ImpactCue.Steel },ImpactRules.Material(move.swing));
        }

        [Test]
        public void StaminaBreathingHasSeparateStartAndStopThresholds()
        {
            Assert.IsTrue(ImpactRules.Winded(.19f,false));
            Assert.IsFalse(ImpactRules.Winded(.25f,false));
            Assert.IsTrue(ImpactRules.Winded(.25f,true));
            Assert.IsFalse(ImpactRules.Winded(.33f,true));
        }

        [Test]
        public void CameraImpactIsOrderedAndBounded()
        {
            float a=ImpactRules.Displacement(ImpactWeight.Light);
            float b=ImpactRules.Displacement(ImpactWeight.Heavy);
            float c=ImpactRules.Displacement(ImpactWeight.Critical);
            Assert.GreaterOrEqual(a,.02f);
            Assert.Less(a,b);
            Assert.Less(b,c);
            Assert.LessOrEqual(c,.08f);
        }

        [Test]
        public void BufferUsesClosestWholeTicksBelow120Milliseconds()
        {
            Assert.LessOrEqual(CombatMath.BufferTicks*CombatMath.TickDuration,.12f);
            Assert.Greater((CombatMath.BufferTicks+1)*CombatMath.TickDuration,.12f);
        }
    }

    public sealed class ImpactPlayTests : LabInputFixture
    {
        Survivor player;
        Zombie zombie;
        Mouse mouse;
        CombatImpact fx=>player.Impact;

        [SetUp]
        public void Devices()
        {
            Time.timeScale=1;
            mouse=InputSystem.AddDevice<Mouse>();
        }

        [TearDown]
        public void Cleanup()
        {
            if (mouse!=null) InputSystem.RemoveDevice(mouse);
            Time.timeScale=1;
        }

        static void Place(Component actor,float z,float yaw)
        {
            var cc=actor.GetComponent<CharacterController>();
            cc.enabled=false;
            actor.transform.SetPositionAndRotation(new Vector3(0,.04f,z),Quaternion.Euler(0,yaw,0));
            cc.enabled=true;
            cc.Move(Vector3.down*.08f);
        }

        IEnumerator Open(float range=1)
        {
            yield return SceneManager.LoadSceneAsync("Assets/Game/Scenes/CombatLab.unity");
            yield return null;
            player=Object.FindAnyObjectByType<Survivor>();
            zombie=player.zombie;
            zombie.SetAutonomous(false);
            zombie.approachSpeed=0;
            Place(player,0,0);
            Place(zombie,range,180);
            yield return null;
        }

        IEnumerator Press(MouseButton button)
        {
            InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(button,true));
            yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState());
            yield return null;
        }

        IEnumerator Hit(MouseButton button=MouseButton.Left)
        {
            yield return Press(button);
            for(int i=0;i<90 && fx.Contacts==0;i++) yield return null;
            Assert.AreEqual(1,fx.Contacts);
        }

        // Force the more distant region to register first. Sweep through
        // both regions in a single tick and check the actual anatomical result.
        IEnumerator OrderedStrike(bool fromAbove)
        {
            yield return Open();
            var torso=zombie.pose.spine.GetComponent<Hurtbox>();
            var head=zombie.pose.head.GetComponent<Hurtbox>();
            var nearer=fromAbove ? head : torso;
            nearer.enabled=false;
            nearer.enabled=true;
            torso.WorldCenters(out var chest,out _);
            head.WorldCenters(out var crown,out _);
            var axis=(crown-chest).normalized;
            var top=crown+axis*.5f;
            var bottom=chest-axis*.1f;
            var move=player.moves[0];
            var log=new HitLog();
            log.Begin(1);
            var hits=CombatResolver.Resolve(player,player.transform.position+Vector3.up*1.3f,
                move,fromAbove ? top : bottom,fromAbove ? bottom : top,move.startupTicks,
                player.transform.position,log,new System.Collections.Generic.HashSet<Object>(),null);
            Assert.AreEqual(1,hits.Count);
            Assert.AreEqual(fromAbove ? BodyPart.Head : BodyPart.Torso,hits[0].Part);
            Assert.AreEqual(fromAbove ? 9f : 6f,hits[0].Damage,.001f);
            Assert.AreEqual(fromAbove ? 18 : 12,zombie.ActionTick);
            Assert.AreEqual(1,fx.Contacts);
        }

        [UnityTest]
        public IEnumerator TorsoOverlapWinsEvenWhenHeadRegisteredFirst()
            => OrderedStrike(false);

        [UnityTest]
        public IEnumerator DescendingSweepStillEarnsHeadBonus()
            => OrderedStrike(true);

        [UnityTest]
        public IEnumerator JabStopsBothTimelinesAndAcceptsInput()
        {
            yield return Open();
            yield return Hit();
            int tick=player.ActionTick;
            Assert.AreEqual(3,fx.Remaining);
            Assert.AreEqual(12,zombie.ActionTick);
            yield return Press(MouseButton.Right);
            Assert.AreEqual(BufferedAction.Heavy,player.BufferedInput);
            Assert.AreEqual(tick,player.ActionTick);
            Assert.AreEqual(12,zombie.ActionTick);
            Assert.AreEqual(1f,Time.timeScale);
            for(int i=0;i<5;i++) yield return null;
            Assert.Greater(player.ActionTick,tick);
            Assert.Less(zombie.ActionTick,12);
        }

        [UnityTest]
        public IEnumerator HeavyHitHoldsFiveTicksAndStunsForTwentyFour()
        {
            yield return Open();
            yield return Hit(MouseButton.Right);
            Assert.AreEqual(5,fx.Remaining);
            Assert.AreEqual(24,zombie.ActionTick);
            Assert.AreEqual(ZombieState.HitStun,zombie.State);
        }

        [UnityTest]
        public IEnumerator CriticalProfileRunsThroughRealResolver()
        {
            yield return Open();
            player.moves[0].critical=true;
            yield return Hit();
            Assert.AreEqual(7,fx.Remaining);
            Assert.AreEqual(94,zombie.Vitals.Health,.01f);
        }

        [UnityTest]
        public IEnumerator ContactEmitsOnceAndRestartClearsWounds()
        {
            yield return Open();
            yield return Hit();
            for (int i=0;i<25;i++) yield return null;
            Assert.AreEqual(1,fx.Swings);
            Assert.AreEqual(1,fx.Contacts);
            Assert.AreEqual(1,fx.Wounds);
            Assert.AreEqual(0,fx.Misses);
            Assert.AreEqual(ImpactCue.Fist,fx.LastCue);
            player.Restart();
            Assert.AreEqual(0,fx.Wounds);
            Assert.AreEqual(0,fx.Remaining);
            Assert.AreEqual(0,player.cameraRig.Impulse.sqrMagnitude);
        }

        [UnityTest]
        public IEnumerator WhiffHasSwingAndMissWithoutContactEffects()
        {
            yield return Open(2.5f);
            yield return Press(MouseButton.Left);
            for (int i=0;i<25;i++) yield return null;
            Assert.AreEqual(1,fx.Swings);
            Assert.AreEqual(1,fx.Misses);
            Assert.AreEqual(ImpactCue.Miss,fx.LastCue);
            Assert.AreEqual(0,fx.Contacts);
            Assert.AreEqual(0,fx.Wounds);
        }

        [UnityTest]
        public IEnumerator InterruptedWindupDoesNotReportMiss()
        {
            yield return Open();
            yield return Press(MouseButton.Right);
            player.TakeHit(new HitInfo(BodyPart.Torso,1,false,Vector3.zero,Vector3.right));
            for(int i=0;i<24;i++) yield return null;
            Assert.AreEqual(0,fx.Misses);
            Assert.AreEqual(0,fx.Swings);
        }

        [UnityTest]
        public IEnumerator CameraKickDecaysAndAllowsOptOut()
        {
            yield return Open();
            var rig=player.cameraRig;
            rig.Kick(Vector3.forward,.06f);
            Assert.AreEqual(.06f,rig.Impulse.magnitude,.001f);
            for(int i=0;i<18;i++) yield return null;
            Assert.Less(rig.Impulse.magnitude,.001f);
            rig.impactScale=0;
            rig.Kick(Vector3.forward,.08f);
            Assert.AreEqual(0,rig.Impulse.sqrMagnitude);
        }

        [UnityTest]
        public IEnumerator WindedLoopStopsAfterStaminaRecovery()
        {
            yield return Open();
            Assert.IsTrue(player.Vitals.Spend(90));
            yield return null;
            yield return null;
            Assert.IsTrue(fx.Breathing);
            player.Vitals.Restore();
            yield return null;
            yield return null;
            Assert.IsFalse(fx.Breathing);
        }

        [UnityTest]
        public IEnumerator ZombieSwipeTriggersIncomingFeedback()
        {
            yield return Open();
            Assert.IsTrue(zombie.TriggerAttack(1));
            for(int i=0;i<70 && fx.Contacts==0;i++) yield return null;
            Assert.Less(player.Vitals.Health,100);
            Assert.AreEqual(1,fx.Contacts);
            Assert.AreEqual(1,fx.Wounds);
            Assert.AreEqual(3,fx.Remaining);
        }

        [UnityTest]
        public IEnumerator PausePreservesHitstopAndResetCancelsIt()
        {
            yield return Open();
            yield return Hit();
            int remaining=fx.Remaining;
            player.SetPause(true);
            yield return null;
            yield return null;
            Assert.AreEqual(remaining,fx.Remaining);
            player.Restart();
            Assert.AreEqual(0,fx.Remaining);
            Assert.IsFalse(player.Paused);
        }
    }
}
