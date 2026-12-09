# Content Plan — Blood Pact (Prologue Slice)

## Vision (Producer / Director)

**Working title for the slice:** *Prologue: Ashes of Vesper* (15–25 min playable RPG vertical slice, one night).

**Player fantasy:** a newly risen vampire who must control thirst, bargain with remnants of humanity, and survive witch hunters under shifting moon phases.

**Content pillars**
- **Blood is survival:** every encounter pushes the Blood Pool/feeding loop (not just HP trading).
- **Gothic intimacy:** one dense, readable area with landmarks and named NPCs beats a big empty map.
- **Clear RPG progression:** quest chain + level-ups + 1–2 meaningful power unlocks in one session.
- **Data-driven content:** authors add quests/NPCs/enemies/spawns in JSON; gameplay code stays generic.

**Current baseline (what exists):** fixed 32x32 map, 1 player, 2 hunter enemies, 1 NPC, 2 quests, 1 dialogue (`src/BloodPact.Data/SampleContent.cs`), working combat/feed/AI/moon/XP/quest/dialogue systems. The gap is content volume + content pipeline (most spawns are hardcoded in `Game1`).

---

## 1) Content Pack to Generate (ready-to-author)

### Setting / map landmarks (same 32x32 map, authored POIs)
- **Vesper Crossroads** (spawn, safe-ish) — Elder Marek.
- **Ruined Hunting Camp** (west) — hunters, quest pickup.
- **Graveyard Hollow** (south) — ghouls/hounds, feeding tutorial space.
- **Moon Shrine** (east) — explore objective, ritual landmark.
- **Chapel Ruins** (north) — elite Huntmaster encounter (Blood Moon flavor).

### Cast (NPCs)
| Id | Name | Role | Placement |
|---|---|---|---|
| `elder_marek` | Elder Marek | Main quest giver, pact/lore | Crossroads |
| `sister_lyra` | Sister Lyra | Side quest, human perspective/suspicion tone | Camp edge |
| `shrine_echo` | Shrine Echo | Ambient lore / shrine interaction | Moon Shrine |

### Enemy roster (melee-only, uses existing AI/stats knobs)
| Archetype | Fantasy | HP | Dmg | Speed | Aggro | XP | Notes |
|---|---:|---:|---:|---:|---:|---:|---|
| `feral_ghoul` | starving undead | 55 | 7 | 2.6 | 5 | 25 | fodder, teaches feed |
| `grave_hound` | fast beast | 40 | 8 | 4.2 | 7 | 30 | pressure/dodge check |
| `witch_hunter` | armed villager | 100 | 10 | 3.1 | 6 | 60 | current baseline |
| `huntmaster_varr` | elite captain | 220 | 18 | 3.4 | 8 | 180 | boss; Blood Moon warning in dialogue |

*Moon Phase hook:* spawn 1–2 extra ghouls / buff Huntmaster when Blood Moon is active (uses existing moon modifiers; optional spawn rule in phase C2).

### Quest chain (main + side)
| QuestId | Type | Objective | Reward | Beat |
|---|---|---|---:|---:|---|
| `awakening_thirst` (main) | kill | Kill 1 `feral_ghoul` near graveyard | 40 XP | teaches combat + feeding |
| `cull_hunters` (main) | kill | Kill 3 `witch_hunter` | 120 XP | core combat loop |
| `relic_of_red_moon` (main) | fetch | Recover `moon_chalice` at ruined camp | 90 XP | exploration + pickup |
| `whispers_at_shrine` (main) | explore | Reach Moon Shrine (`24,16`, r=2.5) | 80 XP | world landmark |
| `the_huntmaster` (main) | kill | Slay `huntmaster_varr` | 220 XP + power point | climax |
| `last_rites` (side) | fetch/explore | Bring `burial_token` to grave marker | 60 XP | lore/choice flavor |

### Items/pickups (content-first, minimal mechanics)
- `moon_chalice` (quest item, pickup)
- `burial_token` (quest item, pickup)
- `blood_vial` (consumable pickup, +25 Blood) — *requires small item-use hook; can be phase C2 if needed*
- Props (non-interactive ECS entities): shrine, gravestones, campfire ruins, barricades

### Dialogue (draft tone / generated text)
**Elder Marek (`elder_marek_intro`, grants `awakening_thirst`)**
1. “You wake with ash in your lungs and a covenant in your blood.”
2. “Thirst is not a curse, fledgling. It is the chain that keeps you alive.”
3. “A ghoul crawls from the graveyard. Feed, and remember your name.”

**Elder Marek (`elder_marek_hunters`, grants `cull_hunters`, requires awakening complete)**
1. “Witch hunters smelled the pact. They carry silver and scripture.”
2. “Cull them before Vesper learns what you are.”

**Sister Lyra (`lyra_side`, grants `last_rites`)**
1. “I should run from you… but my brother didn’t get a burial.”
2. “Bring his token from the camp. I’ll pray you stay human a little longer.”

**Shrine Echo (`shrine_echo`, grants/turn-in context for shrine/huntmaster)**
1. “The moon remembers every oath written in blood.”
2. “When the moon turns red, even hunters become prey.”

(Director note: keep lines short for current dialogue UI; 2–4 lines per node.)

---

## 2) Technical / Architecture Plan (Architect)

