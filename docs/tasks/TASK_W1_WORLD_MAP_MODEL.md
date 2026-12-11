# TASK W1: World Map Data Model & Loader (`BloodPact.Core` & `BloodPact.Data`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Core Decoupling:** `BloodPact.Core` MUST NOT reference `Microsoft.Xna.Framework`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Core/World/ChunkData.cs` (or existing chunk/serialization files in `BloodPact.Core`)
- `src/BloodPact.Data/Content/prologue/scenario.json` (or existing scenario DTO/loader)

## Requirements:
1. Create immutable Core models in `BloodPact.Core.World` (or `BloodPact.Core.Content`):
   - `WorldLocationDefinition`: `string Id`, `string Name`, `System.Numerics.Vector2 Center`, `float DiscoveryRadius`.
   - `WorldChunkEntry`: `int ChunkX`, `int ChunkY`, `string ChunkFilePath`.
   - `WorldMapDefinition`: `string WorldId`, `string Name`, `int TileSize`, `int ChunkSize`, `System.Numerics.Vector2 PlayerSpawn`, `IReadOnlyList<WorldChunkEntry> Chunks`, `IReadOnlyList<WorldLocationDefinition> Locations`.
2. Extend `ScenarioDefinition` with optional `string? WorldFilePath` (keeping backward-compatible fallback when null so existing single-32x32 tests continue passing).
3. Implement `WorldMapJsonLoader` using `System.Text.Json` with strict validation:
   - Reject empty `WorldId`, non-positive `TileSize`/`ChunkSize`, empty `Chunks`, duplicate `(ChunkX, ChunkY)` coordinates, duplicate `Location.Id`s, or `PlayerSpawn` lying outside the bounding box of declared chunks.
4. Add headless xUnit tests in `tests/BloodPact.Core.Tests/WorldMapLoaderTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) covering valid `3x2` world loading, duplicate chunk coordinate rejection, out-of-bounds spawn rejection, and scenario backward compatibility.
5. Run `dotnet test BloodPact.sln --nologo -v q`.
