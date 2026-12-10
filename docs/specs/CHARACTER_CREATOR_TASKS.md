# Character Creator — OpenCode Task Specs

Follow `AGENTS.md` strictly: zero filler, structs-only components, cached queries, zero GC in Update/Draw, and xUnit tests using `MethodOrSystem_StateUnderTest_ExpectedBehavior`.

---

## TASK 1: Data Models & Config (`BloodPact.Data` & `BloodPact.Core`)
**Context files to read:** `src/BloodPact.Core/Ecs/Components/AttributesComponent.cs` (and existing JSON loader in `BloodPact.Data` or `BloodPact.Core`).
**Requirements:**
1. Create `src/BloodPact.Data/Schemas/character_creator.json` containing:
   - `BaseUnspentPoints`: `5`, `MaxStartingAttribute`: `10`.
   - `Bloodlines` (3 entries: `aristocrat`, `nightstalker`, `feral`) with `Id`, `NameKey`, `DescriptionKey`, `StartingPowerBranch` (`Crimson`, `Shadow`, `Beast`), `StartingPowerId`, `AttributeBonuses` (`Strength`, `Dexterity`, `Vitality`, `BloodPotency`, `Occultism`), and `PassiveModifierId`.
   - `DarkFlaws` (3 entries: `insatiable_thirst`, `lunar_curse`, `tainted_visage`) with `Id`, `NameKey`, `BonusPoints` (`2`), and `PenaltyModifierId`.
   - `AppearanceOptions`: arrays of uint RGBA hex colors for `SkinTones`, `HairColors`, `EyeColors`, `CloakColors`, and string keys for `HairStyleKeys` (e.g. `hair_none`, `hair_long`, `hair_hood`) and `CloakStyleKeys` (e.g. `cloak_tattered`, `cloak_noble`, `cloak_mantle`).
   - `RandomGothicNames`: array of 20 gothic vampire names (e.g., `Alaric`, `Carmilla`, `Vespera`, `Malakor`, `Seraphina`, `Draven`, `Morrigan`, `Lucian`, `Lilith`, `Kaelen`).
2. Create C# data records/classes and `System.Text.Json` loader with strict validation (reject negative caps, missing IDs, or empty color palettes).
3. Add xUnit tests in `tests/BloodPact.Core.Tests/CharacterCreationConfigTests.cs` verifying valid JSON loading and malformed JSON rejection.

---

## TASK 2: Core ECS Components & Character Creation System (`BloodPact.Core`)
**Context files to read:** `src/BloodPact.Core/Ecs/Components/AttributesComponent.cs`, `src/BloodPact.Core/Ecs/Components/BloodPoolComponent.cs`, `src/BloodPact.Core/Ecs/Components/SpriteComponent.cs`.
**Requirements:**
1. Create plain `struct` components in `src/BloodPact.Core/Ecs/Components/` (ZERO methods, ZERO MonoGame types):
   - `CharacterIdentityComponent`: `string Name`, `int BloodlineIndex`, `int FlawIndex` (use `-1` for None).
   - `CharacterAppearanceComponent`: `int SkinColorIndex`, `int HairStyleIndex`, `int HairColorIndex`, `int EyeColorIndex`, `int CloakStyleIndex`, `int CloakColorIndex`.
   - `CharacterBuilderStateComponent`: `int UnspentPoints`, `int BaseStrength`, `int BaseDexterity`, `int BaseVitality`, `int BaseBloodPotency`, `int BaseOccultism`, `int ActiveTabIndex`, `bool IsNameValid`.
2. Create `src/BloodPact.Core/Ecs/Systems/CharacterCreationSystem.cs`:
   - Methods to cycle Bloodline, cycle Dark Flaw (recalculating `UnspentPoints` and clamping allocated stats if a flaw is removed), allocate/deallocate attribute points within `[1..MaxStartingAttribute]`, cycle appearance indices (wrapping modulo length), randomize full appearance/name, and validate `Name` (2–18 chars, trimmed, alphanumeric/spaces/apostrophe).
   - `ApplyToPlayerEntity(World gameplayWorld, Entity playerEntity, in CharacterBuilderStateComponent builder, in CharacterIdentityComponent identity, in CharacterAppearanceComponent appearance)` to populate final `AttributesComponent`, `BloodPoolComponent` (adjusted by `BloodPotency` and flaw), starting power unlock, `CharacterIdentityComponent`, and `CharacterAppearanceComponent`.
3. Add comprehensive xUnit tests in `tests/BloodPact.Core.Tests/CharacterCreationSystemTests.cs`.

---

