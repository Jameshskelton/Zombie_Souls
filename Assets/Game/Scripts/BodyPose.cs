using UnityEngine;

namespace LastBlock
{
    public sealed partial class BodyPose : MonoBehaviour
    {
        public Transform hips, spine, head;
        public Transform[] thighs, shins, feet, arms, elbows, hands;
        float cycle, stride, stance;

        public void Locomotion(Vector3 localVelocity, bool airborne, bool locked, bool stepping, float dt, Transform target=null)
            => Gait(localVelocity,airborne,locked,stepping,dt,target);

        public void Rest()
        {
            ClearLayers();
            cycle = stride = stance = 0;
            RestPose();
        }

        void RestPose()
        {
            if (hips == null || spine == null || head == null) return;
            hips.localPosition = Vector3.up * .95f;
            hips.localRotation = Quaternion.identity;
            spine.localRotation = Quaternion.identity;
            head.localRotation = Quaternion.identity;
            if (thighs == null || shins == null || feet == null || arms == null || elbows == null || hands == null
                || thighs.Length < 2 || shins.Length < 2 || feet.Length < 2 || arms.Length < 2 || elbows.Length < 2 || hands.Length < 2) return;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                thighs[i].localRotation = Quaternion.identity;
                shins[i].localRotation = Quaternion.identity;
                feet[i].localRotation = Quaternion.identity;
                arms[i].localRotation = Quaternion.Euler(0, 0, side * 6);
                elbows[i].localRotation = Quaternion.Euler(-12, 0, 0);
                hands[i].localRotation = Quaternion.identity;
            }
        }

