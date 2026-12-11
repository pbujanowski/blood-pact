# TASK G2: Three Active Bloodline Powers — Blood Lance, Shadow Step & Beast Howl (`BloodPact.Core` & `BloodPact.Client`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Core Decoupling:** `BloodPact.Core` MUST NOT reference `Microsoft.Xna.Framework`.
- **Zero GC Pressure:** Plain `struct` components ONLY, zero heap allocations inside `Update()` or `Draw()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Core/Input/InputFrame.cs`
- `src/BloodPact.Core/Ecs/Components/BloodPoolComponent.cs`
- `src/BloodPact.Core/Ecs/Systems/CharacterCreationSystem.cs`
- `src/BloodPact.Core/Ecs/Systems/StatusEffectSystem.cs`

## Requirements:
1. **Power Components (`BloodPact.Core.Ecs.Components`):**
   - Create `public enum VampiricPowerId : byte { None = 0, BloodLance = 1, ShadowStep = 2, BeastHowl = 3 }`.
   - Create plain `struct` components:
     - `EquippedPowerComponent`: `VampiricPowerId ActivePower`, `float CooldownRemaining`, `float BaseCooldown`, `float BloodCost`.
     - `ProjectileComponent`: `System.Numerics.Vector2 Direction`, `float Speed`, `float RemainingLifetime`, `float Damage`, `float LifeStealFraction`, `int OwnerFaction`, `int PierceRemaining`.
2. **Power Execution & Projectile Systems (`BloodPact.Core.Ecs.Systems`):**
   - Create `VampiricPowerSystem` triggered when `InputFrame` presses the Vampiric Power action (`Q` / `Right Shift` / Gamepad `RB`), checking `CooldownRemaining <= 0` and `BloodPool.Current >= BloodCost` (scaling damage/duration with `BloodPotency` and `Occultism`):
     - **`BloodLance` (Crimson Path):** Spawns a piercing crimson projectile in the player's aim direction that deals damage (`22 + BloodPotency * 3`) to up to 2 opposing-faction enemies and heals the caster for `25%` of damage dealt.
     - **`ShadowStep` (Shadow Path):** Teleports the player behind the nearest opposing-faction enemy within `6.0` tiles along the aim cone, applies `StatusEffectType.Stunned` (`1.2s`) to that target, and grants brief `InvulnerabilityComponent` (`0.4s`).
     - **`BeastHowl` (Beast Path):** Emits an AoE roar (`radius = 4.5` tiles) applying `StatusEffectType.Fear` (`3.0s`) to opposing enemies and granting the player `StatusEffectType.AttackSpeedBoost` (`+35%` for `4.0s`).
   - Create `ProjectileSystem` moving `ProjectileComponent` entities, checking opposing-faction circle collisions, queuing `PendingDamageComponent`, decrementing `PierceRemaining`, and destroying expired projectiles.
   - Emit `GameplayEventType.PowerCast` and corresponding SFX (`sfx_crimson_lance`, `sfx_shadow_step`, `sfx_beast_howl`).
3. **Client Rendering (`BloodPact.Client`):**
   - Render active `ProjectileComponent` entities as glowing crimson/dark-purple pixel-art bolts with `SamplerState.PointClamp` (zero allocations in `Draw()`).
4. **Tests (`BloodPact.Core.Tests`):**
   - Add headless xUnit tests in `tests/BloodPact.Core.Tests/VampiricPowerSystemTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) covering Blood Pool cost deduction, cooldown enforcement, `BloodLance` piercing + lifesteal, `ShadowStep` teleport + stun, and `BeastHowl` AoE fear.
   - Run `dotnet build BloodPact.sln --nologo -v q` and `dotnet test BloodPact.sln --nologo -v q`.
