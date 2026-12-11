# TASK A2: Procedural Gothic Tileset & Prop Atlas Generator (`BloodPact.Client`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Zero GC Pressure:** No heap allocations inside `Update()` or `Draw()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Client/Rendering/ProceduralCharacterTextures.cs`
- `src/BloodPact.Client/Rendering/TopDownMapRenderer.cs`
- `src/BloodPact.Data/Content/assets_manifest.json`

## Requirements:
1. Create `src/BloodPact.Client/Rendering/ProceduralEnvironmentAtlas.cs` (executed once at content load, implements `IDisposable` to dispose `Texture2D`):
   - Pack all 10 `16x16` tiles and 8 `16x24` props from `assets_manifest.json` into a single `Texture2D` atlas with `IReadOnlyDictionary<string, Rectangle>` lookup.
   - Enforce Dark Gothic Pixel Art rules: `#141018` selective outlines (never `#000000`), `45°` top-left light source highlights, desaturated slate/stone (`#2A2D3E`, `#3F445B`), crimson accents (`#9E1B24`, `#D92638`), and pale moonlight (`#B8C8D8`).
   - Use deterministic seeded hash noise (`int seed = 1337`) so tiles (`tile_cobblestone`, `tile_moss_stone`, `tile_dead_grass`, `tile_crypt_floor`) repeat seamlessly without edge seams.
2. Update `TopDownMapRenderer` to resolve tile IDs through `ProceduralEnvironmentAtlas` using `SamplerState.PointClamp` with zero heap allocations inside `Draw()`.
3. Run `dotnet build BloodPact.sln --nologo -v q` and `dotnet test BloodPact.sln --nologo -v q`.
