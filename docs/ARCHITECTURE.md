# Technical Architecture Document (TDD) — Blood Pact

## 1. Solution Structure

```text
BloodPact.sln
├── src/
│   ├── BloodPact.Core/           # Pure C# gameplay logic, ECS components/systems, math, data models (NO Graphics dependencies)
│   ├── BloodPact.Client/         # MonoGame DesktopGL entry point, rendering, audio, input, asset loading
│   └── BloodPact.Data/           # JSON schemas, localization, quest definitions, entity templates
└── tests/
    └── BloodPact.Core.Tests/     # xUnit unit & integration tests for all ECS systems and math
```

## 2. ECS Architecture (`BloodPact.Core`)

- **World Management:** `GameplayWorld` owns and disposes an Arch world; the ECS UI will use a separate world when introduced.
- **Initial Spatial Components:** `PositionComponent` and `VelocityComponent` store `System.Numerics.Vector2` data only. Systems such as `MovementSystem` contain the update logic.
- **Core Component Categories:**
  - *Spatial:* `PositionComponent` (world coordinates), `VelocityComponent`, `AabbColliderComponent` (half-extents), and `CircleColliderComponent` (radius).
  - *Visual:* `SpriteComponent` (TextureKey, SourceRect, Origin, LayerOffset), `AnimationComponent` (state, screen-facing direction, frame index, timer), and `AnimationClipComponent` (idle/walk frame counts and frame duration).
  - *Stats & RPG:* `AttributesComponent` (Strength, Dexterity, Vitality, BloodPotency, Occultism), `HealthComponent`, `BloodPoolComponent` (Current, Max, DecayRate), `BloodFrenzyComponent`, `ExperienceComponent`.
  - *Combat & AI:* `PendingDamageComponent`, `MeleeAttackComponent`, `MeleeAttackRequestComponent`, `DashComponent`, `InvulnerabilityComponent`, `StaggerComponent`, `FeedComponent`, `FeedRequestComponent`, `FactionComponent`, `CombatStatsComponent`, `AttackCooldownComponent`, `AiStateComponent` (Idle, Patrol, Chase, Attack, Staggered, Flee).
  - *World & Quests:* `MoonCycleComponent`, `ChunkMemberComponent`, `InteractableComponent`, `QuestComponent`, `QuestKillTargetComponent`, `QuestItemPickupComponent`, `NpcDialogueComponent`, `DialogueSessionComponent`.
- **Collision:** `CollisionSystem` snapshots AABB obstacles and resolves moving circle colliders axis by axis, preventing penetration while allowing sliding along surfaces.
- **Animation:** `AnimationSystem` maps top-down world velocity directly to one of eight screen-facing directions, preserves facing while idle, resets frames on state/direction changes, and advances looping idle/walk clips.
- **Damage:** `DamageSystem` validates health and pending damage, subtracts damage without allowing negative health, then consumes the pending amount.
- **Blood Pool & Frenzy:** `BloodPoolSystem` drains the configured resource amount per second and clamps it at zero. `BloodFrenzySystem` activates when the blood pool hits zero, draining health down to a configured minimum while boosting melee damage via `MeleeAttackSystem`.
- **Melee Combat:** `MeleeAttackSystem` sequences wind-up, active, and recovery phases; buffers requests during cooldown; applies Moon Phase and Blood Frenzy damage multipliers; and queues one hit for living opposing-faction entities within the active directional arc and range. The Client renders a brief pixel slash during the active phase.
- **Mist Dash:** `DashSystem` performs a timed directional burst, tracks cooldown and invulnerability duration, and lets `DamageSystem` consume hits received during invulnerability without reducing health.
- **Stagger & Feed Finisher:** `StaggerSystem` triggers a timed stagger window when an enemy's health drops to its configured threshold fraction. `FeedSystem` lets a vampire feed on the nearest in-range staggered enemy, executing the target, restoring Blood Pool and Health, granting invulnerability frames, and clearing Blood Frenzy.
- **Enemy AI:** `EnemyAiSystem` drives `Patrol`, `Chase`, `Attack`, and `Staggered` state transitions using aggro, leash, and attack ranges, issuing directional `MeleeAttackRequestComponent` attacks and pausing movement/attacks while staggered.
- **Moon Cycle:** `MoonCycleSystem` advances `MoonCycleComponent` through `NewMoon`, `Waxing`, `BloodMoon`, and `Waning`, providing deterministic multipliers for enemy damage, speed, aggro range, Blood Magic potency, XP gain, and loot rarity.
- **Quests & Dialogue:** `QuestSystem` advances JSON-defined `QuestComponent` objectives (Kill/Fetch/Explore), grants XP once on completion, and marks quests turned in. `DialogueSystem` runs a data-driven NPC dialogue session (`DialogueSessionComponent`) near `NpcDialogueComponent` entities and can activate a quest when dialogue completes. Client pauses gameplay during active dialogue and uses `QuestDialogueUiSystem` for quest log/dialogue panels.

## 3. Orthographic Top-Down Rendering (`BloodPact.Client`)

