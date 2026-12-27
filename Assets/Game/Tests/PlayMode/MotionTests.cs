using NUnit.Framework;
using UnityEngine;

namespace LastBlock.Tests
{
    public sealed class MotionTests
    {
        [Test]
        public void BackstepDeceleratesAndEndsExactly()
        {
            float previous = 1, total = 0;
            for (int i=0; i<MotionMath.StepTicks; i++)
            {
                float delta = MotionMath.StepFraction(i+1)-MotionMath.StepFraction(i);
                Assert.Greater(delta,0);
                Assert.Less(delta,previous);
                previous = delta;
                total += delta;
            }
            Assert.AreEqual(1,total,.00001f);
        }

        [Test]
        public void StanceAllowsReverseStride()
        {
            Assert.AreEqual(0,MotionMath.Stance(180));
            Assert.AreEqual(40,MotionMath.Stance(90));
            Assert.AreEqual(-40,MotionMath.Stance(-90));
            Assert.AreEqual(-40,MotionMath.Stance(135));
            Assert.AreEqual(40,MotionMath.Stance(-135));
        }

        [Test]
        public void SwitchChoosesOnlyRequestedSide()
        {
            Assert.True(float.IsPositiveInfinity(MotionMath.SwitchScore(-.2f,0,1)));
            Assert.Less(MotionMath.SwitchScore(.1f,0,1),MotionMath.SwitchScore(.3f,0,1));
            Assert.Less(MotionMath.SwitchScore(-.1f,.1f,-1),MotionMath.SwitchScore(-.1f,.5f,-1));
        }

        [Test]
        public void CameraDampingDoesNotDependOnFrameRate()
        {
            foreach (int fps in new[]{30,60,120,144})
            {
                float progress = 0;
                for (int i=0; i<fps; i++) progress += (1-progress)*MotionMath.Damp(7,1f/fps);
                Assert.AreEqual(MotionMath.Damp(7,1),progress,.00001f);
            }
        }

        [Test]
        public void CameraOffsetSmoothsConstantSpeedAcrossRenderRates()
        {
            foreach (int fps in new[]{30,60,120,144})
            {
                float accumulator = 0, position = 0;
                var step = new Vector3(3.4f/60,0,0);
                for (int i=1; i<=fps*2; i++)
                {
                    position += step.x*CombatMath.Advance(ref accumulator,1f/fps);
                    float displayed = position + MotionMath.CameraOffset(step,accumulator).x;
                    Assert.AreEqual(i*3.4f/fps,displayed,.0001f);
                }
            }
            Assert.Zero(MotionMath.CameraOffset(new Vector3(1,0,0),.008f).sqrMagnitude);
        }

        [Test]
        public void JumpHoldsApexWithFasterDescent()
        {
            float v = MotionMath.JumpVelocity(21,1.05f), y = 0, apex = 0;
            int ticks = 0;
            do
            {
                float g = v < 0 ? 21*1.32f : 21;
                y += v/60 - g/7200;
                v -= g/60;
                apex = System.Math.Max(y,apex);
                ticks++;
            } while (y > 0 && ticks < 60);
            Assert.AreEqual(1.05f,apex,.002f);
            Assert.Less(ticks,38);
        }
    }
}
