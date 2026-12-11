# TASK A6: Full Runtime Integration & Wiring (`BloodPact.Core` & `BloodPact.Client`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Core Decoupling:** `BloodPact.Core` MUST NOT reference `Microsoft.Xna.Framework`.
- **Zero GC Pressure:** No heap allocations inside `Update()` or `Draw()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Client/Game1.cs`
- `src/BloodPact.Client/Rendering/ProceduralEnvironmentAtlas.cs`
- `src/BloodPact.Client/Rendering/ProceduralEntityTextures.cs`
- `src/BloodPact.Client/Audio/ProceduralAudioBank.cs`
- `src/BloodPact.Data/Content/prologue/` (scenario/spawn loader files)

## Requirements:
1. **Wire Client Asset Lifecycles (`Game1.cs`):**
   - Instantiate and dispose `ProceduralEnvironmentAtlas`, `ProceduralEntityTextures`, and `ProceduralAudioBank` in `LoadContent()` / `UnloadContent()`.
   - Register all generated tile, prop, enemy, and pickup `TextureKey`s into the active sprite/entity renderers so spawned entities display their new procedural sprites automatically.
2. **Spawn Props & Pickups from Scenario Data (`BloodPact.Core` & `BloodPact.Client`):**
   - Extend scenario bootstrapping so `props` (e.g., `prop_gravestone`, `prop_brazier_lit`, `prop_blood_altar`, `prop_hunter_tent`, `prop_barricade`) spawn as static ECS entities with `PositionComponent`, `SpriteComponent`, and optional `AabbColliderComponent`.
   - Extend pickup spawning/interaction so picking up `item_blood_vial` restores `25` Blood Pool (clamped to `Max`) and emits `sfx_feed_bite`.
3. **Wire Remaining Audio Cues (`BloodPact.Core` & `BloodPact.Client`):**
   - Emit `sfx_ui_click` in `UiNavigationSystem` on button confirm/tab switch.
   - Emit `sfx_ghoul_growl` / `sfx_hunter_shout` in `EnemyAiSystem` upon transitioning from `Patrol` to `Chase` (with per-entity cooldown to prevent spam).
   - Switch active BGM in `ProceduralAudioBank` between `bgm_vesper_night` and `bgm_blood_moon` when `MoonCycleComponent` enters/exits `BloodMoon`.
4. **Tests & Verification:**
   - Add headless xUnit tests in `tests/BloodPact.Core.Tests/ConsumableAndAudioWiringTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) verifying `blood_vial` restoration, AI aggro SFX emission, and UI click SFX emission.
   - Run `dotnet build BloodPact.sln --nologo -v q` and `dotnet test BloodPact.sln --nologo -v q`.
