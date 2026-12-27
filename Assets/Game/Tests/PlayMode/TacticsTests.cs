using NUnit.Framework;
using static LastBlock.StrikeKind;

namespace LastBlock.Tests
{
    public sealed class TacticsTests
    {
        static ZombieTactics NewBrain(int seed = 413)
        {
            var tactics = new ZombieTactics();
            tactics.Reset(seed,12);
            return tactics;
        }

        static int Score(StrikeKind k, float d, float radial = 0, float lateral = 0, bool recovery = false)
            => ZombieTactics.Weight(k,new DuelObservation(d,radial,lateral,recovery));

        [Test]
        public void NoAttackOutsideReach()
        {
            Assert.AreEqual(None,NewBrain().Choose(120,new DuelObservation(4),ZombieMoves.Defaults(),1));
        }

        [Test]
        public void NoJumpAtPointBlank()
        {
            Assert.Zero(Score(JumpStrike,.8f));
            Assert.Greater(Score(Swipe,.8f),0);
        }

        [Test]
        public void CirclingFavorsSweepBothDirections()
        {
            Assert.Greater(Score(Sweep,1,0,3),Score(Swipe,1,0,3));
            Assert.AreEqual(Score(Sweep,1,0,3),Score(Sweep,1,0,-3));
        }

        [Test]
        public void StationaryTargetFavorsOverhead()
        {
            Assert.Greater(Score(Overhead,1),Score(Swipe,1));
            Assert.Greater(Score(Overhead,1),Score(Overhead,1,2));
        }

        [Test]
        public void VisibleRecoveryFavorsFastSwipe()
        {
            Assert.Greater(Score(Swipe,1,0,0,true),Score(Overhead,1));
        }

        [Test]
        public void RetreatIncreasesLeapWeight()
        {
            Assert.Greater(Score(JumpStrike,3,2),Score(JumpStrike,3,-2));
        }

        [Test]
        public void LowCeilingDisallowsLeap()
        {
            Assert.Zero(ZombieTactics.Weight(JumpStrike,new DuelObservation(2.6f,leapClear:false)));
        }

        [Test]
        public void ReactionGateAndPassiveSetting()
        {
            var ai = NewBrain();
            var moves = ZombieMoves.Defaults();
            var close = new DuelObservation(1);
            Assert.AreEqual(None,ai.Choose(11,close,moves,1));
            Assert.AreEqual(None,ai.Choose(12,close,moves,0));
            Assert.AreNotEqual(None,ai.Choose(12,close,moves,1));
        }

        [Test]
        public void IndividualCooldownSpansRecovery()
        {
            var ai = NewBrain();
            var swipe = new[]{ ZombieMoves.Defaults()[1] };
            ai.Commit(Swipe,12,64);
            Assert.AreEqual(None,ai.Choose(130,new DuelObservation(1),swipe,1));
            Assert.AreEqual(Swipe,ai.Choose(131,new DuelObservation(1),swipe,1));
        }

        [Test]
        public void MissAddsTimeToCounter()
        {
            var ai = NewBrain();
            ai.Recover(100,false,1,12);
            int normal = ai.ReadyAt;
            ai.Recover(100,true,1,12);
            Assert.AreEqual(16,ai.ReadyAt-normal);
            Assert.IsTrue(ai.Exposed);
            Assert.AreEqual(None,ai.Choose(normal,new DuelObservation(1),ZombieMoves.Defaults(),1));
        }

        [Test]
        public void AggressionShortensRegroupOnly()
        {
            var ai = NewBrain();
            ai.Recover(80,false,.3f,12);
            int cautious = ai.ReadyAt;
            ai.Recover(80,false,1,12);
            Assert.Less(ai.ReadyAt,cautious);
            Assert.GreaterOrEqual(ai.ReadyAt,92);
        }

        [Test]
        public void SeedResetReplaysHistory()
        {
            var ai = NewBrain(712);
            var moves = ZombieMoves.Defaults();
            var expected = new StrikeKind[32];
            for (int pass = 0; pass < 2; pass++)
            {
                ai.Reset(712,12);
                Assert.AreEqual(None,ai.Last);
                for (int n = 0; n < expected.Length; n++)
                {
                    int t = 100+n*200;
                    var k = ai.Choose(t,new DuelObservation(1),moves,1);
                    if (pass == 0) expected[n] = k;
                    else Assert.AreEqual(expected[n],k);
                    ai.Commit(k,t,80);
                    if (n > 0) Assert.AreEqual(expected[n-1],ai.Previous);
                }
            }
        }
    }
}