## TASK 3: GameFlowStateMachine & ECS UI Screen (`BloodPact.Core` & `BloodPact.Client`)
**Context files to read:** `src/BloodPact.Core/State/GameFlowStateMachine.cs`, `src/BloodPact.Core/Input/InputFrame.cs`, `src/BloodPact.Client/Input/MonoGameInputService.cs`, `src/BloodPact.Core/Ui/ProgressionMenuBuilder.cs`, `src/BloodPact.Core/Ecs/Systems/UiNavigationSystem.cs`.
**Requirements:**
1. Extend `GameFlowStateMachine` with `CharacterCreator` state (`MainMenu` -> `New Game` transitions to `CharacterCreator`; `Confirm Pact` transitions to `Playing` with fresh session initialization; `Back` returns to `MainMenu` and clears builder state).
2. Extend `InputFrame` in `BloodPact.Core` with an optional text-input buffer/event (`char? TypedChar`, `bool BackspacePressed`) populated by `MonoGameInputService` (via `GameWindow.TextInput` event) so players can type custom names on keyboard without coupling Core to MonoGame.
3. Create `src/BloodPact.Core/Ui/CharacterCreatorUiBuilder.cs` using existing `UiTransformComponent`, `UiPanelComponent`, `UiTextComponent`, `UiButtonComponent`, and `UiFocusableComponent` (linked for full D-Pad/Arrow + Mouse navigation):
   - **Top Tabs:** `[1. Bloodline & Pact]`, `[2. Attributes]`, `[3. Appearance]`, `[4. Identity]`.
   - **Left/Center Panel:** Dynamic controls per tab (`[-]`/`[+]` buttons for attributes, `<` `>` cycle buttons for appearance/bloodline/flaw, `[Randomize Appearance]` button, and Name input box + `[Random Name]` button for gamepad convenience).
   - **Right Panel:** Preview anchor widget + Lore/Stat summary text + `[Begin Hunt]` (disabled when `!IsNameValid`) and `[Back]` buttons.
4. Create `src/BloodPact.Core/Ecs/Systems/CharacterCreatorUiSystem.cs` syncing `UiWorld` interactions with `CharacterCreationSystem` (zero per-frame heap allocations; reuse pre-allocated string/char buffers for dynamic UI labels).
5. Add headless xUnit tests in `tests/BloodPact.Core.Tests/CharacterCreatorFlowTests.cs` for `GameFlowStateMachine` transitions (`MainMenu` -> `CharacterCreator` -> `Playing`) and UI actions.

---

## TASK 4: Procedural Layer Spritesheets & Layered Renderer (`BloodPact.Client`)
**Context files to read:** `src/BloodPact.Client/Rendering/` (existing entity renderer & `UiRenderer`), `src/BloodPact.Core/Ecs/Components/AnimationComponent.cs`.
**Requirements:**
1. Create `src/BloodPact.Client/Rendering/ProceduralCharacterTextures.cs` (executed once at startup/content load, disposed cleanly on exit):
   - Generate crisp 16x16 pixel-art `Texture2D` spritesheets (white/grayscale base pixels ready for `Color` tinting) arranged by `[8 Directions x Animation Frames]`:
     - `BodySheet`: Top-down gothic vampire silhouette (head, shoulders, subtle idle breathing bob / walk stride).
     - `EyesSheet`: 2px glowing vampire eyes positioned accurately per facing direction (hidden when facing North).
     - `HairSheets`: Distinct procedural pixel patterns per `HairStyleKey` (`hair_none`, `hair_long`, `hair_hood`).
     - `CloakSheets`: Distinct procedural pixel patterns per `CloakStyleKey` (`cloak_tattered`, `cloak_noble`, `cloak_mantle`) with subtle shading pixels.
2. Create `src/BloodPact.Client/Rendering/LayeredCharacterRenderer.cs` (zero allocations in `Draw()`):
   - Render layers in back-to-front order using `AnimationComponent` (direction & frame) and `CharacterAppearanceComponent` colors: `Body` -> `Eyes` -> `Hair` -> `Cloak` (adjusting draw order when facing North so cloak renders over back/hair cleanly).
   - Use `SamplerState.PointClamp` and deterministic `Depth = WorldY + LayerOffset` sub-offsets (`+0.0001f` per layer).
3. Hook `LayeredCharacterRenderer` into:
   - The Character Creator UI preview panel (rendered at 4x or 5x integer scale with looping idle animation and directional rotate `<` `>` buttons so the player can inspect all 8 directions).
   - Gameplay world rendering for any entity having `CharacterAppearanceComponent`.

---

## TASK 5: Save Persistence (`BloodPact.Core` & `BloodPact.Data`)
**Context files to read:** `src/BloodPact.Core/Persistence/` (or `JsonChunkStore` / save DTO files).
**Requirements:**
1. Extend player/world save DTO to persist `CharacterIdentityComponent` and `CharacterAppearanceComponent`.
2. Ensure loading a saved game restores the player's customized appearance, name, bloodline passive, and flaw modifiers.
3. Add xUnit round-trip serialization tests in `tests/BloodPact.Core.Tests/`.
