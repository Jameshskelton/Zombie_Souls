# Zombie Soulslike | Combat-first development plan

**First playable target** — Survive a fight in a parking lot, starting barehanded. Jump a low sweep, step outside a bite, roll through a delayed swing, and grab a plank before a second attacker closes in. A skilled player should be able to repeat the encounter without taking damage.

**Run target** — Survive indefinitely in a small town. Time alive is the score. A run ends on death. Start the next run with fists, a new loot layout and the knowledge of which streets are dangerous.

## Working decisions

- Single-player, offline, third-person 3D. Prototype on Mac with Unity LTS, C#, URP, Input System and a camera with collision avoidance. Use a rigged humanoid and rough, readable animations from the first collision test.
- Free movement and camera by default. Optional lock-on for duels, manual target switching and immediate release for retreat. Preserve movement direction when a target dies.
- Keyboard and mouse first. WASD moves, mouse aims, left and right clicks attack light and heavy, Space rolls, Shift sprints, F jumps, E interacts, Q toggles lock-on, wheel switches targets, 1 and 2 select weapons. Map actions independently so a controller can share them.
- Two carried weapons plus permanent fists. Dropped weapons stay on the ground. Start with no crafting, leveling, base building, multiplayer or permanent stat bonuses. Revisit after the survival loop works.

## 01 | Build the combat lab

Complete these tickets in order. Keep the lab as a permanent test scene.

- [ ] **01A** Create a 25 × 25 m lot with a one-meter grid, a wall, parked car, narrow doorway, stairs and instant reset. Add a follow camera, movement, sprint and lock-on. Check the camera against the wall and under the doorway.
- [ ] **01B** Add health, stamina, hit reaction, death and reset. Build a shared action timeline for player and zombies. Display current action, phase, elapsed ticks, stamina and buffered input.
- [ ] **01C** Animate a jab, cross and committed heavy punch. Test on a stationary dummy at marked distances. A normal punch damages each intersected target once. Record reach from the starting foot position.
- [ ] **01D** Script a zombie to repeat one selected attack on command. Add a low sweep, chest-high swipe and delayed overhead. Add roll, jump, normal movement evasion and a jumping strike. Draw all collision shapes, show why hits were rejected, and support slow motion and single-step playback.
- [ ] **01E** Add autonomous approach, choice of attack by distance, recovery and a chance to punish misses. Add synchronized contact sound, brief impact pause and distinct miss audio. Keep impact pause out of collision tests.
- [ ] **01F** Add the plank pickup, a second zombie and an encounter reset with the same starting positions. Run the acceptance tests below before expanding.

### Combat contract

Use a 60 Hz combat clock. Author startup, active intervals, recovery, movement, turning limits, stamina cost, stagger, damage and allowed follow-ups in data. Sample the matching pose before resolving contact. During startup, allow limited aiming. Commit facing at a visible cue. During recovery, honor only explicit cancel windows. Buffer one input for up to 120 ms and clear it on hit or death.

Separate the movement capsule from damageable shapes attached to head, torso, arms and legs. Sweeps should pass under tucked feet. Match weapon volumes to the striking surface. Sweep sampled points along the blade or limb between successive poses, subdividing fast arcs. Stop contact through solid cover. Record targets per attack and hit interval. Only deliberately timed multi-hit moves may strike again. Apply identical rules to both sides.

**Initial tuning hypotheses** — 100 HP and stamina. Jab costs 8, heavy punch 20, roll 24, jump 12. Regenerate 25 stamina per second after 0.5 seconds without spending. A roll takes 36 ticks and protects on ticks 5–18 inclusive, counting from zero. Jump has zero protected ticks. Start with a 0.55 m foot clearance at the apex. Measure against actual poses. Tune one variable per playtest.

| Lab attack | Startup / active / recovery in ticks | Read and response |
|---|---|---|
| Ankle sweep | 36 / 12 / 42 | Shoulder drops, hand scrapes ground. Jump late enough to clear it or retreat. |
| Chest swipe | 24 / 8 / 32 | Elbow flares. Step outside the arc or roll through it. Jumping into contact hurts. |
| Overhead | 58 / 7 / 50 | Both hands rise, pause, then descend. Sidestep after commitment. An early roll leaves the player exposed. |

### Acceptance tests

- [ ] Force contact on roll ticks 4, 5, 18 and 19. Expect damage, immunity, immunity and damage in separate trials.
- [ ] A planted foot takes the sweep. Tucked feet clear it. A midair torso intersecting a swipe takes damage. Walking just outside reach works with zero stamina.
- [ ] A fast blade crossing a thin target registers once. A wide arc can hit two bodies. A closed door blocks damage. An interrupted attack loses its remaining active frames.
- [ ] Repeat scripted cases at 30, 60 and 120 render FPS with identical combat inputs. Compare damage logs. Test a stair landing and a wall corner.
- [ ] Win the duel without damage three times. Have a fresh tester explain what caught them after each death. Review unclear hits in slow motion before adding enemies.

## 02 | Establish weapon identities

Build fists, plank, knife and spear first. Test each against a lone target, a pair in a doorway and three spread across open space. Record time to kill, stamina spent, damage taken and misses. A weapon that wins everywhere needs a clearer downside.

