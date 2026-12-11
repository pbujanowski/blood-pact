# TASK A4: Core Audio Event Ring-Buffer & DSP Synthesizer (`BloodPact.Core` & `BloodPact.Client`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Core Decoupling:** `BloodPact.Core` MUST NOT reference `Microsoft.Xna.Framework`.
- **Zero GC Pressure:** No heap allocations inside `Update()` or `Draw()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Client/Game1.cs`
- `src/BloodPact.Core/Ecs/Systems/MeleeAttackSystem.cs`
- `src/BloodPact.Core/Ecs/Systems/FeedSystem.cs`
- `src/BloodPact.Core/Ecs/Systems/DashSystem.cs`

## Requirements:
1. Create `src/BloodPact.Core/Audio/AudioEventBuffer.cs` (zero MonoGame references, fixed-size ring buffer of capacity `64`, zero heap allocations on `Enqueue`/`TryDequeue`) and expose it on `GameplayWorld`.
2. Emit semantic `SfxKey` events from Core systems:
   - `MeleeAttackSystem`: `sfx_melee_slash` on active phase start, `sfx_melee_hit` when damage is queued.
   - `DashSystem`: `sfx_mist_dash` on dash trigger.
   - `FeedSystem`: `sfx_feed_bite` on feed execution.
   - `BloodFrenzySystem`: `sfx_blood_frenzy` when frenzy activates.
   - `QuestSystem`: `sfx_quest_complete` on quest completion.
3. Create `src/BloodPact.Client/Audio/ProceduralAudioBank.cs` (executed once on startup, implements `IDisposable`):
   - Generate `44100Hz, 16-bit Mono PCM` `SoundEffect` instances in memory via deterministic math (`MathF.Sin`, seeded white/pink noise, exponential envelopes) for all 12 `Sfx` keys in `assets_manifest.json`.
   - Generate 1 loopable `44100Hz, 16-bit Stereo` dark gothic ambient track (`bgm_vesper_night`, 16-second seamless loop in D-minor with low pipe-organ drone + soft nocturnal wind noise).
4. Drain `AudioEventBuffer` once per frame in `Game1.Update()` and apply `GameSettings` Master/SFX/Music volumes and mute flags (zero allocations per frame).
5. Add headless xUnit tests in `tests/BloodPact.Core.Tests/AudioEventBufferTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) verifying event emission on melee/dash/feed and ring-buffer wrap-around safety.
6. Run `dotnet test BloodPact.sln --nologo -v q`.
