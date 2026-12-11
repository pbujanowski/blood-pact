# TASK G6: Bloodline & Gender Reactive Dialogues + Headless Combat Balance Simulator (`BloodPact.Core`, `BloodPact.Data`, `BloodPact.Core.Tests`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `.github/copilot-instructions.md` or unrelated `docs/*.md` files.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Core Decoupling:** `BloodPact.Core` MUST NOT reference `Microsoft.Xna.Framework`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Core/Ecs/Systems/DialogueSystem.cs`
- `src/BloodPact.Core/Ecs/Components/CharacterIdentityComponent.cs`
- `src/BloodPact.Data/Content/prologue/dialogues.json`
- `src/BloodPact.Data/Content/prologue/enemies.json`

## Requirements:
1. **Bloodline & Gender Conditional Dialogue Nodes (`BloodPact.Core` & `BloodPact.Data`):**
   - Extend `DialogueDefinition` (and its JSON schema) with optional filter properties:
     - `string? RequiredBloodlineId` (e.g. `"aristocrat"`, `"nightstalker"`, `"feral"`)
     - `CharacterGender? RequiredGender` (`Male` or `Female`)
   - Update `DialogueSystem` so when resolving an NPC's active dialogue, conditional nodes matching the player's `CharacterIdentityComponent` (`Bloodline` / `Gender`) take priority over generic fallback nodes.
   - Add reactive dialogue variants in `src/BloodPact.Data/Content/prologue/dialogues.json` for `elder_marek` and `sister_lyra` (e.g., Lyra reacts differently to a noble `aristocrat` Lady/Lord vs. a savage `feral` predator).
2. **Headless Combat Balance Simulator (`BloodPact.Core.Tests`):**
   - Create `tests/BloodPact.Core.Tests/CombatBalanceSimulationTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) that spins up a real headless `GameplayWorld` with all combat systems (`MovementSystem`, `EnemyAiSystem`, `MeleeAttackSystem`, `DamageSystem`, `StaggerSystem`, `FeedSystem`, `BloodPoolSystem`, `StatusEffectSystem`) and deterministic `IRandomProvider`:
     - **Scenario 1 (Fodder & Feed Loop):** Level 1 player vs. 2 `feral_ghoul`s — asserts player survives, staggers at least one ghoul, executes `Feed`, and finishes with positive HP and Blood Pool.
     - **Scenario 2 (Hunter Duel):** Level 1 player using active power + dash vs. 1 `witch_hunter` — asserts TTK (Time-To-Kill) stays within balanced bounds (`3s..20s`) and player is not one-shot.
     - **Scenario 3 (Boss Encounter):** Level 2 player (with 1 allocated attribute + unlocked power) vs. `huntmaster_varr` — asserts boss takes at least `8s` to defeat and cannot one-shot the player (`MaxSingleHit < 50% PlayerMaxHp`).
3. Run `dotnet test BloodPact.sln --nologo -v q`.