### Principles
- `BloodPact.Core`: definitions, validation, deterministic systems/state only (no MonoGame).
- `BloodPact.Data`: JSON content files + file stores/loaders.
- `BloodPact.Client`: composition/factory/render/input only; no gameplay rules hardcoded per quest.
- Every new loader/system gets xUnit tests (`Method_State_Expected`), deterministic.

### Phase C0 — Content pipeline foundation (enables all content)
1. **Move content to files** under `src/BloodPact.Data/Content/prologue/`:
   - `quests.json`, `dialogues.json`, `npcs.json`, `enemies.json`, `pickups.json`, `spawns.json` (or one `scenario.json`).
2. **Add Core definition models + JSON loaders/validators** (like existing quest/dialogue loaders):
   - `EnemyArchetypeDefinition` (stats/AI/attack/collider/visual key)
   - `NpcDefinition` (name, dialogueId, grantsQuestId, position, radius)
   - `PickupDefinition` (itemId, position, pickup type)
   - `SpawnDefinition` / `ScenarioDefinition` (player spawn, entity list, quest ids to load)
3. **Add Client content factory/bootstrapper**:
   - `GameplaySessionFactory.Create(ScenarioDefinition, ...)` builds entities from definitions (replaces hardcoded `CreateEnemy/CreateNpc/CreateQuests` in `Game1`).
4. **Keep backward-safe fallback**: missing/invalid content -> fail fast in dev logs or load minimal default; tests cover invalid schema.
5. **Tests:** loader round-trip/validation, duplicate IDs, missing references (dialogue grants unknown quest, spawn uses unknown archetype).

### Phase C1 — RPG quest flow (small system extension)
Current limitation: quest activation/turn-in/chaining is minimal.
1. Extend `QuestDefinition/QuestComponent` (data-only) with optional: `PrerequisiteQuestId`, `AutoActivate`, `GiverNpcId` (string IDs).
2. Extend `DialogueDefinition` with optional `GrantQuestIds[]` / `RequiredCompletedQuestId` / `NextDialogueId` (minimal conditional graph).
3. Update `QuestSystem`/`DialogueSystem` for:
   - activate next quest when prerequisite completes (or on dialogue)
   - mark turned-in on dialogue when completed (supports quest-giver loop)
4. Add quest log display of description/state and “Return to …” hint (UI text only).
5. **Tests:** quest chain unlock, dialogue condition/grant, no double reward, turn-in idempotency.

### Phase C2 — Content generation pass (actual RPG feel)
1. Author the *Ashes of Vesper* pack (JSON) listed above.
2. Add 8–12 placed entities total (mix enemies/NPCs/pickups/props) + 5 quests.
3. Add encounter composition:
   - crossroads safe zone
   - camp cluster (2 hunters + chalice pickup)
   - graveyard (3 ghouls + 1 hound)
   - shrine approach (1 hunter patrol)
   - chapel boss (Huntmaster)
4. Balance pass: ensure player can hit level 2 and unlock 1 power within the slice.
5. Add “objective prompt” HUD text (current objective / nearest quest hint) using existing UI system.
6. **Tests:** scenario JSON loads; required IDs resolve; spawn counts/archetypes valid.

### Phase C3 — Feel/content depth (next)
1. Simple inventory/consumable system for `blood_vial` (data-driven effect: restore blood/HP).
2. Reward variety: power-point reward, attribute point reward, unlock dialogue.
3. Ambient NPC barks / interact text for props.
4. Save/load (`IProfileStore`) for quest state + player stats + settings (separate file).
5. More authored chunks/region transition once second map is needed.

### Phase C4 — Production/content scaling
1. Content validation CLI/test (`dotnet test` includes content validation test over all JSON).
2. Localization-ready string keys (optional).
3. Encounter tables by moon phase.
4. Audio cues (feed, quest complete, shrine) per audio pipeline doc.

---

## 3) Implementation order (small, safe PR slices)

1. **Slice A (foundation):** extract current sample content into JSON files + loaders/factory; no gameplay change.  
2. **Slice B (RPG flow):** quest prerequisite/turn-in + conditional dialogue; tests.  
3. **Slice C (content):** add Ashes of Vesper scenario pack (NPCs, 5 quests, pickups, 4 enemy archetypes).  
4. **Slice D (polish):** objective HUD prompt, balance numbers, spawn/landmark props.

Each slice: update `docs/ARCHITECTURE.md` and `docs/ROADMAP_AND_TESTING.md`, add xUnit tests.

## 4) Acceptance criteria (Producer)

- New game starts with named NPC, visible objective, and no “placeholder-only” feel.
- Player can complete a 3+ step quest chain without debug tools.
- At least 3 enemy archetypes behave differently (speed/damage/HP/aggro).
- At least 1 fetch + 1 explore + kill quests are completable.
- Player reaches at least one level-up/power choice in-session.
- All content is data-authored (JSON) and validated by tests; `dotnet test` green.

## 5) Risks / notes
- **No ranged combat yet:** vary melee archetypes (speed, windup, aggro) and encounter spacing.
- **Fixed 32x32 map:** use strong POI placement and density; don’t over-spawn.
- **No save system yet:** keep slice completable in one run.
- **Asset gap:** procedural sprites are fine for now; prioritize readable names, quest text, and encounter design.
