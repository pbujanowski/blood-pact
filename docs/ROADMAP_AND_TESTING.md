# Development Roadmap & Quality Assurance Strategy — Blood Pact

## 1. Phased Implementation Plan (For AI Task Execution)

### Phase 1: Core Foundation & Top-Down Engine (Weeks 1–2)

- [x] Set up the `.NET 10` solution (`BloodPact.Core`, `BloodPact.Client`, `BloodPact.Data`, `BloodPact.Core.Tests`) with MonoGame DesktopGL.
- [x] Integrate ECS (`Arch`) and establish the first spatial components and movement system.
- [x] Implement and test `TopDownMath` (Cartesian world/screen conversion + row depth calculation).
- [x] Build `IInputService` supporting unified Keyboard/Mouse and Gamepad actions.
- [x] Render a `32x32` orthographic pixel-art test map with camera follow and smooth zoom.
- [x] **Tests:** Unit tests for `TopDownMath` coordinate round-tripping and row-depth ordering.

### Phase 2: Chunk Streaming & Collision (Weeks 3–4)

- [x] Define and test `ChunkData` JSON serialization for fixed-size `32x32` chunks.
- [x] Implement and test `ChunkStreamingSystem` with a `3x3` active grid and async loading/unloading through `IChunkStore`.
- [x] Implement 2D Cartesian collision detection (Circle vs. AABB sliding collisions).
- [x] Implement eight-way screen-facing selection and idle/walk frame timing in the Core animation system.
- [x] Render eight-way character animation frames from sprite atlases in the Client.
- [x] **Tests:** Cover chunk boundary transitions, negative coordinates, and load/save failure behavior.
- [x] **Tests:** Cover collision resolution.
- [x] **Tests:** Cover eight-way facing, idle facing preservation, clip transitions, frame looping, and invalid clip data.

### Phase 3: Real-Time Combat & Vampire Mechanics (Weeks 5–7)

- [x] Add data-only `HealthComponent`, `BloodPoolComponent`, and `PendingDamageComponent`.
- [x] Implement and test `DamageSystem` pending-damage consumption, health bounds, and overkill clamping.
- [x] Implement and test `BloodPoolSystem` elapsed-time decay, zero clamping, and invalid state handling.
- [x] Implement directional melee strike selection with faction/range/arc checks, buffered cooldown, and pending damage.
- [x] Wire mouse/gamepad primary attack into the client and display a training target's health bar.
- [x] Implement and test Mist Dash movement, cooldown, and invulnerability frames; wire Space/gamepad A in the client.
- [x] Add timed melee wind-up/active/recovery phases, apply the strike once during activation, and render slash feedback.
- [x] Implement `Feed` finisher on staggered enemies.
- [x] Implement basic Enemy AI (`Patrol` -> `Chase` -> `Attack` -> `Staggered`).
- [x] Implement Moon Phase cycle system affecting stats.
- [x] **Tests:** Cover damage application/overkill, blood decay, melee target selection/cooldown/phases, and dash movement/invulnerability.
- [x] **Tests:** Cover feeding recovery and AI state transitions.

### Phase 4: Custom ECS UI, RPG Stats & Quests (Weeks 8–10)

- [x] Build `UiWorld` with Panel, Text, Button, and Focus navigation (Gamepad + Mouse).
- [x] Implement HUD (Health orb, Blood orb, Moon phase indicator, Action bar).
- [x] Implement XP/level progression (`ExperienceSystem`) and attribute/power unlock application (`ProgressionSystem`).
- [x] Build Character Sheet (Attributes allocation) and Vampiric Power Tree UI (ECS menus toggled with C/K, focusable allocate/unlock actions).
- [ ] Implement `QuestSystem` (Kill, Fetch, Explore objectives) and JSON-driven NPC dialogue.
- [ ] **Tests:** Tests for XP leveling formulas, attribute modifiers, and skill prerequisites. Quest state machine tests still pending with quest implementation.

## 2. Testing & Quality Standards (`BloodPact.Core.Tests`)

- **Zero-Graphics Testability:** Because `BloodPact.Core` has zero dependency on MonoGame's `GraphicsDevice`, all ECS systems must be executed headlessly in `xUnit` tests by advancing `deltaTime` manually.
- **Test Naming Convention:** `MethodOrSystem_StateUnderTest_ExpectedBehavior` (e.g., `BloodDrainSystem_WhenBloodPoolReachesZero_AppliesBloodFrenzyDebuff`).
- **Determinism:** Use an injectable `IRandomProvider` (seeded RNG) in `BloodPact.Core` so combat crits, loot drops, and AI decisions are 100% deterministic and reproducible in unit tests.
- **Cross-Platform CI:** Configure GitHub Actions to build and run `dotnet test` on both `ubuntu-latest` and `windows-latest` on every commit.
