# TASK W2: Runtime Chunked Map Rendering & Dynamic World Bounds (`BloodPact.Core` & `BloodPact.Client`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Zero GC Pressure:** Pre-allocate and reuse buffers/collections. No heap allocations inside `Update()` or `Draw()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Client/Rendering/TopDownMapRenderer.cs`
- `src/BloodPact.Client/Game1.cs`
- `src/BloodPact.Core/Math/TopDownMath.cs` (or coordinate helper file)

## Requirements:
1. Add deterministic world-bounds calculation and clamping helpers in `BloodPact.Core` (`WorldBoundsHelper`):
   - Compute min/max world tile bounds `(MinX, MinY, MaxX, MaxY)` from active `ChunkData` coordinates (`ChunkX * ChunkSize` to `(ChunkX + 1) * ChunkSize`).
   - Provide `ClampToWorldBounds(Vector2 position, in WorldBounds bounds, float margin)` supporting negative chunk coordinates (e.g. `ChunkX = -1`).
2. Refactor `TopDownMapRenderer` in `BloodPact.Client`:
   - Remove hardcoded `MapSize = 32` constants and draw from `IReadOnlyDictionary<(int X, int Y), ChunkData>` (or `ChunkCoordinate` map).
   - Cull tiles outside the active camera viewport rectangle so only visible tiles are submitted to `SpriteBatch` (zero heap allocations in `Draw()`).
3. Update `Game1.cs` to replace hardcoded `0..31` `ClampToMapBounds()` constants with `WorldBoundsHelper.ClampToWorldBounds(...)` derived from loaded chunks.
4. Add headless xUnit tests in `tests/BloodPact.Core.Tests/WorldBoundsHelperTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) covering `3x2` chunk regions with negative coordinates (`-1..1` X, `-1..1` Y).
5. Run `dotnet build BloodPact.sln --nologo -v q` and `dotnet test BloodPact.sln --nologo -v q`.
