# TASK A3: Procedural Enemy & Pickup Spritesheets (`BloodPact.Client`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Zero GC Pressure:** No heap allocations inside `Update()` or `Draw()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Client/Rendering/ProceduralCharacterTextures.cs`
- `src/BloodPact.Core/Ecs/Components/AnimationComponent.cs`
- `src/BloodPact.Data/Content/assets_manifest.json`

## Requirements:
1. Create `src/BloodPact.Client/Rendering/ProceduralEntityTextures.cs` (executed once at startup, implements `IDisposable`):
   - Generate 8-directional (`Idle` + `Walk` frames) pixel-art `Texture2D` sheets with `#141018` outlines and `45°` top-left highlights:
     - `enemy_feral_ghoul` (`16x20`): hunched silhouette, pale rotting skin (`#7A8B7A`), tattered cloth (`#3B3238`), crimson claws (`#9E1B24`).
     - `enemy_grave_hound` (`16x20`): low quadrupedal beast silhouette, gaunt dark fur (`#25232E`), glowing crimson eyes (`#D92638`).
     - `enemy_witch_hunter` (`16x20`): wide-brimmed inquisitor hat, dark leather coat (`#2E2228`), silver blade glint (`#C8D6E5`).
     - `enemy_huntmaster_varr` (`16x24`): tall elite captain, crimson-trimmed mantle (`#9E1B24`), silver pauldrons, greatsword.
   - Generate `16x16` pickup sprites for `item_moon_chalice` (silver/crimson goblet), `item_burial_token` (engraved slate/gold medallion), and `item_blood_vial` (glass vial filled with `#D92638` crimson liquid).
2. Register all generated textures in the Client texture registry so entities spawned with these `TextureKey`s render automatically.
3. Run `dotnet build BloodPact.sln --nologo -v q` and `dotnet test BloodPact.sln --nologo -v q`.
