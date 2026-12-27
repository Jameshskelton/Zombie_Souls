# Zombie Soulslike · Combat Lab V0.8

Unity 6000.7.1f1, Apple Silicon. The combined audit passed 155/155 in Logs/Audit.tbN1I8. Run ./Audit_Lab.command to test V0.7 and V0.8 together.

## V0.8 duel controls

- Watch for **STANCE BROKEN**. Heavy hits and repeated lights deplete hidden poise. Connect a right-click heavy during the 1.8-second opening for a critical. A miss still costs stamina.
- Roll just before contact. A visible strike intersecting an invulnerable hurtbox on roll ticks 5–8 opens **PERFECT EVADE**. Start a left-click light within 1.3 seconds of that contact and hit the same opponent for the counter bonus. Rolling clear of a swing earns no bonus.
- Hold **Left Option (Alt)** while starting a strike to aim low. Keep the target in reach. The pose changes where the weapon travels. The actual body part struck determines damage.
- Head contact increases damage and stun. Damaging the support arm disables two-handed moves. Disabling the striking arm forces bites. Injuring one leg slows the zombie and prevents leaping. Injuring both lowers the body and movement capsule into a crawl. Use low attacks to finish it.
- In scripted mode (T), Z triggers a bite when the zombie can only bite. R resets injuries, openings and all gear.

For a hands-on check, fight once with fists and once with the plank. Compare a blocked swing with a hit, try an early roll and a late roll, then try to interrupt an overhead and land a critical. Check that the hit appears on the limb you aimed at. The automated duel in DuelTests.cs logs attack attempts, contacts, health and enemy attacks in play.log. It cannot evaluate feel or hardware feedback.

## V0.7 combat impact

Compare a missed jab, a jab against the zombie and a heavy hook. Confirm attacks land once, follow-up inputs register during contact pauses and the camera settles promptly. Test a plank against a wall. Listen for wood, metal and fist impacts. Sprint below 20% stamina to check breathing. Escape opens camera impact and vibration controls. Reset with R to clear wound marks.

## Weapon lab

Start with fists. At spawn the 2×4 is to the left, the knife is straight ahead and the spear is to the right. Stand still near a grip and tap **E**. Pickup takes 12 combat ticks (0.2 s). Moving, taking a hit or starting an attack interrupts pickup. Press **T** to turn off autonomous attacks while practicing.

| Key | Action |
|---|---|
| 1 / 2 | Equip a carried weapon |
| 0 | Switch to permanent fists |
| G | Drop the equipped weapon in front of you |
| Left / right mouse | Light sequence / heavy attack |
| R | Return all weapons to spawn and restart unarmed |

You can carry two weapons. Drop one to make space for a third. Switch and drop while grounded and free. The HUD shows nearby gear and pickup progress. Weapon controls currently use keyboard and mouse.

| Weapon | Light attacks | Heavy | Practice |
|---|---|---|---|
| 2×4 | Swat, backhand | Overhead slam | Catch two targets in one swing. A wall beside you can stop the swing. |
| Knife | Cut, reverse stab | Lunging stab | Step inside one metre and compare the stamina cost with the plank. |
| Spear | Poke | Braced thrust | Aim at the 2 m mark. Only the last 40 cm deal damage. The heavy holds its point out longer and staggers. |

Check the same targets with F6 on and off. Repeat in the doorway and open lot. Record misses, damage received, stamina spent and time to defeat a target before tuning weapon balance. Try the knife lunge from just outside light range. Watch for hand alignment, especially on the spear, and inspect wall contact in slow motion.

## Animation checks

Press **F6** to switch both actors between skinned characters and the original block models. The switch only changes rendering. It works during pause, attacks and death.

1. Lock on with Q. Walk in a circle, reverse, sprint and jump. Watch the torso follow the target while the legs follow travel. Stand across two stairs to inspect the knees and soles.
2. Use T for scripted mode. At melee range, trigger X and test both punches. Use M for slow motion or Escape then N to advance one combat tick. Compare hand position, health and attack phase before and after pressing F6.
3. Take a hit from the side near a wall. Check the direction of the recoil and that the controller stops at the wall. Repeat until death. The body should fall while the camera stays with the controller. R should remove the fallen body and restore both actors.

The lab generates its meshes from existing costume parts on entering Play Mode. The editor scene still displays the original block characters. Animation uses a custom 60 Hz blend tree on the lab skeleton. There are no external animation packs or Humanoid Avatar imports.

## Movement and camera

| Control | Behavior |
|---|---|
| Q, then WASD | Lock onto a visible opponent. Strafe or retreat while keeping the chest oriented toward the target. |
| Mouse wheel up / down | Select the next visible target to the right / left on screen. No switch if that side is empty. |
| Left Ctrl | Step back without moving the stick. Add a direction to step that way. Costs 14 stamina, lasts 18 ticks and grants no immunity. |
| Left Shift + move, then either punch | Carry forward momentum into startup. The punch uses its existing damage and timing. |
| F | Jump with limited air steering and a faster descent. Space still rolls. |
| Middle click | Recenter behind the player in free camera. |
| Escape | Adjust mouse sensitivity or enable automatic recentering for the session. |
| F3 | Toggle movement and camera diagnostics. On a Mac keyboard try Fn + F3. |

Lock releases after 0.65 seconds of continuous cover or immediately on death or excessive range. Test by locking on in the parking lot and moving behind a wall. For a camera check, walk backward toward the perimeter and then sprint away. The camera should retract promptly and ease back out. Test the same route in free camera and lock-on.

F3 measures elapsed real time from reading movement at rest to the first horizontal movement in simulation. The speed change readout is the difference between consecutive camera speeds. Check it during steady straight travel with a stationary mouse. Turning, impacts and zoom naturally change it. The readout does not measure device or monitor latency.

## Fight the autonomous zombie

Run `./Launch_Lab.command`, press Play and click the Game view. The zombie pursues you from beyond the doorway. Try drawing it around the car, circling at close range and retreating into the parking lot. Watch the HUD for its decision, previous move and wait time. Dodge late and counter during recovery.

- **T** or gamepad right shoulder toggles autonomous and scripted modes. A committed attack finishes normally.
- **R** resets the encounter and decision seed, retaining the selected mode.
- **Q** locks on. **Space** rolls. **F** jumps. Mouse buttons throw light and heavy punches.
- **M** enables slow motion. **Escape** pauses. **N** advances one tick while paused.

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

## Scripted zombie checks

Press T to switch off autonomous attacks first.

- Move beyond the doorway to open ground near the zombie. Direct steering can get stuck behind walls. Press **Z** (ankle sweep), **X** (chest swipe), **C** (overhead) and **V** (jumping strike) — or the HUD buttons — and watch the phase/tick readouts and cyan sweep lines. A planted foot should take the sweep; jump or roll to clear it.
- Roll through a chest swipe (Space about eight ticks before the active window): no damage expected. Walk 2.5 m away and confirm attacks miss; stand behind the door wall and confirm cover blocks the swipe.
- Punch the zombie with LMB: it should stagger and knock back; kill it and confirm it falls and R revives it at spawn.
- Press **Q** to lock on: the camera follows the target and punches aim at it; use the mouse wheel to cycle. Kill the target and confirm the lock releases without changing your heading. Press **M** for slow motion and **Esc** + **N** to single-step a tick.