- **Projection Type:** Orthographic top-down 2D; world X/Y map directly to screen right/down. No isometric projection or Z-axis height physics.
- **Pixel Art:** Source tiles use a consistent `16x16` pixel grid and are rendered with point sampling at integer scale. Character sprites follow the same pixel density.
- **Coordinate Spaces:**
  - **World Space (Cartesian 2D):** All physics, movement, distances, and hitboxes operate in standard 2D top-down Cartesian coordinates (`X, Y`). This keeps collision detection and AI pathfinding fast and simple.
  - **Screen Space:** `TopDownMath` scales world tile coordinates by the square tile dimensions: `ScreenX = WorldX * TileWidth`, `ScreenY = WorldY * TileHeight`.
- **Depth Sorting (Painter's Algorithm):**
  - Overlapping entities and props are sorted by their screen-row position: `Depth = WorldY + LayerOffset`.
  - Rendered using `SpriteBatch` with `SpriteSortMode.Deferred` after sorting a lightweight render-proxy list (zero allocations per frame via reusable buffers).

## 4. Seamless World Streaming (Chunk System)

- **Chunk Grid:** The world is divided into fixed-size chunks (e.g., `32x32` tiles per chunk).
- **Chunk Data:** `ChunkData` stores chunk coordinates and 1,024 row-major tile IDs. `ChunkJsonSerializer` uses `System.Text.Json` and rejects malformed tile counts or negative IDs.
- **Active Radius:** A `3x3` grid of chunks around the player's current chunk is kept active in memory.
- **Async Loading/Unloading:** `ChunkStreamingSystem` loads newly required chunks concurrently through `IChunkStore`. It loads first and saves departing chunks before changing the active set, retaining the current set if a load or save fails.
- **Persistence:** `JsonChunkStore` stores files as `chunk_X_Y.json`. The initial `ChunkData` contract persists row-major tile IDs; entity and loot state persistence will extend this contract later.

## 5. Custom ECS-Driven UI System

- **Unified Architecture:** UI elements are ECS entities within a dedicated `UiWorld`.
- **UI Components:** `UiTransformComponent` (Anchor, Offset, Size, ComputedBounds, ZOrder, IsVisible), `UiPanelComponent`, `UiTextComponent`, `UiButtonComponent`, `UiBarComponent` (meters and circular orbs), `UiFocusableComponent` (up/down/left/right neighbor links for seamless Gamepad/Keyboard navigation), and `UiHudElementComponent`.
- **UI Systems & HUD:** `UiLayoutSystem` resolves anchored bounds against the active viewport, `UiNavigationSystem` coordinates pointer hover/click with Gamepad/Keyboard directional focus, and `HudSyncSystem` mirrors live player vitals, ability cooldowns, Blood Frenzy, and Moon Phase state into the HUD created by `HudBuilder`.
- **Progression UI:** `ProgressionMenuBuilder` creates ECS Character Sheet / Power Tree screens tagged with `UiScreenTagComponent`. `ProgressionMenuSystem` toggles them (C/K/Esc), syncs values from gameplay entities, and converts focused button clicks into `AttributeAllocationRequestComponent` / `PowerUnlockRequestComponent` requests. `ExperienceSystem` and `ProgressionSystem` (Core, headless-testable) grant XP on enemy death, level up, and apply attribute/power modifiers.
- **Client Rendering:** `UiRenderer` and `PixelBitmapFont` render sorted `UiWorld` entities in screen space without per-frame heap allocations.

## 6. Input Abstraction

- `BloodPact.Core.Input.IInputService` exposes the current `InputFrame` without depending on hardware or MonoGame.
- `BloodPact.Client.Input.MonoGameInputService` polls keyboard, mouse, and the selected gamepad once per update and produces semantic actions.
- `InputFrame` contains world movement axes, keyboard/gamepad aim direction, optional pointer screen coordinates, held actions, and actions newly pressed this frame.
- Keyboard and gamepad bindings follow the controls in the Game Design Document. Gameplay code consumes the input frame and never polls MonoGame devices directly.

## 7. App Flow & Settings (Phase 5)

- **App flow:** Core owns `GameFlowStateMachine` (`MainMenu`/`Playing`/`Paused`) and menu-screen state (`MainMenu`/`PauseMenu`/`Options`) with an options return target. Gameplay ECS systems update only while gameplay is active; UI layout/navigation/rendering remain active in all states.
- **Menus:** Main Menu and Pause Menu are ECS UI screens (separate from in-world HUD/quest/progression screens) with keyboard/gamepad/mouse navigation via existing `UiNavigationSystem` and `GameAction` semantics.
- **Options:** Core `GameSettings` (audio/video/controls) is validated/clamped in Core and serialized via Core JSON helpers. Client persists it through `ISettingsStore` (`JsonSettingsStore`) and applies settings to MonoGame (`GraphicsDeviceManager`, master volume) on startup/changes; Core has no MonoGame dependency.
- **Session reset:** New Game / Return to Main Menu recreates the gameplay world/session and clears transient gameplay/UI state, avoiding stale entities/input.
