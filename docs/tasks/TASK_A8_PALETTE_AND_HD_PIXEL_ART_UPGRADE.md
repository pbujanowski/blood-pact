# TASK A8: 32x32 HD Pixel-Art Resolution Upgrade, High-Contrast Gothic Palette & Detail Polish (`BloodPact.Client` & `BloodPact.Data`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Core Decoupling:** Keep `BloodPact.Core` world-unit math (`1.0f` = 1 tile) intact; update `TileSize` / sprite frame dimensions cleanly in `assets_manifest.json` and `BloodPact.Client`.
- **Zero GC Pressure:** No heap allocations inside `Update()` or `Draw()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Data/Content/assets_manifest.json`
- `src/BloodPact.Data/Schemas/character_creator.json`
- `src/BloodPact.Client/Rendering/ProceduralEnvironmentAtlas.cs`
- `src/BloodPact.Client/Rendering/ProceduralCharacterTextures.cs`
- `src/BloodPact.Client/Rendering/ProceduralEntityTextures.cs`
- `src/BloodPact.Client/Rendering/LayeredCharacterRenderer.cs`
- `src/BloodPact.Client/Rendering/TopDownMapRenderer.cs`
- `src/BloodPact.Client/Game1.cs`

## Requirements:
1. **Upgrade Asset Manifest Dimensions to 32x32 HD Pixel Art (`src/BloodPact.Data/Content/assets_manifest.json`):**
   - Double sprite frame dimensions across `assets_manifest.json` while keeping `1.0f` world-tile coordinate mapping intact:
     - `Tiles` & `Pickups`: `32x32`
     - `Props`: `32x32` (low props: `prop_barricade`, `prop_wooden_crate`, `prop_iron_fence`) and `32x48` (tall props: `prop_gravestone`, `prop_dead_tree`, `prop_brazier_lit`, `prop_hunter_tent`, `prop_blood_altar`)
     - `Characters` & `Enemies`: `32x40` (`32x48` for `enemy_huntmaster_varr`)
   - Update `TopDownMapRenderer`, `LayeredCharacterRenderer`, and world-to-screen pixel projection in `BloodPact.Client` so `1.0` world tile maps cleanly to `32x32` screen pixels (adjusting camera zoom slightly if needed so viewport framing remains comfortable).
2. **Create High-Contrast Hue-Shifted Palette (`BloodPact.Client/Rendering/GothicPalette.cs`):**
   - Define a vibrant, high-value-contrast Dark Gothic palette with clear hue-shifting between shadow, midtone, and highlight:
     - **Deep Ink & Shadow Outlines:** `#100C18` (outlines), `#1A172B` (deep shadow), `#292747` (mid shadow).
     - **Moonlit Slate & Stone:** `#3D426B` (base stone), `#5B6699` (lit stone), `#9AC2F0` (45° top-left moonlight rim highlight).
     - **Emerald Moss & Nocturnal Foliage:** `#173D3B` (deep moss), `#266960` (mid moss), `#45A38E` (bright moss/grass accent).
     - **Warm Timber, Rust & Gold:** `#45241C` (dark wood), `#7A4430` (mid wood), `#BA733C` (warm wood highlight), `#E8AD48` (bright gold/brass trim).
     - **Vampiric Crimson & Ember:** `#6E0D1C` (dried blood), `#C71C30` (rich crimson), `#FF4258` (bright blood/glow), `#FFA63B` (brazier/torch amber).
