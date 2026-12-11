# TASK A10: Multi-Frame Combat, Dash, Feed & Hit-Reaction Animations Synced with Hitboxes (`BloodPact.Core` & `BloodPact.Client`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Core Decoupling:** `BloodPact.Core` MUST NOT reference `Microsoft.Xna.Framework`.
- **Zero GC Pressure:** Plain `struct` components ONLY, zero heap allocations inside `Update()` or `Draw()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Core/Ecs/Components/AnimationComponent.cs`
- `src/BloodPact.Core/Ecs/Components/MeleeAttackComponent.cs`
- `src/BloodPact.Core/Ecs/Systems/MeleeAttackSystem.cs`
- `src/BloodPact.Core/Ecs/Systems/DashSystem.cs`
- `src/BloodPact.Core/Ecs/Systems/FeedSystem.cs`
- `src/BloodPact.Client/Rendering/ProceduralCharacterTextures.cs`
- `src/BloodPact.Client/Rendering/ProceduralEntityTextures.cs`
- `src/BloodPact.Client/Rendering/LayeredCharacterRenderer.cs`

## Requirements:
1. **Rich Animation State Machine (`BloodPact.Core`):**
   - Extend `AnimationState` enum (or `AnimationComponent` plain `struct`) to support distinct combat and movement states:
     - `Idle` (2 breathing/cloak-sway frames)
     - `Walk` (4 stride frames with vertical bob and arm/leg swing)
     - `AttackWindup` (telegraphed weapon/claw pullback synced to `MeleeAttackComponent` windup phase)
     - `AttackStrike` (full forward lunge + torso twist synced strictly to `MeleeAttackComponent` active hitbox phase)
     - `AttackRecovery` (follow-through return synced to recovery phase)
     - `MistDash` (elongated shadowy silhouette + trailing afterimage frames synced to `DashComponent`)
     - `FeedBite` (predatory lunge/grapple pose synced to `FeedSystem` execution)
     - `Hurt` (brief knockback flinch frame on taking damage)
   - Create/update `AnimationStateSystem` in `BloodPact.Core.Ecs.Systems` so every character, NPC, and enemy automatically transitions into the exact animation state and normalized frame progress (`0.0f..1.0f`) matching their active `MeleeAttackComponent`, `DashComponent`, `FeedComponent`, `PendingDamageComponent`, or `VelocityComponent` (zero allocations in `Update()`).
2. **Generate Multi-Frame 32x40 Combat & Action Spritesheets (`BloodPact.Client`):**
   - Extend `ProceduralCharacterTextures.cs` and `ProceduralEntityTextures.cs` (for both `Male` and `Female` player silhouettes and all enemy archetypes) to generate 8-directional frames for `AttackWindup`, `AttackStrike`, `AttackRecovery`, `MistDash`, `FeedBite`, and `Hurt`:
     - During `AttackWindup`, draw arms/weapon pulled back behind the shoulder.
     - During `AttackStrike`, draw forward torso lean, extended arm/silver blade or crimson claws, and an integrated pixel-art **crescent slash arc** (`#D6ECFF` silver steel for hunters/weapons, `#FF4258` crimson-violet energy for vampire claws/blood blades) whose exact radius and angle match `MeleeAttackComponent.Range` and `MeleeAttackComponent.ArcAngle` (replacing the placeholder debug rectangle).
     - During `MistDash`, draw a semi-transparent (`~55%` alpha) stretched crimson-mist silhouette with 2 trailing ghost afterimages.
3. **Sync Visual Slash Arc with Hitbox Collision (`BloodPact.Client`):**
   - Remove any temporary/debug solid-color rectangle drawn during melee attacks in `Game1.cs` or `LayeredCharacterRenderer.cs`.
   - Render the character's animated `AttackStrike` frame and crescent slash sprite aligned to `MeleeAttackComponent.AimDirection`, `Range`, and `ArcAngle` so visual weapon reach matches actual collision detection 1:1.
4. **Tests & Verification:**
   - Add headless xUnit tests in `tests/BloodPact.Core.Tests/AnimationStateSystemTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) verifying state transitions across `Idle -> Walk`, `AttackWindup -> AttackStrike -> AttackRecovery` phase synchronization, `MistDash` priority, and `Hurt` reaction.
   - Run `dotnet build BloodPact.sln --nologo -v q` and `dotnet test BloodPact.sln --nologo -v q`.
