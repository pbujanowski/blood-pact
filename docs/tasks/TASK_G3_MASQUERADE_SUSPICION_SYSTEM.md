# TASK G3: Vampiric Masquerade & Regional Suspicion System (`BloodPact.Core` & `BloodPact.Client`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Core Decoupling:** `BloodPact.Core` MUST NOT reference `Microsoft.Xna.Framework`.
- **Zero GC Pressure:** Plain `struct` components ONLY, zero heap allocations inside `Update()` or `Draw()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Core/Ecs/Systems/FeedSystem.cs`
- `src/BloodPact.Core/Ecs/Systems/VampiricPowerSystem.cs`
- `src/BloodPact.Core/Ecs/Systems/EnemyAiSystem.cs`
- `src/BloodPact.Core/Ui/HudBuilder.cs` (and `HudSyncSystem.cs`)

## Requirements:
1. **Suspicion Component & System (`BloodPact.Core`):**
   - Create plain `struct` component `SuspicionComponent`: `float Current` (`0..100`), `float DecayRatePerSecond` (`1.5f`), `float HunterSpawnCooldown`, `int AlertTier` (`0 = Hidden`, `1 = Rumors`, `2 = Hunted`).
   - Implement `SuspicionSystem`:
     - Whenever the player executes `Feed` or casts an overt `VampiricPower` within `8.0` tiles of any living neutral/human NPC (`NpcDialogueComponent`), increase `SuspicionComponent.Current` (`+35` for open feeding, `+20` for overt blood/beast magic) and emit `GameplayEventType.SuspicionIncreased`.
     - Decay `Current` over time when out of NPC sight.
     - Update `AlertTier`: `0` (`< 30`), `1` (`30..69`, NPCs refuse optional side-chatter or express fear), `2` (`>= 70`, periodically spawns an elite `witch_hunter` ambush patrol `10..12` tiles away from the player along road bounds, capped at max 2 active ambush hunters).
2. **HUD Integration (`BloodPact.Core` & `BloodPact.Client`):**
   - Add a compact Masquerade / Suspicion indicator bar or icon badge to `HudBuilder` and sync it in `HudSyncSystem` (zero heap allocations per frame).
3. **Tests (`BloodPact.Core.Tests`):**
   - Add headless xUnit tests in `tests/BloodPact.Core.Tests/SuspicionSystemTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) covering open feed detection near NPCs, hidden feed in secluded areas (zero suspicion gain), decay clamping, and Tier 2 hunter ambush spawning.
   - Run `dotnet build BloodPact.sln --nologo -v q` and `dotnet test BloodPact.sln --nologo -v q`.
