using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastBlock.Tests
{
    public sealed class AutonomyPlayTests : LabInputFixture
    {
        Survivor player;
        Zombie zombie;

        IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Assets/Game/Scenes/CombatLab.unity");
            yield return null;
            player = Object.FindAnyObjectByType<Survivor>();
            zombie = player.zombie;
            Assert.True(zombie.Autonomous);
        }

        static void Place(Component actor, float x, float z, float yaw)
        {
            var cc = actor.GetComponent<CharacterController>();
            cc.enabled = false;
            actor.transform.SetPositionAndRotation(new Vector3(x,.04f,z),Quaternion.Euler(0,yaw,0));
            cc.enabled = true;
            cc.Move(Vector3.down*.08f);
        }

        void Duel(float distance = 1)
        {
            zombie.SetAutonomous(false);
            Place(player,0,-4,0);
            Place(zombie,0,-4+distance,180);
            zombie.SetAutonomous(true);
        }

        [UnityTest]
        public IEnumerator SpawnPursuitPassesDoorAndAttacks()
        {
            yield return Load();
            float end = Time.time + 12;
            while (zombie.TriggeredAttacks == 0 && Time.time < end) yield return null;
            Assert.Less(zombie.transform.position.z,2.5f);
            Assert.Greater(zombie.TriggeredAttacks,0,zombie.Brain.Intent);
        }

        [UnityTest]
        public IEnumerator RoutesAroundSedan()
        {
            yield return Load();
            Place(player,-7,-6,0);
            Place(zombie,-7,2,180);
            zombie.aggression = 0;
            float end = Time.time + 9;
            float deviation = 0;
            while (Time.time < end && Vector3.Distance(player.transform.position,zombie.transform.position)>1.15f)
            {
                deviation = Mathf.Max(deviation,Mathf.Abs(zombie.transform.position.x+7));
                yield return null;
            }
            Assert.Greater(deviation,1.2f);
            Assert.Less(Vector3.Distance(player.transform.position,zombie.transform.position),1.15f,zombie.Brain.Intent);
            Assert.Zero(zombie.TriggeredAttacks);
        }

        [UnityTest]
        public IEnumerator WallDeniesAttackEvenAtMeleeRange()
        {
            yield return Load();
            Place(player,2.3f,2.46f,0);
            Place(zombie,2.3f,3.54f,180);
            zombie.approachSpeed = 0;
            yield return new WaitForSeconds(1);
            Assert.Zero(zombie.TriggeredAttacks);
            Assert.AreEqual(100f,player.Vitals.Health);
        }

        [UnityTest]
        public IEnumerator ScriptedModeOnlyAttacksOnCommand()
        {
            yield return Load();
            Duel();
            zombie.SetAutonomous(false);
            yield return new WaitForSeconds(1);
            Assert.Zero(zombie.TriggeredAttacks);
            Assert.True(zombie.TriggerAttack(1));
            Assert.False(zombie.TriggerAttack(2));
            yield return new WaitForSeconds(1.3f);
            Assert.AreEqual(1,zombie.TriggeredAttacks);
            Assert.Less(player.Vitals.Health,100f);
        }

        [UnityTest]
        public IEnumerator AutonomousSwipeUsesRealDamageAndRecovery()
        {
            yield return Load();
            Duel();
            zombie.moves = new[]{ZombieMoves.Defaults()[1]};
            yield return new WaitForSeconds(.1f);
            Assert.Zero(zombie.TriggeredAttacks);
            yield return new WaitForSeconds(.8f);
            Assert.AreEqual(88f,player.Vitals.Health);
            Assert.AreEqual(MovePhase.Recovery,zombie.CurrentPhase);
            Assert.False(zombie.TriggerAttack(0));
            Assert.AreEqual(1,zombie.HitLog.Records.Count);
        }

        [UnityTest]
        public IEnumerator NoAttacksAfterPlayerDeath()
        {
            yield return Load();
            Duel();
            player.TakeHit(new HitInfo(BodyPart.Torso,200,false,Vector3.zero,Vector3.zero));
            yield return new WaitForSeconds(1);
            Assert.Zero(zombie.TriggeredAttacks);
        }

        [UnityTest]
        public IEnumerator CommittedSwipeCannotTurnAfterDodge()
        {
            yield return Load();
            Duel();
            zombie.moves = new[]{ZombieMoves.Defaults()[1]};
            float end = Time.time+2;
            while (zombie.ActionTick < 15 && Time.time < end) yield return null;
            Assert.AreEqual(MovePhase.Startup,zombie.CurrentPhase);
            var rotation = zombie.transform.rotation;
            Place(player,2,-3,0);
            yield return new WaitForSeconds(.35f);
            Assert.Less(Quaternion.Angle(rotation,zombie.transform.rotation),.1f);
            Assert.AreEqual(100f,player.Vitals.Health);
            yield return new WaitForSeconds(.53f);
            Assert.Greater(zombie.Brain.Cooldown,0);
        }

        [UnityTest]
        public IEnumerator ResetClearsAttackHistory()
        {
            yield return Load();
            Duel();
            yield return new WaitForSeconds(.4f);
            Assert.AreNotEqual(StrikeKind.None,zombie.Brain.Last);
            player.Restart();
            Assert.Zero(zombie.TriggeredAttacks);
            Assert.AreEqual(StrikeKind.None,zombie.Brain.Last);
            Assert.AreEqual(ZombieState.Free,zombie.State);
            Assert.True(zombie.Autonomous);
        }

        [UnityTest]
        public IEnumerator RouteCacheAndDoorClearance()
        {
            yield return Load();
            var nav = new LabNavigation();
            var from = new Vector3(0,.03f,4);
            var to = new Vector3(0,.03f,2);
            Assert.True(LabNavigation.Clear(from,to));
            Assert.False(LabNavigation.Clear(from,to,true));
            Assert.True(nav.Waypoint(from,to,out _));
            Assert.True(nav.Waypoint(from,to,out _));
            Assert.AreEqual(1,nav.Searches);
            Assert.True(nav.Waypoint(from,new Vector3(7,1.44f,5),out _));
            Assert.AreEqual(2,nav.Searches);
        }
    }
}
