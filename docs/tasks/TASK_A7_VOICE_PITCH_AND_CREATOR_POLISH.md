# TASK A7: Gender-Aware Vocal Pitch, Enemy Bark Cues & 4x Character Creator Preview (`BloodPact.Core`, `BloodPact.Client`, `BloodPact.Data`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Core Decoupling:** `BloodPact.Core` MUST NOT reference `Microsoft.Xna.Framework`.
- **Zero GC Pressure:** Plain `struct` components ONLY, zero heap allocations inside `Update()` or `Draw()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Core/Ecs/Components/CharacterIdentityComponent.cs`
- `src/BloodPact.Core/Audio/AudioEventBuffer.cs`
- `src/BloodPact.Client/Audio/ProceduralAudioBank.cs`
- `src/BloodPact.Client/Rendering/LayeredCharacterRenderer.cs`
- `src/BloodPact.Client/Game1.cs`

## Requirements:
1. **Gender-Aware Audio Event Pitch (`BloodPact.Core` & `BloodPact.Client`):**
   - Extend `AudioEventBuffer` (or `AudioEvent` struct) with an optional `float PitchOffset` (`0.0f` default, clamped to `[-0.35f, +0.35f]`).
   - When humanoid entities (`Player`, `WitchHunter`, `HuntmasterVarr`) emit vocal SFX (`sfx_feed_bite`, `sfx_hunter_shout`, `sfx_beast_howl`), pass a gender-aware pitch offset based on `CharacterIdentityComponent.Gender` (`+0.14f` for `Female`, `-0.08f` for `Male`, plus minor deterministic jitter `±0.03f` so combat barks sound organic).
   - Update `ProceduralAudioBank` in `BloodPact.Client` to pass `PitchOffset` into `SoundEffect.Play(volume, pitch, pan)`.
2. **4x Zoomed Live Character Preview in Character Creator (`BloodPact.Client`):**
   - Render a dedicated `4x` scaled (`128x160` screen px) pixel-crisp (`SamplerState.PointClamp`) live preview of the player character inside the Character Creator panel, cycling through idle/walk/attack poses or allowing direction rotation (`Left`/`Right` preview arrows) so skin, hair, cloak, eyes, and `Male`/`Female` silhouette differences are immediately visible while customizing.
3. **Tests & Verification:**
   - Add headless xUnit tests in `tests/BloodPact.Core.Tests/AudioPitchAndIdentityTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) verifying `Male` vs. `Female` pitch offsets on vocal SFX events and clamping bounds.
   - Run `dotnet build BloodPact.sln --nologo -v q` and `dotnet test BloodPact.sln --nologo -v q`.
