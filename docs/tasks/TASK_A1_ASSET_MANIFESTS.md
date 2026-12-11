# TASK A1: Asset Manifests & Validation (`BloodPact.Core` & `BloodPact.Data`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Core/Ecs/Components/SpriteComponent.cs`
- `src/BloodPact.Data/SampleContent.cs`

## Requirements:
1. Create `src/BloodPact.Data/Content/assets_manifest.json` with exact keys:
   - `Tiles` (`16x16`): `tile_cobblestone`, `tile_moss_stone`, `tile_dirt_path`, `tile_dead_grass`, `tile_grave_soil`, `tile_crypt_floor`, `tile_chapel_bloodstone`, `tile_ruined_wall`, `tile_water_dark`, `tile_wooden_plank`.
   - `Props` (`16x16` or `16x24`): `prop_gravestone`, `prop_dead_tree`, `prop_iron_fence`, `prop_brazier_lit`, `prop_hunter_tent`, `prop_barricade`, `prop_blood_altar`, `prop_wooden_crate`.
   - `Enemies` (`16x20` or `16x24`, 8-dir sheets): `enemy_feral_ghoul`, `enemy_grave_hound`, `enemy_witch_hunter`, `enemy_huntmaster_varr`.
   - `Pickups` (`16x16`): `item_moon_chalice`, `item_burial_token`, `item_blood_vial`.
   - `Sfx` (12 keys): `sfx_melee_slash`, `sfx_melee_hit`, `sfx_mist_dash`, `sfx_feed_bite`, `sfx_blood_frenzy`, `sfx_crimson_lance`, `sfx_shadow_step`, `sfx_beast_howl`, `sfx_ghoul_growl`, `sfx_hunter_shout`, `sfx_quest_complete`, `sfx_ui_click`.
   - `Music` (3 keys): `bgm_vesper_night`, `bgm_combat_tension`, `bgm_blood_moon`.
2. Create immutable C# models in `BloodPact.Core.Content` (`AssetManifestDefinition`, `SpriteAssetEntry`, `AudioAssetEntry`) and a `System.Text.Json` loader/validator rejecting duplicate keys, non-positive frame dimensions, or missing required sections.
3. Add xUnit tests in `tests/BloodPact.Core.Tests/AssetManifestLoaderTests.cs` using naming convention `MethodOrSystem_StateUnderTest_ExpectedBehavior` covering valid JSON parsing, duplicate key rejection, and invalid dimension rejection.
4. Run `dotnet test BloodPact.sln --nologo -v q`.
