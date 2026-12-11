# TASK W3: Tile Walkability Metadata & Sliding Tile Collision (`BloodPact.Core`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Architecture:** Plain `struct` components ONLY in `BloodPact.Core` (zero methods, zero MonoGame types), cached `QueryDescription`/`ForEach`, zero heap allocations in `Update()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Core/Ecs/Systems/CollisionSystem.cs`
- `src/BloodPact.Core/Ecs/Components/CircleColliderComponent.cs`
- `src/BloodPact.Core/World/ChunkData.cs`

## Requirements:
1. Add a data-driven `TileWalkabilityTable` in `BloodPact.Core.World` mapping integer tile IDs to `bool IsSolid` (e.g., `tile_ruined_wall` and `tile_water_dark` are solid; floor/path/grass/soil tiles are walkable; configurable via JSON or builder).
2. Implement `TileCollisionSystem` (or extend `CollisionSystem`) in `BloodPact.Core.Ecs.Systems`:
   - Resolve moving entities with `PositionComponent` + `CircleColliderComponent` against nearby solid tiles across active `ChunkData` chunks (including negative chunk coordinates like `(-1, 0)` and `(1, -1)`).
   - Resolve X and Y axes independently so entities slide smoothly along building walls and crypt/chapel interiors without snagging or tunneling.
   - Zero heap allocations inside `Update()`.
3. Add headless xUnit tests in `tests/BloodPact.Core.Tests/TileCollisionSystemTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) covering:
   - Solid tile blocking circle movement
   - Diagonal movement sliding along a wall
   - Collision across negative chunk boundaries (`ChunkX = -1` to `0`)
   - Unloaded/missing chunk boundary handling.
4. Run `dotnet test BloodPact.sln --nologo -v q`.
