# World Expansion Plan — Larger Playable World

## Goal (Producer / Director)
Turn the current single-screen 32x32 prologue into a small but believable **multi-location gothic region** that is fun to traverse and supports RPG pacing (exploration, combat pockets, safe spots, quest routing).

**Target outcome (first playable expansion):** 1 connected region, 3-5 named locations, 2-3 interior/building spaces, 20-35 placed content entities (NPCs, enemies, pickups, props), and a 25-40 minute session with clear objectives.

**Design pillars**
- **Readable traversal:** paths/landmarks guide the player; no empty walking.
- **Encounter pacing:** alternate safe/social space -> light combat -> reward/lore -> harder combat.
- **One coherent night:** keep scope to one region with strong mood, not many disconnected maps.
- **Data-driven world:** locations/spawns/props authored in JSON; Core remains engine rules only.

## Current Constraints (Architect audit)
- Runtime map rendering is fixed to one 32x32 screen (`TopDownMapRenderer.MapSize = 32`, hardcoded tile painting by local coordinates).
- Gameplay position is clamped to 0..31 in `Game1.ClampToMapBounds()`.
- Chunk data/streaming primitives exist (`ChunkData`, `ChunkStreamingSystem`, `JsonChunkStore`) but are **not integrated** into rendering, collision, or gameplay spawning.
- Collision is entity-based (`CircleColliderComponent`/`AabbColliderComponent`) only; there is no tile-collision layer.
- Scenario bootstrap currently loads one scenario into one world (`ScenarioBootstrapper`), with no location/region transitions.
- Existing RPG systems (quests/dialogue/combat/feed/moon/XP) are ready to support a larger world if content and map plumbing are added.

## Proposed World Slice: "Vesper outskirts" (Region 1)

### World layout (3x2 chunks = 96x64 tiles, still small but explorable)
Use 6 authored chunks (32x32 each) as one continuous region. Keep chunk count modest to avoid camera/render refactors becoming risky.

| Chunk | Location | Mood / gameplay |
|---|---|---|
| (0,0) | **Vesper Crossroads** | Safe hub, Elder Marek, quest start/turn-in, path signposts |
| (-1,0) | **Hunter Camp** | Combat pocket, tents/barricades, chalice pickup |
| (0,1) | **Graveyard Hollow** | Feeding/tutorial combat, graves/crypt entrance |
| (1,0) | **Moon Shrine Grove** | Explore objective, ritual props, ambush |
| (1,-1) | **Chapel Ruins** | Boss approach + Huntmaster arena |
| (-1,1) | **Old Road / Ruined Mill** | Side quest route, optional loot, links graveyard/camp |

### Key locations & buildings (playable POIs)
- **Crossroads chapel shack (building shell):** interior-like fenced room/building footprint (AABB props/walls), NPC hub.
- **Hunter camp tents:** 2-3 tent props + barricades, chest/pickup spot.
- **Crypt ruin (building):** collapsed stone walls form a room with narrow entrance (combat choke point).
- **Shrine altar:** landmark with interactable NPC/lore and quest objective radius.
- **Chapel ruins nave:** semi-open building silhouette (pillars/walls) used as boss arena.
- **Ruined mill:** side-route landmark with pickup and patrol enemy.

### Environment dressing (same art pipeline, no new engine required)
- Props as ECS entities with position + collider (optional) + visual kind: gravestones, dead trees, fences, crates, tents, braziers, ruined walls, shrine stones.
- Ground variety through tile IDs in chunk data (dirt path, grass, stone floor, graveyard soil, blood-stained chapel stone).
- Lighting/mood via existing day-night tint hooks and moon phases; Blood Moon increases danger in chapel/graveyard.
- Ambient interaction text (simple dialogue/interact nodes) for shrine, graves, notice board.

## Content & Gameplay Plan (what makes it "more playable")

### Quest routing across locations
- Reuse and expand existing Ashes of Vesper chain so objectives move the player through the region:
  1. Crossroads (start) -> Graveyard (first ghoul/feed)
  2. Camp (hunters + chalice fetch)
  3. Shrine (explore/lore)
  4. Chapel ruins (Huntmaster boss)
  5. Side route: Ruined mill/grave token (optional)
- Add explicit objective hints with location names ("Go to Hunter Camp (west)").

### Encounter design
- **Safe pocket:** Crossroads (no enemy spawns, healer/lore NPC later).
- **Combat pockets:** camp (2-3 hunters), graveyard (ghouls+hounds), chapel (elite).
- **Density rule:** 2-4 enemies per pocket, visible spacing, max ~6 active hostiles near player.
- **Recovery spots:** blood vial pickup or post-fight reward near each pocket.

### NPCs and RPG feel
- Add 2 NPCs (total 5): camp survivor/prisoner and chapel ghost/monk echo.
- Each major location gets: one landmark, one gameplay reason to visit, one short lore line.

## Technical Implementation Plan (small, safe slices)

### Slice W1 — World data model foundation (Core/Data, no behavior break)
**Goal:** represent a multi-chunk world in data.
- Add `WorldMapDefinition`/DTOs in `BloodPact.Core.Content` (or `World` namespace) for:
  - world id/name, tile size, chunk size
  - list of chunk files/inline chunks
  - spawn point (world coordinates)
  - optional named locations/POIs (id, name, bounds/center, discovery radius)
