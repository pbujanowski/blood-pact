# TASK A0: Character Gender, Distinct Male/Female Silhouettes & Pronouns (`BloodPact.Core`, `BloodPact.Data`, `BloodPact.Client`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Architecture:** Plain `struct` components ONLY in `BloodPact.Core` (zero methods, zero MonoGame types), zero heap allocations inside `Update()` or `Draw()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Core/Ecs/Components/CharacterIdentityComponent.cs` (or character creator components)
- `src/BloodPact.Core/Ecs/Systems/CharacterCreationSystem.cs`
- `src/BloodPact.Core/Ecs/Systems/CharacterCreatorUiSystem.cs`
- `src/BloodPact.Core/Ecs/Systems/DialogueSystem.cs`
- `src/BloodPact.Client/Rendering/ProceduralCharacterTextures.cs`
- `src/BloodPact.Client/Rendering/LayeredCharacterRenderer.cs`
- `src/BloodPact.Data/Schemas/character_creator.json`

## Requirements:
1. **Core Gender Enum & Identity Component (`BloodPact.Core`):**
   - Add `public enum CharacterGender : byte { Male = 0, Female = 1 }`.
   - Extend `CharacterIdentityComponent` (plain `struct`) with `CharacterGender Gender`.
   - Extend `character_creator.json` and its C# config model to split `RandomGothicNames` into `MaleNames` and `FemaleNames` (at least 12 gothic names per list).
2. **Character Creator Logic & UI (`BloodPact.Core`):**
   - Update `CharacterCreationSystem` with `ToggleGender(...)` / `SetGender(...)` and update `RandomizeName(...)` / `RandomizeAll(...)` to pick names matching the active `CharacterGender`.
   - Add a `< Gender: [Male / Female] >` selector row to `CharacterCreatorUiBuilder` (Identity tab) and wire it in `CharacterCreatorUiSystem` with full keyboard/gamepad focus links.
3. **Distinct Male vs. Female Pixel-Art Silhouettes & Layers (`BloodPact.Client`):**
   - Refactor `ProceduralCharacterTextures` so every character layer (`BodySheet`, `HairSheets`, `CloakSheets`, `EyesSheet`) generates distinct `16x16` 8-directional (`Idle` + `Walk`) spritesheets for `Male` and `Female`:
     - **Male Silhouette:** Broad square shoulders (8–10px torso width), straight waist/hips, sturdy stride animation, and masculine-tailored collar/cloak drape.
     - **Female Silhouette:** Narrower shoulders (6–7px upper torso), distinct pinched waist (`4–5px` midsection) with flared hip/skirt/coat hem (`7–8px` lower torso), subtle hip-sway walk cycle, and fitted gothic bodice/cloak neckline.
     - **Hair & Facial Alignment:** Adjust hair volume/length offsets per gender (e.g., sharper jawline framing for `Male`, softer framing and fuller back/side locks on `hair_long` for `Female`) while keeping `#141018` dark outlines and `45°` top-left lighting consistent.
   - Update `LayeredCharacterRenderer` to select the `Male` or `Female` spritesheet set from `CharacterIdentityComponent.Gender` (defaulting to `Male` if an entity lacks `CharacterIdentityComponent`) with zero heap allocations inside `Draw()`.
4. **Dynamic Dialogue Pronoun & Title Substitution (`BloodPact.Core` & `BloodPact.Data`):**
   - Create `DialogueTextFormatter` in `BloodPact.Core` (reusing a pre-allocated `StringBuilder` or `char[]` buffer so runtime dialogue rendering produces zero per-frame allocations) replacing tokens based on the player's `CharacterGender`:
     - `{Title}` -> `Lord` / `Lady`
     - `{title}` -> `lord` / `lady`
     - `{Subject}` -> `he` / `she`
     - `{Object}` -> `him` / `her`
     - `{Possessive}` -> `his` / `her`
   - Update existing dialogue lines in `src/BloodPact.Data/` (e.g., `SampleContent.cs` or `dialogues.json`) so NPCs address the player using `{Title}` / `{title}` and pronoun tokens.
5. **NPC & Humanoid Enemy Gender Diversity (`BloodPact.Core`, `BloodPact.Data`, `BloodPact.Client`):**
   - Add optional `Gender` field (`Male` / `Female`, or deterministic random if omitted) to NPC and humanoid enemy definitions/spawns.
   - Attach `CharacterIdentityComponent` to spawned NPCs and humanoid enemies (such as Witch Hunters) so female and male NPCs/enemies render with their respective `Male`/`Female` silhouettes in the game world.
6. **Persistence & Tests (`BloodPact.Core.Tests`):**
   - Update player save serialization to persist `CharacterGender`.
   - Add headless xUnit tests in `tests/BloodPact.Core.Tests/CharacterGenderTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) covering gender toggling, gender-specific random name selection, dialogue token replacement for `Male` and `Female`, and save/load round-trip.
   - Run `dotnet build BloodPact.sln --nologo -v q` and `dotnet test BloodPact.sln --nologo -v q`.
