# Remaining risks · 2026-12-26

- **Test verification pending** — Logs/Audit.XNg971 passed 44/45. The only failure occurred during input teardown after BufferedHeavyFiresAfterJab. Unity destroys temporary default settings when the entire settings object is replaced. The fixture now saves, restores and asserts the two routing values in place. Re-run ./Audit_Lab.command to verify.
- **Medium** — Verify physical reach, arm and foot alignment, interruption, rolls against walls, high and low attacks, timing across frame rates and camera clipping. Procedural animation and two-sphere limb approximations are not exact mesh collisions. The movement capsule stays upright during rolls.
- **Medium** — The scripted zombie steers directly and can stick on walls or the sedan. It has no obstacle routing or autonomous attack selection. These belong outside this audit. Use open ground beyond the doorway for scripted tests.
- **Medium** — No Unity profiler data. Lock selection still searches the scene on user command. The shared tick driver is scoped to the current one-survivor, one-zombie lab.
- **Low** — Standalone compiler issued CS1701 for a cached netstandard reference. Check Unity's own Console after package import.
