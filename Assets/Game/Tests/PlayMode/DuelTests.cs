using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastBlock.Tests
{
    public sealed class DuelRuleTests
    {
        static DuelDamage Wound(BodyPart part)
        {
            var d=new DuelDamage();
            d.Apply(part,18,false,false);
            return d;
        }

        [Test]
        public void SingleJabLeavesPoise()
        {
            var d=new DuelDamage();
            d.Apply(BodyPart.Torso,6,false,false);
            Assert.That(d.Poise,Is.InRange(1f,DuelDamage.Stability-1));
        }
        [Test]
        public void RepeatedLightsBreakStance()
        {
            var d=new DuelDamage();
            for(int i=0;i<5;i++) d.Apply(BodyPart.Torso,6,false,false);
            Assert.IsTrue(d.Broken);
        }
        [Test]
        public void ACommittedSlamCanBreakFromFull()
        {
            var d=new DuelDamage();
            d.Apply(BodyPart.Torso,42,true,false);
            Assert.AreEqual(DuelDamage.OpenTicks,d.Opening);
        }
        [Test]
        public void PoiseRecoversAfterDelay()
        {
            var d=Wound(BodyPart.Torso);
            float before=d.Poise;
            for(int i=0;i<DuelDamage.RegenDelay;i++) d.Tick();
            Assert.AreEqual(before,d.Poise);
            for(int i=0;i<200;i++) d.Tick();
            Assert.AreEqual(DuelDamage.Stability,d.Poise);
        }
        [Test]
        public void MoreContactPostponesPoiseRecovery()
        {
            var d=Wound(BodyPart.Torso);
            for(int i=0;i<DuelDamage.RegenDelay-1;i++) d.Tick();
            d.Apply(BodyPart.Torso,6,false,false);
            float before=d.Poise;
            d.Tick(); d.Tick();
            Assert.AreEqual(before,d.Poise);
        }
        [Test]
        public void OpeningCannotBeExtendedByLightSpam()
        {
            var d=new DuelDamage();
            d.Apply(BodyPart.Torso,42,true,false);
            for(int i=1;i<DuelDamage.OpenTicks;i++) { d.Tick(); d.Apply(BodyPart.Torso,1,false,false); }
            Assert.AreEqual(1,d.Opening);
            d.Tick();
            Assert.IsFalse(d.Broken);
        }
        [Test]
        public void CriticalRestoresStabilityButNotLimbs()
        {
            var d=Wound(BodyPart.LeftArm);
            d.Apply(BodyPart.Torso,42,true,false);
            d.Apply(BodyPart.Torso,36,true,true);
            Assert.AreEqual(DuelDamage.Stability,d.Poise);
            Assert.IsTrue(d.Disabled(BodyPart.LeftArm));
        }
        [Test]
        public void PerfectOnlyAtStartOfImmunity()
        {
            for(int i=0;i<36;i++) Assert.AreEqual(i>=5 && i<=8,DuelDamage.Perfect(i));
        }
        [Test]
        public void RewardsDoNotStack()
        {
            Assert.AreEqual(22.5f,DuelDamage.Amount(BodyPart.Torso,10,true,true));
            Assert.AreEqual(17.5f,DuelDamage.Amount(BodyPart.Torso,10,false,true));
        }
        [Test]
        public void HeadRaisesDamageAndStun()
        {
            Assert.AreEqual(15,DuelDamage.Amount(BodyPart.Head,10,false,false));
            Assert.Greater(DuelDamage.Stun(false,BodyPart.Head),DuelDamage.Stun(false,BodyPart.Torso));
        }
        [Test]
        public void LimbTraumaIsLocalAndCumulative()
        {
            var d=new DuelDamage();
            d.Apply(BodyPart.RightLeg,10,false,false);
            d.Apply(BodyPart.LeftLeg,10,false,false);
            Assert.IsFalse(d.Limping);
            d.Apply(BodyPart.LeftLeg,8,false,false);
            Assert.IsTrue(d.Limping);
            Assert.IsFalse(d.Crawling);
        }
        [Test]
        public void OneLegLosesLeapButKeepsSwipe()
        {
            var d=Wound(BodyPart.RightLeg);
            var moves=ZombieMoves.Defaults();
            Assert.IsFalse(d.Allows(moves[3]));
            Assert.IsTrue(d.Allows(moves[1]));
            Assert.Less(d.Speed,1);
        }
        [Test]
        public void SupportArmLosesTwoHandedMoves()
        {
            var d=Wound(BodyPart.LeftArm);
            var moves=ZombieMoves.Defaults();
            Assert.IsFalse(d.Allows(moves[2]));
            Assert.IsFalse(d.Allows(moves[3]));
            Assert.IsTrue(d.Allows(moves[0]));
        }
        [Test]
        public void StrikingArmForcesBite()
        {
            var d=Wound(BodyPart.RightArm);
            Assert.IsTrue(d.NeedsBite);
            foreach(var m in ZombieMoves.Defaults()) Assert.IsFalse(d.Allows(m));
        }
        [Test]
        public void CrawlIsSlowerThanLimp()
        {
            var d=Wound(BodyPart.LeftLeg);
            float limp=d.Speed;
            d.Apply(BodyPart.RightLeg,18,false,false);
            Assert.IsTrue(d.Crawling);
            Assert.That(d.Speed,Is.InRange(.01f,limp-.01f));
        }
        [Test]
        public void ResetClearsAllImpairments()
        {
            var d=Wound(BodyPart.RightArm);
            d.Apply(BodyPart.RightLeg,42,true,false);
            d.Reset();
            Assert.IsFalse(d.Broken || d.Limping || d.NeedsBite);
            Assert.AreEqual(1,d.Speed);
        }
        [Test]
        public void AiExcludesDisabledActionsBeforeDrawing()
        {
            var ai=new ZombieTactics();
            ai.Reset(99,1);
            var d=Wound(BodyPart.LeftArm);
            for(int i=1;i<=100;i++)
            {
                var kind=ai.Choose(i,new DuelObservation(1),ZombieMoves.Defaults(),1,d);
                Assert.IsTrue(kind==StrikeKind.Sweep || kind==StrikeKind.Swipe);
            }
        }
        [Test]
        public void BiteRespectsReachAndCooldown()
        {
            var ai=new ZombieTactics();
            ai.Reset(44,1);
            var moves=new[]{new MoveData {strikeKind=StrikeKind.Bite}};
            Assert.AreEqual(StrikeKind.None,ai.Choose(2,new DuelObservation(1.7f),moves,1));
            Assert.AreEqual(StrikeKind.Bite,ai.Choose(3,new DuelObservation(.9f),moves,1));
            ai.Commit(StrikeKind.Bite,3,60);
            Assert.AreEqual(StrikeKind.None,ai.Choose(4,new DuelObservation(.9f),moves,1));
        }
    }

    public sealed class DuelPlayTests : LabInputFixture
    {
        Keyboard keys;
        Mouse mouse;
        Survivor p;
        Zombie z;

        [SetUp]
        public void Setup()
        {
            Time.timeScale=1;
            keys=InputSystem.AddDevice<Keyboard>();
            mouse=InputSystem.AddDevice<Mouse>();
        }

        [TearDown]
        public void Cleanup()
        {
            if (keys!=null) InputSystem.RemoveDevice(keys);
            if (mouse!=null) InputSystem.RemoveDevice(mouse);
            Time.timeScale=1;
        }

        static void Place(Component actor,float depth,float yaw)
        {
            var cc=actor.GetComponent<CharacterController>();
            cc.enabled=false;
            actor.transform.SetPositionAndRotation(new Vector3(0,.04f,depth),Quaternion.Euler(0,yaw,0));
            cc.enabled=true;
            cc.Move(Vector3.down*.08f);
        }

        IEnumerator Open(float range=1)
        {
            yield return SceneManager.LoadSceneAsync("Assets/Game/Scenes/CombatLab.unity");
            yield return null;
            p=Object.FindAnyObjectByType<Survivor>();
            z=p.zombie;
            z.SetAutonomous(false);
            z.approachSpeed=0;
            Place(p,0,0);
            Place(z,range,180);
            yield return null;
        }

        void Hurt(BodyPart part,float damage=18,bool stagger=false)
            =>z.TakeHit(new HitInfo(part,damage,stagger,z.transform.position,Vector3.zero));

        IEnumerator FinishStun()
        {
            for(int i=0;i<160 && z.State==ZombieState.HitStun;i++) yield return null;
            Assert.AreEqual(ZombieState.Free,z.State);
        }

        IEnumerator Strike(bool heavy=false,bool low=false)
        {
            InputSystem.QueueStateEvent(keys,low?new KeyboardState(Key.LeftAlt):new KeyboardState());
            InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(heavy?MouseButton.Right:MouseButton.Left,true));
            yield return null;
            InputSystem.QueueStateEvent(keys,new KeyboardState());
            InputSystem.QueueStateEvent(mouse,new MouseState());
            for(int i=0;i<100 && p.State==CombatState.Attacking && p.HitLog.Records.Count==0;i++) yield return null;
        }

        IEnumerator RollTo(int tick)
        {
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.Space));
            yield return null;
            InputSystem.QueueStateEvent(keys,new KeyboardState());
            for(int i=0;i<35 && p.RollTicks<tick;i++) yield return null;
            Assert.AreEqual(tick,p.RollTicks);
        }

        void SweepThroughPlayer(int id)
        {
            var torso=p.pose.spine.GetComponent<Hurtbox>();
            torso.WorldCenters(out var center,out _);
            var log=new HitLog();
            log.Begin(id);
            var move=ZombieMoves.Defaults()[1];
            CombatResolver.Resolve(z,z.transform.position+Vector3.up,move,center-Vector3.right*.2f,
                center+Vector3.right*.2f,move.startupTicks,z.transform.position,log,new HashSet<Object>(),null);
        }

        [UnityTest]
        public IEnumerator StanceBreakStopsAttackUntilRecovery()
        {
            yield return Open();
            Assert.IsTrue(z.TriggerAttack(1));
            Hurt(BodyPart.Torso,36,true);
            Assert.IsTrue(z.Injury.Broken);
            Assert.IsFalse(z.TriggerAttack(1));
            yield return FinishStun();
            Assert.IsFalse(z.Injury.Broken);
            Assert.AreEqual(100,p.Vitals.Health);
        }

        [UnityTest]
        public IEnumerator CriticalUsesActualContactAndLogsDamage()
        {
            yield return Open();
            Hurt(BodyPart.Torso,36,true);
            float before=z.Vitals.Health;
            yield return Strike(true);
            Assert.IsTrue(z.CriticalReceived);
            Assert.IsFalse(z.Injury.Broken);
            Assert.AreEqual(7,p.Impact.Remaining);
            Assert.AreEqual(before-z.Vitals.Health,p.HitLog.Records[0].Damage,.001f);
            Assert.IsFalse(p.moves[2].critical);
        }

        [UnityTest]
        public IEnumerator MissedHeavyDoesNotConsumeOpening()
        {
            yield return Open(2.7f);
            Hurt(BodyPart.Torso,36,true);
            yield return Strike(true);
            Assert.IsTrue(z.Injury.Broken);
            Assert.IsFalse(z.CriticalReceived);
            Assert.AreEqual(0,p.HitLog.Records.Count);
        }

        [UnityTest]
        public IEnumerator HeadDamageAndStunReachTheStateMachine()
        {
            yield return Open();
            Hurt(BodyPart.Head,10);
            Assert.AreEqual(85,z.Vitals.Health);
            Assert.AreEqual(18,z.ActionTick);
        }

        [UnityTest]
        public IEnumerator RightArmDamageReplacesScriptedMoves()
        {
            yield return Open(.78f);
            Hurt(BodyPart.RightArm);
            yield return FinishStun();
            Assert.IsFalse(z.TriggerAttack(1));
            Assert.IsTrue(z.TriggerAttack(0));
            Assert.AreEqual("Bite",z.Action);
            for(int i=0;i<45;i++) yield return null;
            Assert.Less(p.Vitals.Health,100);
        }

        [UnityTest]
        public IEnumerator CrawlerLowersPhysicalRigAndCanBite()
        {
            yield return Open(.9f);
            Hurt(BodyPart.LeftLeg); Hurt(BodyPart.RightLeg);
            yield return FinishStun();
            Assert.Less(z.pose.head.position.y,.9f);
            Assert.Less(z.GetComponent<CharacterController>().height,1);
            Assert.IsTrue(z.TriggerAttack(0));
            for(int i=0;i<48;i++) yield return null;
            Assert.Less(p.Vitals.Health,100);
        }

        [UnityTest]
        public IEnumerator RestartRestoresStandingCollision()
        {
            yield return Open();
            float height=z.GetComponent<CharacterController>().height;
            Hurt(BodyPart.LeftLeg); Hurt(BodyPart.RightLeg);
            p.Restart();
            Assert.AreEqual(height,z.GetComponent<CharacterController>().height,.001f);
            Assert.IsFalse(z.Injury.Crawling);
            Assert.AreEqual(4,z.Options.Length);
        }

        [UnityTest]
        public IEnumerator CrawlerAutonomouslyClosesAndAttacks()
        {
            yield return Open(1.8f);
            Hurt(BodyPart.LeftLeg); Hurt(BodyPart.RightLeg);
            z.approachSpeed=2.2f;
            z.SetAutonomous(true);
            for(int i=0;i<250 && z.TriggeredAttacks==0;i++) yield return null;
            Assert.Greater(z.TriggeredAttacks,0);
            Assert.AreEqual("Bite",z.Action);
        }

        [UnityTest]
        public IEnumerator LowAttackCanReachCrawler()
        {
            yield return Open(1.25f);
            Hurt(BodyPart.LeftLeg); Hurt(BodyPart.RightLeg);
            yield return FinishStun();
            yield return Strike(false,true);
            Assert.AreEqual(1,p.HitLog.Records.Count);
        }

        [UnityTest]
        public IEnumerator PerfectContactGrantsOneCounter()
        {
            yield return Open(2.5f);
            yield return RollTo(6);
            SweepThroughPlayer(12);
            Assert.AreEqual(DuelDamage.CounterTicks,p.CounterWindow);
            Assert.AreEqual(100,p.Vitals.Health);
            yield return null;
            int remaining=p.CounterWindow;
            SweepThroughPlayer(12);
            Assert.AreEqual(remaining,p.CounterWindow);
            for(int i=0;i<48 && p.Rolling;i++) yield return null;
            Place(p,0,0); Place(z,1,180);
            yield return null;
            yield return Strike();
            Assert.IsTrue(z.CounterReceived);
            Assert.AreEqual(0,p.CounterWindow);
            Assert.Greater(p.HitLog.Records[0].Damage,p.moves[0].damage);
        }

        [UnityTest]
        public IEnumerator LaterIframesProtectWithoutCounter()
        {
            yield return Open(2.5f);
            yield return RollTo(12);
            SweepThroughPlayer(13);
            Assert.AreEqual(100,p.Vitals.Health);
            Assert.AreEqual(0,p.CounterWindow);
        }

        [UnityTest]
        public IEnumerator PerfectWindowCannotTriggerThroughCover()
        {
            yield return Open(2.5f);
            yield return RollTo(6);
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position=new Vector3(0,1.5f,2.16f);
            wall.transform.localScale=new Vector3(4,3,.08f);
            Physics.SyncTransforms();
            SweepThroughPlayer(14);
            Object.Destroy(wall);
            Assert.AreEqual(0,p.CounterWindow);
        }

        [UnityTest]
        public IEnumerator CounterExpiresOnCombatClock()
        {
            yield return Open(2.5f);
            yield return RollTo(6);
            SweepThroughPlayer(15);
            Assert.Greater(p.CounterWindow,0);
            for(int i=0;i<90;i++) yield return null;
            Assert.AreEqual(0,p.CounterWindow);
        }

        [UnityTest]
        public IEnumerator AutonomousDuelUsesNormalPlayerInput()
        {
            yield return Open(2.2f);
            z.approachSpeed=2.2f;
            z.SetAutonomous(true);
            int attempts=0,frames=0;
            for(;frames<1800 && !p.IsDead && !z.IsDead;frames++)
            {
                var delta=z.transform.position-p.transform.position;
                delta.y=0;
                bool ready=p.State==CombatState.Free && p.Vitals.Stamina>=20;
                bool attack=ready && delta.magnitude<=1.14f;
                if (attack) attempts++;
                InputSystem.QueueStateEvent(keys,frames==0?new KeyboardState(Key.Q):
                    (z.Injury.Crawling ? new KeyboardState(Key.LeftAlt) : new KeyboardState()));
                InputSystem.QueueStateEvent(mouse,attack?new MouseState().WithButton(MouseButton.Right,true):new MouseState());
                yield return null;
            }
            Debug.Log($"Duel trial frames={frames} attempts={attempts} contacts={p.Impact.Contacts} playerHP={p.Vitals.Health} zombieHP={z.Vitals.Health} enemyAttacks={z.TriggeredAttacks}");
            Assert.Greater(attempts,0);
            Assert.Greater(p.Impact.Contacts,0);
            Assert.IsTrue(p.IsDead || z.IsDead,"The duel should resolve within 30 simulated seconds");
        }
    }
}