        /// <summary>Procedural punch pose sampled once per combat tick. Extension goes
        /// 0 (chambered) to 1 (fully extended) across startup, active and recovery.</summary>
        public void AnimateAttack(MoveData move, int tick)
        {
            if (move != null && move.swing != Swing.Punch) { ArmedPose(move,tick); return; }
            if (move == null || hips == null || spine == null || head == null) return;
            if (thighs == null || shins == null || feet == null || arms == null || elbows == null || hands == null
                || thighs.Length < 2 || shins.Length < 2 || feet.Length < 2 || arms.Length < 2 || elbows.Length < 2 || hands.Length < 2) return;
            EnterAttack(move,tick);
            int index = move.hand == StrikeHand.Right ? 1 : 0;
            float side = index == 1 ? 1 : -1;
            var phase = move.PhaseAt(tick);
            float progress = phase switch
            {
                MovePhase.Startup => (float)tick / move.startupTicks,
                MovePhase.Active => (float)(tick - move.startupTicks) / move.activeTicks,
                MovePhase.Recovery => (float)(tick - move.startupTicks - move.activeTicks) / move.recoveryTicks,
                _ => 1
            };
            float ext = phase switch
            {
                MovePhase.Startup => .15f * progress,
                MovePhase.Active => 1f,
                MovePhase.Recovery => 1f - progress,
                _ => 0f
            };
            float step = phase == MovePhase.Active ? 1f
                : phase == MovePhase.Startup ? .3f * progress
                : 1f - progress;
            hips.localPosition = Vector3.up * .95f + Vector3.forward * MotionTree.LocalReach(move,tick,step);
            hips.localRotation = Quaternion.identity;
            spine.localRotation = Quaternion.Euler(12 * ext, side * (18 - 48 * ext), 0);
            head.localRotation = Quaternion.Euler(0, side * 10 * ext, 0);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1 : 1;
                thighs[i].localRotation = Quaternion.Euler(-8 * step * (i == index ? 1 : -1), 0, 0);
                shins[i].localRotation = Quaternion.Euler(12 * step * (i == index ? 1 : -1), 0, 0);
                feet[i].localRotation = Quaternion.identity;
                if (i == index)
                {
                    arms[i].localRotation = Quaternion.Euler(-95 * ext - 25 * (1 - ext), 0, s * (10 + 18 * (1 - ext)));
                    elbows[i].localRotation = Quaternion.Euler(-8 * ext - 70 * (1 - ext), 0, 0);
                }
                else
                {
                    arms[i].localRotation = Quaternion.Euler(-30, 0, -s * 10);
                    elbows[i].localRotation = Quaternion.Euler(-60, 0, 0);
                }
                hands[i].localRotation = Quaternion.identity;
            }
            BlendAttack(move,tick);
        }

        /// <summary>Procedural zombie attack pose sampled once per combat tick.
        /// The striking hand pose is what the contact resolver sweeps.</summary>
        public void AnimateZombieAttack(MoveData move, int tick)
        {
            if (move == null || hips == null || spine == null || head == null) return;
            if (thighs == null || shins == null || feet == null || arms == null || elbows == null || hands == null
                || thighs.Length < 2 || shins.Length < 2 || feet.Length < 2 || arms.Length < 2 || elbows.Length < 2 || hands.Length < 2) return;
            EnterAttack(move,tick);
            int index = move.hand == StrikeHand.Right ? 1 : 0;
            var phase = move.PhaseAt(tick);
            float progress = phase switch
            {
                MovePhase.Startup => (float)tick / move.startupTicks,
                MovePhase.Active => (float)(tick - move.startupTicks) / move.activeTicks,
                MovePhase.Recovery => (float)(tick - move.startupTicks - move.activeTicks) / move.recoveryTicks,
                _ => 1
            };
            // ext: 0 at rest, 1 at full strike extension across the move.
            float ext = phase switch
            {
                MovePhase.Startup => progress,
                MovePhase.Active => 1f,
                MovePhase.Recovery => 1f - progress,
                _ => 0f
            };
            float swing = phase == MovePhase.Active ? (tick - move.startupTicks + 1f) / move.activeTicks
                : phase == MovePhase.Recovery ? 1 - progress : 0;
            hips.localRotation=Quaternion.identity;
            switch (move.strikeKind)
            {
                case StrikeKind.Sweep:
                    // Shoulder drops, hand scrapes the ground in front of the feet.
                    hips.localPosition = Vector3.up * (.95f - .51f * ext) + Vector3.forward * MotionTree.LocalReach(move,tick,ext);
                    spine.localRotation = Quaternion.Euler(50 * ext, (15 - 45 * swing) * ext, 0);
                    head.localRotation = Quaternion.Euler(20 * ext, 0, 0);
                    for (int i = 0; i < 2; i++)
                    {
                        float s = i == 0 ? -1 : 1;
                        if (i == index)
                        {
                            arms[i].localRotation = Quaternion.Euler(-8 - 55 * ext, 0, s * 6);
                            elbows[i].localRotation = Quaternion.Euler(-18 + 8 * ext, 0, 0);
                        }
                        else
                        {
                            arms[i].localRotation = Quaternion.Euler(-80 * (1 - ext), 0, -s * 10);
                            elbows[i].localRotation = Quaternion.Euler(-20, 0, 0);
                        }
                        thighs[i].localRotation = Quaternion.Euler(-10 * ext * (i == index ? 1 : -1), 0, 0);
                        shins[i].localRotation = Quaternion.Euler(14 * ext * (i == index ? 1 : -1), 0, 0);
                        feet[i].localRotation = Quaternion.identity;
                        hands[i].localRotation = Quaternion.identity;
                    }
                    break;
                case StrikeKind.Swipe:
                    // Elbow flares during startup, then the arm sweeps across the chest.
                    hips.localPosition = Vector3.up * .95f + Vector3.forward * MotionTree.LocalReach(move,tick,ext);
                    spine.localRotation = Quaternion.Euler(6, (18 - 65 * swing) * (index == 1 ? 1 : -1), 0);
                    head.localRotation = Quaternion.Euler(0, (ext - .5f) * 20 * (index == 1 ? 1 : -1), 0);
                    for (int i = 0; i < 2; i++)
                    {
                        float s = i == 0 ? -1 : 1;
                        if (i == index)
                        {
                            arms[i].localRotation = Quaternion.Euler(-92, (22 - 57 * swing) * (index == 1 ? 1 : -1), s * (8 + 62 * (1 - ext)));
                            elbows[i].localRotation = Quaternion.Euler(-12 - 30 * (1 - ext), 0, 0);
                        }
                        else
                        {
                            arms[i].localRotation = Quaternion.Euler(-85, 0, -s * 12);
                            elbows[i].localRotation = Quaternion.Euler(-18, 0, 0);
                        }
                        thighs[i].localRotation = Quaternion.Euler(-8 * ext * (i == index ? 1 : -1), 0, 0);
                        shins[i].localRotation = Quaternion.Euler(12 * ext * (i == index ? 1 : -1), 0, 0);
                        feet[i].localRotation = Quaternion.identity;
                        hands[i].localRotation = Quaternion.identity;
                    }
                    break;
                case StrikeKind.Overhead:
                    // Both hands rise, pause, then descend on the active window.
                    float raise = phase == MovePhase.Startup ? Mathf.Min(1, 1.5f * progress)
                        : phase == MovePhase.Active ? 1f - swing : 0f;
                    hips.localPosition = Vector3.up * (.95f - .06f * raise) + Vector3.forward * MotionTree.LocalReach(move,tick,ext);
                    spine.localRotation = Quaternion.Euler(-12 * raise + 14 * ext, 0, 0);
                    head.localRotation = Quaternion.Euler(10 * raise, 0, 0);
                    for (int i = 0; i < 2; i++)
                    {
                        float s = i == 0 ? -1 : 1;
                        arms[i].localRotation = Quaternion.Euler(-100 * raise - 75 * ext, 0, s * 10);
                        elbows[i].localRotation = Quaternion.Euler(-8 - 18 * ext, 0, 0);
                        thighs[i].localRotation = Quaternion.Euler(-6 * ext * (i == 0 ? 1 : -1), 0, 0);
                        shins[i].localRotation = Quaternion.Euler(10 * ext * (i == 0 ? 1 : -1), 0, 0);
                        feet[i].localRotation = Quaternion.identity;
                        hands[i].localRotation = Quaternion.identity;
                    }
                    break;
                case StrikeKind.JumpStrike:
                    // Crouch to launch, then strike down-forward while airborne.
                    float crouch = phase == MovePhase.Startup ? progress : 0f;
                    hips.localPosition = Vector3.up * (.95f - .22f * crouch) + Vector3.forward * .1f * ext;
                    spine.localRotation = Quaternion.Euler(28 * crouch - 8 * ext, 0, 0);
                    head.localRotation = Quaternion.Euler(14 * crouch, 0, 0);
                    for (int i = 0; i < 2; i++)
                    {
                        float s = i == 0 ? -1 : 1;
                        arms[i].localRotation = Quaternion.Euler(-30 * crouch - 58 * ext, 0, s * 8);
                        elbows[i].localRotation = Quaternion.Euler(-38 * crouch - 12 * ext, 0, 0);
                        thighs[i].localRotation = Quaternion.Euler(-52 * crouch + 10 * ext, 0, 0);
                        shins[i].localRotation = Quaternion.Euler(58 * crouch - 8 * ext, 0, 0);
                        feet[i].localRotation = Quaternion.identity;
                        hands[i].localRotation = Quaternion.identity;
                    }
                    break;
                default:
                    RestPose();
                    break;
            }
            BlendAttack(move,tick);
        }

        public void DeadPose()
        {
            if (hips == null || spine == null || head == null) return;
            hips.localPosition = Vector3.up * .45f;
            hips.localRotation = Quaternion.identity;
            spine.localRotation = Quaternion.Euler(55, 0, 0);
            head.localRotation = Quaternion.Euler(20, 0, 0);
            if (arms == null || elbows == null || thighs == null || shins == null || arms.Length < 2) return;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1 : 1;
                arms[i].localRotation = Quaternion.Euler(-20, 0, s * 30);
                elbows[i].localRotation = Quaternion.Euler(-25, 0, 0);
                thighs[i].localRotation = Quaternion.Euler(-18, 0, 0);
                shins[i].localRotation = Quaternion.Euler(28, 0, 0);
            }
        }
        public void Animate(float speed, bool airborne, float roll, float dt)
        {
            if (hips == null || spine == null || head == null) return;
            outsideGait=true;
            cycle += speed * dt * 3.1f;
            stride = Mathf.MoveTowards(stride, Mathf.Clamp01(speed / 5), dt * 8);
            float tuck = Mathf.SmoothStep(0, 1, Mathf.Min(roll, 1 - roll) * 5);
            float step = Mathf.Sin(cycle) * stride;
            float lift = airborne ? 1 : 0;
            hips.localPosition = Vector3.up * (.95f + .045f * Mathf.Abs(step) - .28f * tuck);
            hips.localRotation = Quaternion.Euler(360 * Mathf.SmoothStep(0, 1, roll), 0, 0);
            spine.localRotation = Quaternion.Euler(7 * stride + 48 * tuck, 12 * step, 0);
            head.localRotation = Quaternion.Euler(-6 * stride + 34 * tuck, 0, 0);
            if (thighs == null || shins == null || feet == null || arms == null || elbows == null || hands == null
                || thighs.Length < 2 || shins.Length < 2 || feet.Length < 2 || arms.Length < 2 || elbows.Length < 2 || hands.Length < 2) return;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                float swing = step * side;
                float bend = Mathf.Max(0, -Mathf.Cos(cycle) * side) * stride;
                float hip = Mathf.Lerp(-40 * swing - 22 * bend, -54 + side * 19, lift);
                float knee = Mathf.Lerp(48 * bend, 72, lift);
                thighs[i].localRotation = Quaternion.Euler(Mathf.Lerp(hip, -120, tuck), 0, 0);
                shins[i].localRotation = Quaternion.Euler(Mathf.Lerp(knee, 132, tuck), 0, 0);
                feet[i].localRotation = Quaternion.Euler(-14 * bend, 0, 0);
                arms[i].localRotation = Quaternion.Euler(Mathf.Lerp(36 * swing - 20 * lift, -86, tuck),
                    0, side * (6 + 24 * lift));
                elbows[i].localRotation = Quaternion.Euler(-12 - 44 * stride - 42 * tuck, 0, 0);
            }
        }
    }
}