| Weapon | Light sequence | Heavy or special | Cost or weakness |
|---|---|---|---|
| Fists | Jab, cross | Stepping hook that staggers | Must enter bite range |
| 2×4 | Wide alternating swats | Overhead slam | Clips walls, long recovery |
| Knife | Quick cuts, reverse stab | Close lunging stab | Little crowd control |
| Spear | Straight pokes | Braced thrust against a charge | Narrow aim, slow to turn |
| Beer bottle | Short clubbing blows | Smash into a jagged shank | Shank trades stagger for quick stabs |
| Katana | Advancing diagonal cuts | Delayed draw cut | Advance can carry you into danger |
| European longsword | Descending cut, returning sweep | Two-handed vertical cleave | High stamina demand |
| Rapier | Rapid linear thrusts | Long lunge with retreating step | Vulnerable on the flanks |
| Saber | Curved cuts while moving sideways | Passing slash | Needs lateral space |
| Chainsaw | Short powered rake | Sustained contact with timed damage pulses | Fuel, noise and restricted movement |

Build each move as a combination of animation, trajectory and timing. Add a new weapon without changing the player controller. Validate the bottle transformation and chainsaw fuel separately after standard attacks work.

## 03 | Build the horde

Introduce one variant per playtest. Give each a recognizable silhouette, audible cue and punish window. Reuse the lab moves across the first three variants.

| Variant | Attack pattern | Opening |
|---|---|---|
| Drifter | Chest swipe, sometimes a second swipe signaled by the opposite shoulder | Counter after the second swing or relaxed shoulders |
| Crawler | Ankle sweep, then short forward bite | Jump the sweep and land beside it |
| Brute | Delayed overhead followed by a slow pull free | Circle and punish the recovery |
| Sprinter | Straight rush into a two-hand tackle | Step aside after it commits |
| Clutcher | Open arms, grab, bite on contact | Backstep and attack extended arms |
| Feinter | Raises one hand, pauses, lunges with the other | Read the forward step |
| Thresher | Three rotating swipes ending in a stumble | Stay out until it stumbles |
| Howler | Retreats, inhales, calls nearby zombies, then bites | Interrupt the inhale |
| Rare patrol officer | Baton feint, double strike, heavy finisher | Evade the finisher for a baton drop |
| Rare groundskeeper | Chainsaw rev, charge, stalled restart | Sidestep and punish the restart for the saw |

Start with two simultaneous committed attackers. Others flank, approach or reposition. Reserve physical space around the player, prevent bodies stacking, telegraph rear attacks audibly and stagger attack starts. Limit repeated hit-stun so a single mistake leaves a recovery opportunity. Test 3, 8, 16 and 32 active zombies. Measure frame times on the target Mac, aiming for 60 FPS. Reduce distant AI update frequency before sacrificing nearby collision accuracy.

**Gate** — Demonstrate a readable escape from a mixed group of eight with free camera. Verify no indefinite stun chains, silent rear hits or enemies waiting in a single queue. Log crowd size and simultaneous attack count at each death.

## 04 | Make one block worth exploring

Build a street loop around a diner, hardware store and clinic, with an alley connecting their back exits. The diner offers bottles and knives, the store offers planks and long weapons, and the clinic offers healing. Guarantee one basic pickup visible from spawn. Randomize other loot among authored locations. Use a short, interruptible pickup action. Leave combat running while looting.

Use narrow kitchens to reward knives, open lots for the plank and long aisles for thrusts. Give zombies navigable doors, stairs and alternate approaches. Test pursuit through every entrance and escape through every rear exit. Check sight lines, camera obstruction and weapon collision indoors.

Only the toughest rare armed variants drop weapons. Begin with a guaranteed visible weapon drop on defeating one, with rarity controlled by spawn frequency. Let players see the weapon before committing. Provide environmental routes to strong weapons too. Expand later with a sporting goods shop, fenced yards and a collector’s house for the swords.

## 05 | Turn the block into endless survival

- **0–2 minutes** — Teach scavenging with scattered Drifters. Leave at least one escape route open.
- **2–5 minutes** — Add Crawlers and Sprinters. Start alternating short pressure surges with quieter looting periods.
- **5–10 minutes** — Introduce Brutes, Howlers and the first chance of a rare armed encounter. Telegraph arrivals from existing streets.
- **10 minutes onward** — Vary group composition, arrival directions and time between surges. Respect the measured active enemy cap. Keep learned attack timings stable. Spawn outside view and away from the player, with a valid walking route.
- **Death** — Show survival time, best time, kills, killing attack and weapon used most. Offer immediate restart and same-seed retry for testing.

**Gate** — Run five full playtests and a 30-minute stress simulation. Check memory, frame times, stuck enemies, loot availability, dominant tactics and causes of death. Verify death resets all run state except personal best and settings.

## 06 | Expand only after the loop holds up

Complete the remaining weapons and variants, expand the town one connected block at a time, then add final art, lighting, animation transitions, controller support, remapping, camera shake settings and accessibility options. Repeat the combat tests whenever animations change.

**First public demo target** — One polished block, four weapon styles including fists, four common enemies (Drifter, Crawler, Brute and Sprinter), one rare armed enemy with a usable drop, endless survival, personal best and instant restart. Use the patrol officer and implement its baton as a fifth weapon with short backhand strikes and a heavy staggering blow. Use the demo roster for the first survival tests, substituting Sprinters for Howlers. Stock the diner with knives until bottles are ready. Keep the larger roster on the roadmap until players want another run.
