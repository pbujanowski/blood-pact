# TASK G1: Unified GameplayEventBuffer & Fixed-Slot StatusEffectSystem (`BloodPact.Core`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Core Decoupling:** `BloodPact.Core` MUST NOT reference `Microsoft.Xna.Framework`.
- **Zero GC Pressure:** Plain `struct` components ONLY, zero heap allocations inside `Update()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Core/Audio/AudioEventBuffer.cs` (or `GameplayWorld.cs`)
- `src/BloodPact.Core/Ecs/Systems/MeleeAttackSystem.cs`
- `src/BloodPact.Core/Ecs/Systems/FeedSystem.cs`

## Requirements:
1. **Unified Ring-Buffer Event Bus (`BloodPact.Core.Events`):**
   - Create `public enum GameplayEventType : byte { MeleeSlash, MeleeHit, MistDash, FeedExecuted, BloodFrenzyTriggered, PowerCast, QuestCompleted, LevelUp, LocationDiscovered, SuspicionIncreased }`.
   - Create `public readonly struct GameplayEvent` containing `GameplayEventType Type`, `System.Numerics.Vector2 WorldPosition`, `float Magnitude`, and `int EntityId`.
   - Implement `GameplayEventBuffer` (fixed-size `GameplayEvent[]` ring buffer of capacity `128`, zero allocations on `Enqueue` / `TryDequeue`) and expose it on `GameplayWorld` alongside or replacing `AudioEventBuffer`.
   - Update `MeleeAttackSystem`, `DashSystem`, `FeedSystem`, `BloodFrenzySystem`, `QuestSystem`, and `ExperienceSystem` to emit rich `GameplayEvent` entries with world coordinates and damage/heal magnitudes.
2. **Fixed-Slot Status Effect System (`BloodPact.Core.Ecs`):**
   - Create `public enum StatusEffectType : byte { None = 0, Fear = 1, StealthShadow = 2, AttackSpeedBoost = 3, Stunned = 4, Bleed = 5 }`.
   - Create `public struct StatusEffectSlot { public StatusEffectType Type; public float RemainingDuration; public float Magnitude; }`.
   - Create plain `struct` component `StatusEffectsComponent` with fixed inline fields (8 slots `Slot0..Slot7` or fixed buffer, zero heap arrays) and a helper `StatusEffectSystem` that ticks down active durations, applies periodic effects (e.g., `Bleed` damage ticks), clears expired slots, and integrates with `EnemyAiSystem` (`Fear` forces `AiState.Flee`, `Stunned` pauses actions).
3. **Tests (`BloodPact.Core.Tests`):**
   - Add headless xUnit tests in `tests/BloodPact.Core.Tests/GameplayEventAndStatusTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) covering ring-buffer wrap-around, status slot expiration, `Fear` forcing enemy flee behavior, and `Bleed` damage ticking.
   - Run `dotnet test BloodPact.sln --nologo -v q`.
