# TASK A11: 32x48 Proportional Human/Vampire Anatomy, Pixel-Art AA & Expanded Character Customization (`BloodPact.Core`, `BloodPact.Data`, `BloodPact.Client`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Core Decoupling:** Plain `struct` components ONLY in `BloodPact.Core` (zero methods, zero MonoGame types).
- **Zero GC Pressure:** No heap allocations inside `Update()` or `Draw()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Data/Schemas/character_creator.json`
- `src/BloodPact.Core/Ecs/Components/CharacterIdentityComponent.cs`
- `src/BloodPact.Core/Ecs/Systems/CharacterCreationSystem.cs`
- `src/BloodPact.Core/Ecs/Systems/CharacterCreatorUiBuilder.cs`
- `src/BloodPact.Core/Ecs/Systems/CharacterCreatorUiSystem.cs`
- `src/BloodPact.Client/Rendering/ProceduralCharacterTextures.cs`
- `src/BloodPact.Client/Rendering/LayeredCharacterRenderer.cs`
- `src/BloodPact.Client/Rendering/GothicPalette.cs`

## Requirements:
1. **Expand Character Customization Options (`BloodPact.Data` & `BloodPact.Core`):**
   - Extend `CharacterIdentityComponent` (plain `struct`) with `byte OutfitIndex`, `byte FacialDetailIndex`, and `byte AccessoryIndex` (alongside `Gender`, `SkinToneIndex`, `HairStyleIndex`, `HairColorIndex`, `CloakColorIndex`, `EyeColorIndex`).
   - Update `src/BloodPact.Data/Schemas/character_creator.json` to define rich, aesthetic customization lists:
     - **8 Hair Styles:** `slicked_noble`, `swept_fringe`, `long_flowing`, `high_ponytail`, `braided_crown`, `tousled_short`, `side_parted`, `gothic_bob`.
     - **6 Outfit Styles:** `aristocrat_coat`, `shadow_tunic`, `gothic_bodice_vest`, `high_collar_cape`, `hunter_attire`, `covenant_robes`.
     - **6 Facial Details:** `clean`, `subtle_fangs`, `noble_goatee`, `trimmed_beard`, `aristocrat_eyeshadow`, `cheek_scar`.
     - **6 Accessories:** `none`, `silver_circlet`, `crimson_cravat`, `ruby_amulet`, `inquisitor_hat`, `shadow_hood`.
   - Update `CharacterCreationSystem`, `CharacterCreatorUiBuilder` (Appearance tab), `CharacterCreatorUiSystem`, and save serialization so all new appearance selectors cycle cleanly, randomize harmoniously per gender, and persist across saves.
2. **Upgrade Character Spritesheets to 32x48 Human/Vampire Anatomy with Manual Pixel-Art Anti-Aliasing (`BloodPact.Client`):**
   - Refactor `ProceduralCharacterTextures.cs` from boxy blocks to **32x48** proportional 3-heads-tall pixel art with `#100C18` selective outlines (`sel-out`) and a dedicated `ApplyPixelArtAntiAliasing` pass (startup-only):
     - **Manual Pixel-Art AA (Sel-Out & Stair-Step Smoothing):** Keep `SamplerState.PointClamp` for crisp pixels, and implement a deterministic startup-only `ApplyPixelArtAntiAliasing` helper that softens diagonal `1px` stair-steps along curved edges (jawline, hair arcs, shoulders, cloak folds) by placing `50%` blended intermediate/sel-out pixels between the inner fill color and the `#100C18` outline (never blurring interior facial features like eyes).
     - **Head & Face (`10x11` rounded oval):** Tapered jawline/chin, distinct 2px neck with shadow, subtle nose bridge pixel, natural mouth line (1–2px soft rose/shadow, never a gaping monster block), expressive `2x2` eyes with dark upper lash/brow line and a `1px` white specular catchlight (`#FFFFFF`) so characters look human and noble.
     - **Distinct Male vs. Female Proportions:**
       - **Male:** Broad tapered shoulders (`14px` across), defined chest/waist V-taper (`10px` waist), long tailored trousers and knee-high gothic boots (`12px` leg height).
       - **Female:** Graceful narrower shoulders (`11px`), sculpted waist (`7–8px`), flared hips/tailored gothic skirt or fitted riding trousers (`11px`), and slender boots.
     - **Voluminous Layered Hair (`32x48`):** Draw hair extending naturally *outside* the skull silhouette—front bangs/fringe framing the forehead, sideburns/face-framing locks, and back hair layers rendered *behind* the torso for `long_flowing`, `high_ponytail`, and `braided_crown`.
     - **Detailed Outfits & Accessories (`32x48`):** Render distinct lapels, buttoned waistcoats, laced bodices, gold belt buckles (`#E8AD48`), draped shoulder capes, silver circlets, crimson cravats, and wide-brimmed hats.
3. **Humanize NPCs & Humanoid Enemies (`BloodPact.Client` & `BloodPact.Data`):**
   - Update `LayeredCharacterRenderer` and NPC/humanoid enemy spawning so named NPCs (`elder_marek` with `trimmed_beard` + `bone_white` hair + `covenant_robes`, `sister_lyra` with `Female` silhouette + `braided_crown` + `silver_circlet`) and humanoid enemies (`witch_hunter`, `huntmaster_varr`) render using the proportional `32x48` human layer system instead of blocky monster sprites.
4. **Fix Character Creator Preview Header Layout (`BloodPact.Core` / `BloodPact.Client`):**
   - Adjust the `CHARACTER PREVIEW` label Y-offset inside `CharacterCreatorUiBuilder` (or `CharacterCreatorRenderer`) so the title sits cleanly inside the top border of the preview box with `8px` padding and renders the `32x48` character centered at `3x` scale (`96x144` px).
5. **Tests & Verification:**
   - Update/add xUnit tests in `tests/BloodPact.Core.Tests/CharacterGenderTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) verifying cycling and save/load persistence for `OutfitIndex`, `FacialDetailIndex`, and `AccessoryIndex`.
   - Run `dotnet build BloodPact.sln --nologo -v q` and `dotnet test BloodPact.sln --nologo -v q`.
