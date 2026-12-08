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
- [x] Implement `QuestSystem` (Kill, Fetch, Explore objectives) and JSON-driven NPC dialogue.
- [x] **Tests:** Tests for XP leveling formulas, attribute modifiers, and skill prerequisites. Quest state machine and dialogue/JSON loader tests covered.

### Phase 5: Main Menu, Pause & Settings (Next)

**Goal:** Add a clean app-flow layer (main menu / playing / paused) and persistent settings, using existing ECS UI/input patterns and keeping `BloodPact.Core` free of MonoGame dependencies.

- [ ] **Core flow/state (testable):** Add a pure Core game-flow model (e.g. `GameFlowState`: `MainMenu`, `Playing`, `Paused`) and a menu-screen state machine (Main Menu / Pause Menu / Options, with “return target” so Options works from both main menu and pause). Gameplay simulation runs only in `Playing`; UI/navigation still runs in all states.
- [ ] **Main menu (ECS UI):** Build a `UiWorld` main-menu screen with focusable actions: `New Game`, `Options`, `Exit Game`. Fully navigable by keyboard/gamepad (Up/Down/Confirm/Cancel) and mouse (hover/click), reusing `UiNavigationSystem`.
- [ ] **Pause menu (ECS UI):** Pressing `Pause` (`Esc`/Start) during gameplay opens pause menu and stops gameplay updates/systems; actions: `Resume`, `Options`, `Main Menu`, `Exit Game`. `Resume`/`Pause` toggles back to `Playing`; `Main Menu` ends the current session and returns to main menu (with safe world/session reset).
- [ ] **Options/settings model:** Add a Core `GameSettings` data model with validation/clamping and defaults:
  - *Audio:* master/music/sfx volume (0-100), mute toggles.
  - *Video/Graphics:* resolution/window size preset, fullscreen, vsync, UI/camera scale or zoom default (only options the client can apply).
  - *Controls:* show current bindings; provide configurable control settings through an input-mapping abstraction (at minimum invert/look sensitivity or equivalent supported settings, with architecture ready for full rebinding).
- [ ] **Settings persistence & application:** Define `ISettingsStore` in Core; implement JSON load/save in Client/Data layer. Client applies settings on startup and when changed (GraphicsDeviceManager/fullscreen/vsync/resolution; audio mixer values; input mapping). Handle missing/invalid settings by falling back to validated defaults.
- [ ] **Session lifecycle:** Implement clean `New Game` / `Return to Main Menu` session reset (recreate or fully reset gameplay world/entities and transient UI state) without leaking entities or stale input state.
- [ ] **Tests (xUnit, headless):** Game-flow transitions (main menu -> new game -> pause -> resume/main menu/exit), options-return target behavior, settings validation/clamping/default fallback, and settings JSON round-trip/store error handling. Client-only apply behavior remains thin and behind Core interfaces.

## 2. Testing & Quality Standards (`BloodPact.Core.Tests`)

- **Zero-Graphics Testability:** Because `BloodPact.Core` has zero dependency on MonoGame's `GraphicsDevice`, all ECS systems must be executed headlessly in `xUnit` tests by advancing `deltaTime` manually.
- **Test Naming Convention:** `MethodOrSystem_StateUnderTest_ExpectedBehavior` (e.g., `BloodDrainSystem_WhenBloodPoolReachesZero_AppliesBloodFrenzyDebuff`).
- **Determinism:** Use an injectable `IRandomProvider` (seeded RNG) in `BloodPact.Core` so combat crits, loot drops, and AI decisions are 100% deterministic and reproducible in unit tests.
- **Cross-Platform CI:** Configure GitHub Actions to build and run `dotnet test` on both `ubuntu-latest` and `windows-latest` on every commit.
