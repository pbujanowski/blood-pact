# TASK A9: Camera Pixel-Snapping, Entity Visibility Fix & Dynamic Building Roof Cutaway (`BloodPact.Core`, `BloodPact.Client`, `BloodPact.Data`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Core Decoupling:** `BloodPact.Core` MUST NOT reference `Microsoft.Xna.Framework`.
- **Zero GC Pressure:** Plain `struct` components ONLY, zero heap allocations inside `Update()` or `Draw()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Client/Game1.cs`
- `src/BloodPact.Client/Rendering/TopDownMapRenderer.cs`
- `src/BloodPact.Client/Rendering/LayeredCharacterRenderer.cs`
- `src/BloodPact.Client/Rendering/ProceduralEnvironmentAtlas.cs`
- `src/BloodPact.Data/Content/assets_manifest.json`

## Requirements:
1. **Guarantee Entity, Player & NPC Visibility (`BloodPact.Client`):**
   - Audit and fix render pass ordering and `LayerDepth` in `Game1.cs`, `TopDownMapRenderer.cs`, and `LayeredCharacterRenderer.cs`:
     - **Pass 1 (Ground & Floor Tiles):** Draw terrain tiles with `LayerDepth = 0.0f` (or separate `SpriteBatch` pass before entities) so floor tiles NEVER occlude characters, NPCs, or enemies.
     - **Pass 2 (Props, Player, NPCs & Enemies):** Sort all standing entities by world Y coordinate (`LayerDepth` normalized cleanly into `[0.1f, 0.8f]`) and verify `Color.White` (alpha = `255`) is used so every character, NPC, and enemy is 100% visible.
     - **Pass 3 (Building Roof Overlay):** Draw ONLY non-empty roof tiles (`roofTileId > 0`) on `LayerDepth = 0.9f` (or a final `SpriteBatch` pass after entities). Never draw empty/zero roof cells over open ground.
2. **Fix Camera Movement Texture Shimmering (`BloodPact.Client`):**
   - In `Game1.cs` (or camera matrix builder), round the final screen-space camera translation (`MathF.Round(tx)`, `MathF.Round(ty)`) before passing the transform matrix to `SpriteBatch.Begin(..., SamplerState.PointClamp, ...)` so sub-pixel float positions never cause pixel shimmering or tile seam flicker.
   - In `ProceduralEnvironmentAtlas.cs`, pack each `32x32` tile with a `2px` border (`1px` extruded edge duplicate on all 4 sides) while keeping `Rectangle` source bounds pointing to the inner `32x32` region.
3. **Dynamic Building Roofs & Interior Cutaway (`BloodPact.Core`, `BloodPact.Client`, `BloodPact.Data`):**
   - Add roof tile entries to `assets_manifest.json` (`tile_roof_slate`, `tile_roof_thatch`, `tile_wall_front_facade`) and generate high-contrast `32x32` shingled slate and weathered thatch roof textures in `ProceduralEnvironmentAtlas.cs`.
   - Create plain `struct` component `BuildingRoofZoneComponent` in `BloodPact.Core.Ecs.Components`: `int BuildingId`, `float MinX`, `float MinY`, `float MaxX`, `float MaxY`, `float RevealMargin` (`1.25f` tiles), `float CurrentAlpha`, `float TargetAlpha`, and `bool Initialized` (initializing `CurrentAlpha = 1.0f` on first system tick so default `0f` struct memory never starts invisible).
   - Create `RoofVisibilitySystem` in `BloodPact.Core.Ecs.Systems` (zero heap allocations in `Update()`) that smoothly interpolates `CurrentAlpha` toward `0.08f` when the player approaches or enters `[MinX - RevealMargin, MaxX + RevealMargin]` x `[MinY - RevealMargin, MaxY + RevealMargin]`, and back toward `1.0f` when leaving.
   - Define `BuildingRoofZone` entries in the prologue/world scenario JSON covering building interiors so approaching a doorway smoothly reveals the interior floor, props, and enemies.
4. **Tests & Verification:**
   - Add headless xUnit tests in `tests/BloodPact.Core.Tests/RoofVisibilitySystemTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) verifying opaque default state (`1.0f`), fade-out when entering a building zone, and restoration upon leaving.
   - Run `dotnet build BloodPact.sln --nologo -v q` and `dotnet test BloodPact.sln --nologo -v q`.