- Extend scenario format to reference a world (`worldId` or embedded world) while keeping current single-scenario fallback working.
- Add JSON loader + validation (duplicate chunk coords, invalid tile IDs/length, out-of-bounds spawn).
- **Tests:** loader accepts valid 2x2 world, rejects bad chunk lengths/duplicate coords/invalid spawn.

### Slice W2 — Runtime chunked map rendering (Client)
**Goal:** render more than 32x32.
- Refactor `TopDownMapRenderer` to draw from active chunk tile data instead of a hardcoded 32x32 local pattern.
- Add a world render source: preloaded `IReadOnlyDictionary<ChunkCoordinate, ChunkData>` (simple first) or `ChunkStreamingSystem` integration.
- Remove/replace fixed `MapSize` assumptions in renderer; keep draw culling to camera viewport.
- Make camera/world bounds dynamic from world dimensions (replace `ClampToMapBounds` 0..31 constants in `Game1`).
- **Tests:** Core tests for world-bounds/clamp helper; renderer remains client-only (manual smoke test).

### Slice W3 — Tile collision / walkability (Core)
**Goal:** buildings/walls/obstacles feel real without hand-placing dozens of AABBs.
- Add tile metadata (solid/blocked) for tile IDs (data-driven table in Core/Data).
- Implement tile collision resolver in Core (`TileCollisionSystem` or movement integration helper) for circle/point entities against blocked tiles.
- Keep entity AABB collisions for props; tile collision handles structural walls/buildings.
- **Tests:** blocked tile blocks movement, sliding along wall works, chunk boundary collision works, negative coordinates handled.

### Slice W4 — World content authoring format (Data)
**Goal:** place locations/props/NPCs/enemies in world coordinates.
- Extend scenario schema with `props`/`decorations` and optional `locationId`.
- Add `PropDefinition` (id, kind, position, collider size optional, blocks movement/visual layer tag).
- Author `Content/prologue/world/` chunk JSON files (6 chunks) and update `scenario.json` to use world coordinates.
- Update bootstrapper to spawn props and validate references.
- **Tests:** prop loader validation, scenario references existing world/chunks/locations, spawn points inside bounds.

### Slice W5 — Streaming & session integration (Client/Core integration)
**Goal:** support larger maps safely.
- Integrate `ChunkStreamingSystem` in client gameplay update (async preload around player chunk).
- For first region, preload all 6 chunks on session start to avoid pop-in complexity; keep streaming API for future larger regions.
- Ensure quest/pickup/NPC/enemy entities remain world-coordinate correct (no local 32x32 assumptions).
- **Tests:** streaming system already covered; add integration-style Core test for coordinate->chunk mapping across region bounds.

### Slice W6 — Playability pass (content)
**Goal:** make the region feel alive.
- Place POIs and traversal paths; add signpost text ("Camp <-", "Shrine ->").
- Tune enemy counts/speeds and add 1-2 blood vials (if consumable not ready, use feed opportunities + pickup XP/quest items).
- Add objective/location names in quest descriptions/dialogue.
- Add one simple "enter/inspect building" interaction (dialogue trigger near doorway/interior marker).
- **Manual acceptance:** complete full quest chain in one run without confusion.

## Data / File layout (proposed)
- `src/BloodPact.Data/Content/prologue/scenario.json` (existing, extended)
- `src/BloodPact.Data/Content/prologue/worlds/vesper_outskirts.world.json`
- `src/BloodPact.Data/Content/prologue/worlds/vesper_outskirts/chunk_0_0.json` ... `chunk_1_-1.json`
- (Optional) split content into `quests.json`, `dialogues.json`, `spawns.json` once scenario grows

## Acceptance criteria (Producer)
- Player can move across a world larger than 32x32 (at least 3x2 chunks) with camera and bounds working.
- At least 5 named locations are discoverable and used by quests/dialogue.
- At least 2 building/ruin interiors or building footprints affect movement/cover.
- Quests route the player through at least 4 locations.
- Combat is spaced into readable encounters (no single spawn pile).
- New world content is data-authored and validated by tests.
- `dotnet test` remains green; no MonoGame references added to `BloodPact.Core`.

## Risks / mitigations
- **Risk:** Renderer currently assumes one 32x32 map.  
  **Mitigation:** do W2 as isolated refactor with dynamic bounds/culling before adding content.
- **Risk:** No tile collision means buildings are expensive to hand-author.  
  **Mitigation:** add tile walkability in W3; keep props for detail only.
- **Risk:** Async streaming can pop/load during play.  
  **Mitigation:** preload region on session start (W5), keep streaming for later expansion.
- **Risk:** Scope creep into full interiors/save system.  
  **Mitigation:** use building footprints/interior-like rooms in same map; defer true map transitions to next milestone.

## Suggested implementation order (commits later, when implementing)
1. `Add world map data model and loader for chunked regions`
2. `Render chunked prologue world with dynamic camera bounds`
3. `Add tile walkability collision for world structures`
4. `Author Vesper outskirts region content and props`
5. `Tune encounters and quest routing across locations`

## Definition of done for this planning task
- This plan is written to `docs/WORLD_EXPANSION_PLAN.md`.
- No code/content implementation changes are included in this task.
- No commit is created.
