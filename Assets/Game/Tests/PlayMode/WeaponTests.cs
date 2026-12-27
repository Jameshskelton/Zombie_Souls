using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastBlock.Tests
{
    public sealed class WeaponDataTests
    {
        [Test]
        public void EachWeaponHasDistinctTimedMoves()
        {
            var seen=new System.Collections.Generic.HashSet<Swing>();
            foreach (var w in Melee.Set(FistMoves.Defaults()))
            {
                if (w.kind==WeaponKind.Fists) continue;
                Assert.Greater(w.length,w.start);
                Assert.GreaterOrEqual(w.moves.Length,2);
                foreach (var m in w.moves)
                {
                    Assert.IsTrue(seen.Add(m.swing));
                    Assert.Greater(m.staminaCost,0);
                    Assert.Greater(m.damage,0);
                    Assert.IsFalse(m.allowMultiHit);
                    Assert.AreEqual(MovePhase.Startup,m.PhaseAt(m.startupTicks-1));
                    Assert.AreEqual(MovePhase.Active,m.PhaseAt(m.startupTicks));
                    Assert.AreEqual(MovePhase.Recovery,m.PhaseAt(m.startupTicks+m.activeTicks));
                }
            }
            Assert.AreEqual(8,seen.Count);
        }

        [Test]
        public void LightsNeverSelectTheHeavy()
        {
            foreach (var w in Melee.Set(FistMoves.Defaults()))
            {
                int index=0;
                for (int i=0;i<12;i++)
                {
                    Assert.Less(index,w.moves.Length-1);
                    index=Melee.Next(index,w.moves.Length);
                }
                Assert.AreEqual(0,index);
            }
        }

        [Test]
        public void ArmedWindowsMatchAcrossRenderRates()
        {
            foreach (var w in Melee.Set(FistMoves.Defaults()))
                foreach (var m in w.moves)
                    foreach (int fps in new[]{30,60,120})
                    {
                        float acc=0;
                        int tick=0,active=0;
                        for (int frame=0;frame<fps*2;frame++)
                        {
                            int ticks=CombatMath.Advance(ref acc,1f/fps);
                            while (ticks-->0) if (m.PhaseAt(++tick)==MovePhase.Active) active++;
                        }
                        Assert.AreEqual(m.activeTicks,active);
                    }
        }
    }

    public sealed class WeaponPlayTests : LabInputFixture
    {
        Keyboard keyboard;
        Mouse mouse;
        Survivor player;
        TrainingDummy dummy;
        LabWeapons gear=>player.Weapons;
        [SetUp]
        public void Devices()
        {
            Time.timeScale=1;
            keyboard=InputSystem.AddDevice<Keyboard>();
            mouse=InputSystem.AddDevice<Mouse>();
        }

        [TearDown]
        public void Cleanup()
        {
            if (keyboard!=null) InputSystem.RemoveDevice(keyboard);
            if (mouse!=null) InputSystem.RemoveDevice(mouse);
            Time.timeScale=1;
        }

        IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync("Assets/Game/Scenes/CombatLab.unity");
            yield return null;
            player=Object.FindAnyObjectByType<Survivor>();
            player.zombie.gameObject.SetActive(false);
            dummy=player.dummy;
            yield return null;
        }

        IEnumerator Place(float x,float z)
        {
            var cc=player.GetComponent<CharacterController>();
            cc.enabled=false;
            player.transform.SetPositionAndRotation(new Vector3(x,.04f,z),Quaternion.identity);
            cc.enabled=true;
            cc.Move(Vector3.down*.08f);
            yield return null;
        }

        IEnumerator KeyTap(Key key)
        {
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return null;
        }

        IEnumerator Equip(WeaponKind kind)
        {
            yield return Place(((int)kind-2)*1.55f,-8);
            yield return KeyTap(Key.E);
            for (int i=0;i<45 && gear.Current.kind!=kind;i++) yield return null;
            Assert.AreEqual(kind,gear.Current.kind);
            Assert.AreSame(player.pose.hands[1],gear.Held.parent);
        }

        IEnumerator Click(bool heavy=false)
        {
            InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(heavy?MouseButton.Right:MouseButton.Left,true));
            yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState());
            yield return null;
            Assert.AreEqual(CombatState.Attacking,player.State);
        }

        IEnumerator Finish()
        {
            for (int i=0;i<180 && player.State==CombatState.Attacking;i++) yield return null;
            Assert.AreEqual(CombatState.Free,player.State);
        }

        [UnityTest]
        public IEnumerator SlotsDropReclaimAndReset()
        {
            yield return Open();
            Assert.AreEqual(WeaponKind.Fists,gear.Current.kind);
            yield return Equip(WeaponKind.Knife);
            yield return Equip(WeaponKind.Plank);
            Assert.IsTrue(gear.Full);
            yield return Place(1.55f,-8);
            yield return KeyTap(Key.E);
            Assert.AreEqual(0,gear.Progress);
            yield return KeyTap(Key.Digit1);
            Assert.AreEqual(WeaponKind.Knife,gear.Current.kind);
            yield return KeyTap(Key.Digit0);
            Assert.AreEqual(WeaponKind.Fists,gear.Current.kind);
            yield return KeyTap(Key.Digit2);
            var model=gear.Held;
            yield return Place(0,-4);
            yield return KeyTap(Key.G);
            Assert.IsFalse(gear.Full);
            Assert.IsTrue(model.gameObject.activeSelf);
            Assert.IsNull(model.parent);
            yield return KeyTap(Key.E);
            for (int i=0;i<45 && !gear.Full;i++) yield return null;
            Assert.AreSame(model,gear.Held);
            player.Restart();
            Assert.AreEqual(WeaponKind.Fists,gear.Current.kind);
            Assert.IsNull(model.parent);
            Assert.AreEqual(-7.1f,model.position.z,.05f);
        }

        [UnityTest]
        public IEnumerator DamageInterruptsPickup()
        {
            yield return Open();
            yield return KeyTap(Key.E);
            Assert.Greater(gear.Progress,0);
            player.TakeHit(new HitInfo(BodyPart.Torso,1,false,Vector3.zero,Vector3.zero));
            for (int i=0;i<24;i++) yield return null;
            Assert.AreEqual(0,gear.Progress);
            Assert.AreEqual(WeaponKind.Fists,gear.Current.kind);
        }

        [UnityTest]
        public IEnumerator KnifeHitsOnceAndCannotSwapMidStrike()
        {
            yield return Open();
            yield return Equip(WeaponKind.Knife);
            yield return Place(0,4.65f);
            yield return Click();
            yield return KeyTap(Key.Digit0);
            Assert.AreEqual(WeaponKind.Knife,gear.Current.kind);
            yield return Finish();
            Assert.AreEqual(1,dummy.HitCount);
            Assert.AreEqual(90,dummy.Vitals.Health,.01f);
            yield return Click();
            Assert.AreEqual("Reverse stab",player.Action);
            yield return Finish();
            Assert.AreEqual(2,dummy.HitCount);
        }

        [UnityTest]
        public IEnumerator KnifeMissesAtSpearDistance()
        {
            yield return Open();
            yield return Equip(WeaponKind.Knife);
            yield return Place(0,3.65f);
            yield return Click();
            yield return Finish();
            Assert.AreEqual(0,dummy.HitCount);
            yield return Equip(WeaponKind.Spear);
            yield return Place(0,3.65f);
            yield return Click();
            yield return Finish();
            Assert.AreEqual(1,dummy.HitCount);
            Assert.AreEqual(22,dummy.LastHit.Damage);
        }

        [UnityTest]
        public IEnumerator BraceStaggersWithoutAdvancing()
        {
            yield return Open();
            yield return Equip(WeaponKind.Spear);
            yield return Place(0,3.65f);
            float z=player.transform.position.z;
            yield return Click(true);
            yield return Finish();
            Assert.AreEqual(z,player.transform.position.z,.01f);
            Assert.AreEqual(1,dummy.HitCount);
            Assert.IsTrue(dummy.LastHit.Stagger);
        }

        [UnityTest]
        public IEnumerator PlankSweepsTwoTargetsOnceEach()
        {
            yield return Open();
            yield return Equip(WeaponKind.Plank);
            yield return Place(0,4.2f);
            var second=Object.Instantiate(dummy,new Vector3(.96f,.04f,5.05f),Quaternion.identity);
            yield return null;
            yield return Click();
            yield return Finish();
            Assert.AreEqual(1,dummy.HitCount);
            Assert.AreEqual(1,second.HitCount);
            Assert.AreEqual(2,player.HitLog.Records.Count);
        }

        [UnityTest]
        public IEnumerator SideWallStopsPlankBeforeForwardContact()
        {
            yield return Open();
            yield return Equip(WeaponKind.Plank);
            yield return Place(0,4.2f);
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position=new Vector3(.82f,1.3f,4.45f);
            wall.transform.localScale=new Vector3(.12f,2.6f,.95f);
            Physics.SyncTransforms();
            yield return Click();
            yield return Finish();
            Assert.AreEqual(0,dummy.HitCount);
            Assert.AreEqual("Weapon stopped by cover",player.LastRejection);
        }

        [UnityTest]
        public IEnumerator InterruptedSlamCannotDamage()
        {
            yield return Open();
            yield return Equip(WeaponKind.Plank);
            yield return Place(0,4.2f);
            yield return Click(true);
            player.TakeHit(new HitInfo(BodyPart.Torso,1,false,Vector3.zero,Vector3.zero));
            for (int i=0;i<85;i++) yield return null;
            Assert.AreEqual(0,dummy.HitCount);
            yield return Click(true);
            yield return Finish();
            Assert.AreEqual(1,dummy.HitCount);
            Assert.AreEqual(42,dummy.LastHit.Damage);
        }
    }
}