3. **Distinct High-Contrast Swatches in Character Creator (`src/BloodPact.Data/Schemas/character_creator.json`):**
   - Replace dark/similar color swatches with unmistakably distinct, readable gothic hues so every option in the Character Creator stands out clearly:
     - **Skin Tones:** Porcelain Pale (`#E8DCE0`), Moonlit Ash (`#C4B8C7`), Olive Dusk (`#9E8878`), Warm Umber (`#6E4E42`), Crimson-Tinted Noble (`#D9B4BC`), Corpse Pallor (`#9EB0A8`).
     - **Hair Colors:** Raven Black (`#1E1C2E`), Bone White (`#EDE8F0`), Blood Crimson (`#B81D30`), Copper Rust (`#B85A2A`), Midnight Indigo (`#2B4278`), Tarnished Gold (`#C99A3E`).
     - **Cloak / Attire Colors:** Royal Crimson (`#B81B2E`), Midnight Sapphire (`#234885`), Emerald Velvet (`#1D6650`), Aubergine Plum (`#5E276E`), Burnished Ochre (`#9E622B`), Charcoal Obsidian (`#2E3042`).
     - **Eye Colors:** Glowing Scarlet (`#FF2A44`), Ice Cyan (`#4CE0F5`), Amber Gold (`#FFB833`), Amethyst Violet (`#B84DFF`), Emerald Glow (`#33E68A`), Silver Mist (`#D6E6FF`).
4. **Upgrade Procedural Characters (`32x40`) with Distinct Male/Female Anatomy & Crisp Details (`ProceduralCharacterTextures.cs`):**
   - Upgrade all 8-directional (`Idle` + `Walk`) character layers (`Body`, `Hair`, `Cloak`, `Eyes`) to `32x40`:
     - **Male Silhouette:** Broad muscular shoulders (`16–18px` width), straight torso (`12px`), sturdy boots, and broad draped gothic coat/cloak.
     - **Female Silhouette:** Narrower shoulders (`12–13px`), clearly defined pinched waist (`8–9px`), flared hips/gothic skirted coat (`14–15px`), and subtle hip-sway walk cycle.
     - **32x40 Micro-Details:** Distinct head/jaw shading with chin shadow, 2x2 expressive glowing eyes with brow line, multi-strand hair shading with `45°` top-left specular highlights, high gothic collar, leather belt with gold buckle (`#E8AD48`), sleeve cuffs, and shaded boots.
   - Render a crisp `3x` or `4x` zoomed character preview inside the Character Creator UI panel so every pixel detail is clearly visible while customizing.
5. **Upgrade Procedural Enemies (`32x40` / `32x48`) & Environment Atlas (`32x32` / `32x48`):**
   - **`ProceduralEntityTextures` (`32x40` / `32x48`):** Render detailed 8-directional sheets with tattered cloth folds and bloody claws on `enemy_feral_ghoul`, ribcage/spine shading and glowing eyes on `enemy_grave_hound`, wide-brimmed inquisitor hat with gold buckle and silver rapier on `enemy_witch_hunter`, and ornate crimson-trimmed mantle + pauldrons + greatsword on `enemy_huntmaster_varr`.
   - **`ProceduralEnvironmentAtlas` (`32x32` / `32x48`):** Render beveled cobblestone blocks with mortar seams, lush emerald moss tufts on `tile_moss_stone`, carved skull/cross reliefs on `prop_gravestone`, gnarled bark branches on `prop_dead_tree`, glowing crimson runes on `prop_blood_altar`, animated-style bright ember bed (`#FFA63B` / `#FFE680`) in `prop_brazier_lit`, and iron-banded planks on `prop_wooden_crate`.
6. **Grounded Contact Shadows & Atmospheric Tint (`TopDownMapRenderer` / `LayeredCharacterRenderer`):**
   - Render a soft dark-indigo (`#100C18` at ~45% alpha) pixel oval shadow directly beneath characters, enemies, NPCs, and standing props using a pre-generated `28x12` shadow sprite (zero per-frame allocations).
   - Apply subtle phase-aware atmospheric color tinting in `Game1` / `TopDownMapRenderer` (`#E4ECFF` crisp moonlight on standard night, `#FFD4DC` crimson tint on `BloodMoon`).
7. **Verification:**
   - Update any asset dimension assertions in `AssetManifestLoaderTests.cs` if needed.
   - Run `dotnet build BloodPact.sln --nologo -v q` and `dotnet test BloodPact.sln --nologo -v q`.
