# TASK W4: Author Vesper Outskirts 3x2 Chunk World & Props (`BloodPact.Data` & `BloodPact.Core.Tests`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `.github/copilot-instructions.md` or unrelated `docs/*.md` files.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Data/Content/assets_manifest.json`
- `src/BloodPact.Data/Content/prologue/scenario.json`
- `docs/WORLD_EXPANSION_PLAN.md`

## Requirements:
1. Create `src/BloodPact.Data/Content/prologue/worlds/vesper_outskirts.world.json` defining the `3x2` chunk region (`96x64` tiles, `TileSize: 16`, `ChunkSize: 32`) with 6 chunks and 6 named locations:
   - `(0, 0)`: `vesper_crossroads` (safe hub, crossroads chapel shack walls, player spawn)
   - `(-1, 0)`: `hunter_camp` (west, tents & barricades)
   - `(0, 1)`: `graveyard_hollow` (south, crypt ruin walls & gravestones)
   - `(1, 0)`: `moon_shrine_grove` (east, shrine altar clearing)
   - `(1, -1)`: `chapel_ruins` (north-east, ruined chapel nave walls & boss arena)
   - `(-1, 1)`: `ruined_mill` (south-west, old road & ruined mill structure)
2. Generate the 6 valid `32x32` (`1024` tile IDs each) chunk JSON files under `src/BloodPact.Data/Content/prologue/worlds/vesper_outskirts/`:
   - `chunk_0_0.json`, `chunk_-1_0.json`, `chunk_0_1.json`, `chunk_1_0.json`, `chunk_1_-1.json`, `chunk_-1_1.json`.
   - Author connecting dirt roads (`tile_dirt_path`) linking all 6 chunks so roads align seamlessly across chunk borders, plus solid wall footprints (`tile_ruined_wall`) for the chapel shack, crypt ruin, ruined mill, and chapel nave.
3. Update `src/BloodPact.Data/Content/prologue/scenario.json` to reference `vesper_outskirts.world.json` and place all NPCs, enemy encounters, quest pickups, and props (`prop_gravestone`, `prop_dead_tree`, `prop_iron_fence`, `prop_brazier_lit`, `prop_hunter_tent`, `prop_barricade`, `prop_blood_altar`) in world coordinates across the 6 chunks.
4. Add headless xUnit validation tests in `tests/BloodPact.Core.Tests/VesperOutskirtsIntegrityTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) verifying that all 6 chunk JSONs load (`1024` tiles each), all entity/NPC/pickup spawns sit on walkable (non-solid) tiles inside world bounds, and all quest explore coordinates match defined locations.
5. Run `dotnet test BloodPact.sln --nologo -v q`.
