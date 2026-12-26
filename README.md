# Zombie Soulslike · Combat Lab

Unity 6000.7.1f1, Apple Silicon. V0.1 and V0.2 await runtime acceptance. The source includes an experimental scripted zombie.

## Verify the project

Close the Unity editor, open Terminal and run

```zsh
cd "$HOME/Downloads/Zombie_Soulslike"
./Audit_Lab.command
```

This opens Unity in batch mode, migrates and saves CombatLab, checks wiring and geometry, runs the Play Mode assembly, and checks the XML pass count. Logs are in Logs/Audit.*. A failed setup stops before testing. For a custom editor path set UNITY_EDITOR to the Unity.app/Contents/MacOS/Unity executable.

For interactive testing run ./Launch_Lab.command. In an already open project use Tools → Zombie Soulslike → Setup Prototype before pressing Play. This step adds missing targets, player hurtboxes and reach markers to the older saved scene. Use Window → General → Test Runner → PlayMode to run the suite interactively.

## Test route

- Walk straight from spawn through the gap in the wall. Rotate the camera beside both jambs and against the perimeter. Look for clipping or snapping.
- Walk and sprint up and down the stairs on the right. Walk off the landing, land and turn. Push into the sedan on the left and check that it blocks travel.
- F jumps. Try the low rust block. Confirm F and Space cannot restart actions in midair. Space rolls in the movement direction or forward at rest. Test diagonals and rolls into walls.
- Hold left Shift while moving until tired. Check the sprint stops and energy recovers. Four consecutive rolls from full should leave 4 stamina on completion of the fourth spend plus any regeneration between actions. Try a jump while below 12.
- Press Escape during each action, resume and verify motion continues. Press R mid-roll, midair and while paused. Expect reset to the starting mark, full bars, initial camera and no residual movement.
- Run Tools → Zombie Soulslike → Verify Prototype outside Play Mode. Record Console output and actual observations in DEVELOPMENT_STATUS.md before signing off.

## V0.2 combat checks

Stand on the 1 m mark facing the dummy. Left click for Jab then Cross (8 and 10 stamina), right click for HeavyHook (20). Check for one health deduction per target and no self-damage. Repeat at 1.5 and 2 m, behind cover and at a corner. Verify a heavy cannot be canceled during startup. Buffer a follow-up within seven ticks of recovery ending. Restart with R and check the first light is Jab. Repeat at 30, 60 and 120 FPS and compare damage logs.

## Existing scripted zombie checks

- Move beyond the doorway to open ground near the zombie. Direct steering can get stuck behind walls. Press **Z** (ankle sweep), **X** (chest swipe), **C** (overhead) and **V** (jumping strike) — or the HUD buttons — and watch the phase/tick readouts and cyan sweep lines. A planted foot should take the sweep; jump or roll to clear it.
- Roll through a chest swipe (Space about eight ticks before the active window): no damage expected. Walk 2.5 m away and confirm attacks miss; stand behind the door wall and confirm cover blocks the swipe.
- Punch the zombie with LMB: it should stagger and knock back; kill it and confirm it falls and R revives it at spawn.
- Press **Q** to lock on: the camera follows the target and punches aim at it; use the mouse wheel to cycle. Kill the target and confirm the lock releases without changing your heading. Press **M** for slow motion and **Esc** + **N** to single-step a tick.

