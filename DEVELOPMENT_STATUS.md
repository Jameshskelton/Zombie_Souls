# Combat Lab engineering audit · 2026-12-26

**Release decision — keep V0.1 and V0.2 open.** Their source is present and independently compiled. Neither meets the runtime acceptance gate yet. The working tree also included partial V0.3 scripted attacks. Those were reviewed for regressions only. No roadmap advancement.

## Evidence

- Read the roadmap and project status, architecture and issue notes. No AGENTS.md file existed on disk. Inspected C# sources, test definitions, scene, prefab, generated assets, project and package settings. Prior logs and generated binaries covered an older project.
- Unity 6000.7.1f1 on Apple Silicon. All direct manifest versions match packages-lock.json. Input backend 1. CombatLab is enabled in build settings. Local object IDs and component script GUIDs resolve in the saved scene (499 serialized records) and prefab (132). The saved lab still lacks the new targets and hurtboxes. Setup Prototype must migrate it before testing.
- Unity's bundled Roslyn compiled the runtime, editor and tests separately against cached Unity references. No C# errors. CS1701 warned about netstandard 2.0 vs 2.1 for System.Collections.Immutable. This separate compile cannot certify Unity import, serialization or discovery.
- Six NUnit method bodies passed via a standalone .NET harness, without engine fixtures. Covered roll boundaries, fist defaults, scripted timings, all phase boundaries, 30/60/120 Hz accumulator and roll displacement, and fast/degenerate segment geometry. These did not simulate Unity physics.
- Two isolated editor launches failed before setup. Unity Package Manager could not bind /tmp/Unity-Upm-*.sock (listen EPERM), then exited 1. No Play Mode result or profiler capture. There are 45 test methods, of which 39 are engine coroutines. Eight tests were added during review.

## Acceptance matrix

| Milestone and requirement | Status | Remaining evidence |
|---|---|---|
| 0.1 movement and acceleration | Source reviewed | Walk, turn, stop and sprint in Play Mode |
| Camera near walls and door | Sphere cast present | Check corner retraction, player clipping and recovery |
| Sprint, roll and jump | Clock and unblocked roll math passed | Actual displacement, apex and diagonal inputs |
| Stamina drain, regen and refusal | Accounting reviewed | Verify costs, exhaustion and delay in engine |
| Obstacles, stairs and grounding | Scene geometry present | Climb and descend, land, push into car and walls |
| Pause, reset, no recurring exceptions | Reset fixes compiled | Interrupt every action, inspect Console during repeated resets |
| 0.2 contact, misses, single damage | Segment math passed | Check jab/cross/heavy in front of dummy, cover and self-hit tests |
| Stamina, recovery, input buffer | Phase boundaries and defaults passed | Verify failed spends, late buffer, hit interruption and cancel windows |
| Roll protection and vulnerable jump | 4/5/18/19 rule passed | Force actual damage on those ticks, test sweep clearance and midair torso contact |
| HUD, reaction, death, reset | Source reviewed | Check visible tick, phase, rejection, hit count, HP, reset and death |
| Existing 0.3 experiment | Partial | Scripted only. Test commands, obstacle trapping, lock release and leap contact. No autonomous acceptance claimed |

## Findings and fixes

| Severity | Defect | Disposition |
|---|---|---|
| Critical | Resolver used the first MonoBehaviour on a limb as the target identity. This permitted self-damage, duplicate hits and interruption of the attack currently resolving. | Key on IDamageable component and mark only after contact. Added self and repeated-hit checks. |
| High | Test asmdef could not reference Assembly-CSharp and omitted Input System and NUnit dependencies. | Named runtime assembly and explicit test references. Updated serialized class names, preserving script GUIDs. Discovery pending. |
| High | Saved scene predates combat. Migration missed reach markers and prefab overrides. Builder added redundant Vitals. | Corrected migration, generation and verification. Run setup to persist changes. |
| High | Separate frame loops skipped intermediate immunity/pose states. End-of-roll travel was discarded. Paused steps omitted motion. | Shared 60 Hz loop including movement and scripted attacker. Compare damage logs in engine at all three rates. |
| High | First light used Cross, failed spends advanced combo, reset retained stale data, and buffered moves could start airborne. | Commit combo after spending, restore Jab on reset, require ground, clear stale state. |
| High | Punch twisted away from center. Limbs had gaps and false extensions. Cover could lie between fist and target center. | Reoriented strike, aligned separate limb shapes, checked both rays. One-meter jab fixture replaces unsupported 1.3 m guarantee. Verify actual max reach. |
| High | Zombie spawned inside Cargo. Jump required being airborne before takeoff. Swipe held the same pose during active ticks. | Moved spawn outside volume, launched during startup, synchronized sweep poses and restricted facing. Physical outcomes pending. |
| Medium | Lock release checked the wrong component. Locked rolls ignored movement. Gamepad sprint toggled slow motion. | Corrected target lookup, directional roll and bindings. |
| Medium | Each active tick searched the whole scene and allocated result collections. | Enabled hurtbox registry and reusable hit storage. Profile before claiming speed gains. |
| Low | Stale editor instructions, HUD width and reset readouts. | Updated docs, controls strip and state labels. |

Next action is to close Unity and run ./Audit_Lab.command from the project directory. Inspect Logs/Audit.*/setup.log, play.log and results.xml. Then complete the README route before signing off.
