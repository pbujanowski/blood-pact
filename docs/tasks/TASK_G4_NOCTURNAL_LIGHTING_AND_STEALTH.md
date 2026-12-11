# TASK G4: Nocturnal Ambient Lighting, Torch Cones & Shadow Stealth (`BloodPact.Core` & `BloodPact.Client`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Core Decoupling:** `BloodPact.Core` MUST NOT reference `Microsoft.Xna.Framework`.
- **Zero GC Pressure:** Plain `struct` components ONLY, zero heap allocations inside `Update()` or `Draw()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Core/Ecs/Components/MoonCycleComponent.cs`
- `src/BloodPact.Core/Ecs/Systems/EnemyAiSystem.cs`
- `src/BloodPact.Client/Game1.cs`
- `src/BloodPact.Client/Rendering/TopDownMapRenderer.cs`

## Requirements:
1. **Light Source & Shadow Stealth Components (`BloodPact.Core`):**
   - Create plain `struct` components:
     - `LightSourceComponent`: `float Radius`, `float Intensity`, `uint ColorRgba`, `bool IsActive` (attached to `prop_brazier_lit`, `prop_blood_altar`, and `witch_hunter` torches).
     - `ShadowStealthComponent`: `bool IsInShadows`, `float StealthDamageMultiplier` (`1.35f` when striking from shadows), `float AggroRadiusMultiplier` (`0.65f` when in shadows).
   - Implement `ShadowStealthSystem` in `BloodPact.Core`:
     - Determine whether the player stands outside all active `LightSourceComponent` radii.
     - Set `ShadowStealthComponent.IsInShadows = true` when unlit, reducing enemy aggro detection radius in `EnemyAiSystem` and boosting the player's next melee/power opening strike damage.
2. **Atmospheric Night & Point Light Overlay (`BloodPact.Client`):**
   - Create `NocturnalLightingRenderer` in `BloodPact.Client/Rendering/`:
     - Pre-generate a soft radial light-falloff `Texture2D` mask (`128x128` radial gradient) once at startup (`IDisposable`).
     - Render a nocturnal darkness multiply overlay tinted by the active `MoonPhase` (deep cold blue `#182038` on `NewMoon`, pale silver `#28344C` on `Waxing`/`Waning`, eerie crimson-violet `#3A1624` on `BloodMoon`), punching warm amber/crimson light circles for every active `LightSourceComponent` and a subtle personal moonlight radius around the player (zero heap allocations in `Draw()`).
3. **Tests (`BloodPact.Core.Tests`):**
   - Add headless xUnit tests in `tests/BloodPact.Core.Tests/ShadowStealthSystemTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) covering lit vs. unlit detection, aggro radius reduction in shadows, and ambush damage bonus.
   - Run `dotnet build BloodPact.sln --nologo -v q` and `dotnet test BloodPact.sln --nologo -v q`.
