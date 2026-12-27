# V0.8 · Advanced combat and V0.7 impact · 155/155 passed

The lab includes combat impact, poise and stance breaking, heavy critical hits, perfect evasion and counterattacks, body-part damage, impaired limbs, crawling and a bite fallback. See README.md for controls and the hands-on route. These tuning values are provisional.

- Unity 6000.7.1f1 completed setup and passed all 155 tests with zero failures and zero skipped in Logs/Audit.tbN1I8/results.xml. All 153 original cases passed. The two additions check torso-first and head-first contact with reversed hurtbox registration order.
- Logs/Audit.q5IwKu recorded 150/153. The resolver previously committed damage to the first intersecting region in registration order. It now compares first entry times across all visible regions and weapon samples per target. The three original stun and health assertions remain unchanged.
- The standalone harness passed all 56 code-only tests. A separate randomized check compared 100,000 segment and sphere cases against closest-point geometry. The rules replay reproduced the same stance break and critical timing at 30, 60 and 120 FPS assuming fixed torso contacts.
- The automated duel finished in 246 frames with five player attack attempts, five contacts, four enemy attack starts, player HP 100 and zombie HP 0. A single scripted win does not establish balance. Verify sound, vibration, readability and fairness in live play.

# Earlier weapon work · 104/104 passed

The weapon work remains in the lab. The survivor begins with fists. The 2×4, knife and spear are available at spawn. Tap E while stationary to pick up an item, 1 or 2 to select, 0 for fists and G to drop. See README.md for practice drills.

- Unity setup and all 104 tests passed with zero skipped in Logs/Audit.lOrZhy/results.xml. All 93 V0.6 names passed. The 11 additions cover weapon definitions, light sequences, window counts at three render rates, inventory, interruption, reach, bracing, multi-target contact and side cover.
- The standalone compiler checked runtime, editor and test assemblies. All 31 code-only tests passed.
- Manual checks remain for grip alignment, visible wall clipping, reach feel and balance in doorway and open-lot encounters. The three-rate tests count active ticks. They do not compare full physics damage logs at different frame rates.

# V0.6 · Animation · 93/93 passed

Both actors use generated skinned meshes on their existing 15-bone skeletons. F6 switches the debug geometry. MotionTree and PoseLayers sample directional locomotion, wind-up and recovery transitions, breathing, aim, foot IK and directional recoil. Controller movement includes attack root deltas before hand sweeps. DeathRig simulates the fallen body independently of the controller.

- Unity 6000.7.1f1 bundled Roslyn compiled the runtime, editor and test assemblies. The standalone runner passed all 28 code-only tests. The serialized survivor and zombie hierarchies each contain the expected 15 linked transforms.
- The suite contains all 82 names from Logs/Audit.sZY54c plus four math tests and seven Play Mode coroutines. Unity setup passed in Logs/Audit.g57RPR. All 82 previous tests passed. The first run scored 92/93 because the new reset test checked rest height after terrain IK had already lowered the pelvis by 0.032 m. The revised test checks rest height immediately, then compares the grounded height with the pre-death pose at the same tolerance. Gameplay code was unchanged by this correction.
- Unity passed all 93 tests with zero failures and zero skipped. Evidence is in Logs/Audit.iyB63G/results.xml.
- Follow the animation checks in README.md to inspect terrain, skin deformation, active frame alignment, recoil, death and reset. Motion is sampled by a custom tree. Imported Mecanim Humanoid clips and retargeting are outside this build.

# V0.5 · Movement and camera · 82/82 passed

## Verification

- Logs/Audit.3Lct2q recorded 65/66 before V0.5. WallDeniesAttackEvenAtMeleeRange failed because an attack began through cover. ZombieBrain now checks direct chest visibility independently of capsule clearance. The original test is unchanged.
- Unity 6000.7.1f1 completed scene setup and passed 82 of 82 tests, with zero failed and zero skipped. Evidence is in Logs/Audit.sZY54c/results.xml. All 66 earlier test names were present and passing, including the wall regression. The 16 additions comprise six math tests and ten movement and camera Play Mode tests.
- The first V0.5 run passed 74/82. The eight failures involved virtual input. Creating devices after the input fixture configured batch routing and loading the scene inside each test resolved all eight. No gameplay assertions were removed. The separate compiler harness also passed all 24 code-only tests.
- Playtest lock-on strafing, camera recovery, target switching, sprint momentum and backsteps using README.md. The original model remains available through F6 in V0.6.

## Input and camera timing

A 12-second synthetic run per refresh rate used the production combat accumulator and camera offset function. It assumed constant 3.4 m/s travel, an unobstructed camera and uniform frame intervals. Wait is from an input sample to a frame with a simulation tick. Speed error is the RMS deviation from constant camera speed, excluding the first second.

| Render FPS | Mean wait (ms) | Max wait (ms) | Raw speed error (m/s) | Corrected speed error (m/s) |
|---|---:|---:|---:|---:|
| 30 | 0 | 0 | 0 | <0.001 |
| 60 | 0 | 0 | 0 | <0.001 |
| 90 | 3.71 | 11.11 | 2.404 | <0.001 |
| 120 | 4.17 | 8.33 | 3.400 | <0.001 |
| 144 | 5.22 | 13.89 | 4.023 | <0.001 |
| 165 | 5.52 | 12.12 | 4.498 | <0.001 |

These measurements exclude device polling, work before input sampling, rendering, display latency, turns, collisions and animation. F3 exposes live movement and camera measurements. Verify visually on the target display.

## Previous V0.4 implementation notes

The V0.3 baseline passed 45/45 in Logs/Audit.tnonLa/results.xml, superseding the historical report below. All 45 tests remain in the suite.

- ZombieBrain, ZombieTactics and LabNavigation implement autonomous combat, deterministic weighted attack decisions and routing around CombatLab obstacles. Use T to return to scripted mode.
- Runtime and test assemblies compiled against Unity 6000.7.1f1 references. All 18 code-only test methods passed. A separate approximate collision harness using the 23 scene boxes found routes from spawn, around the car and to the landing.
- The expanded suite has 66 tests, including 48 Play Mode coroutines. The isolated Unity attempt stopped at Package Manager socket creation with EPERM. Run ./Audit_Lab.command with Unity closed, then playtest the duel before declaring runtime acceptance.

## Historical audit before the 45-test pass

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
