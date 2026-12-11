# TASK W5: Region Preload, Location Discovery & Encounter Polish (`BloodPact.Core` & `BloodPact.Client`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Architecture:** Plain `struct` components ONLY in `BloodPact.Core` (zero methods, zero MonoGame types), zero heap allocations inside `Update()` or `Draw()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Core/Ecs/Systems/ChunkStreamingSystem.cs`
- `src/BloodPact.Core/Ecs/Systems/QuestSystem.cs`
- `src/BloodPact.Client/Game1.cs`
- `src/BloodPact.Data/Content/prologue/quests.json` (or `scenario.json`)

## Requirements:
1. **Region Preload & Streaming Integration (`BloodPact.Client`):**
   - Update session initialization in `Game1.cs` to load `vesper_outskirts.world.json`, preload all 6 region chunks into the active chunk dictionary and `TileCollisionSystem`, and wire `ChunkStreamingSystem` so future multi-region expansion works seamlessly without pop-in.
2. **Location Discovery & HUD Banner (`BloodPact.Core` & `BloodPact.Client`):**
   - Add `DiscoveredLocationComponent` / `LocationDiscoverySystem` in `BloodPact.Core` that checks player proximity against `WorldLocationDefinition` radii, marks locations discovered once, and exposes the active location name + discovery timer for the Client HUD (zero heap allocations in `Update()`).
   - Render a subtle gothic location banner on the HUD when entering a new named location (e.g. `Vesper Crossroads`, `Graveyard Hollow`, `Hunter Camp`, `Moon Shrine Grove`, `Chapel Ruins`, `Ruined Mill`).
3. **Quest Objective Hints & Signpost Interactions (`BloodPact.Data`):**
   - Update prologue quest descriptions/objectives in `BloodPact.Data/Content/prologue/` to include directional location hints (e.g., `"Recover the Moon Chalice from Hunter Camp (West)"`, `"Slay Huntmaster Varr in Chapel Ruins (North-East)"`).
   - Add 2–3 readable signpost/landmark interaction nodes at Vesper Crossroads pointing players toward Graveyard Hollow (South), Hunter Camp (West), and Moon Shrine (East).
4. **Tests & Verification:**
   - Add headless xUnit tests in `tests/BloodPact.Core.Tests/LocationDiscoverySystemTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) verifying location entry detection, one-time discovery trigger, and coordinate-to-chunk mapping across all 6 chunks.
   - Run `dotnet build BloodPact.sln --nologo -v q` and `dotnet test BloodPact.sln --nologo -v q`.
