# TASK A5: Expanded Ashes of Vesper Data Pack (`BloodPact.Data` & `BloodPact.Core.Tests`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `.github/copilot-instructions.md` or unrelated `docs/*.md` files.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Data/Content/prologue/` (existing scenario/quest/dialogue files)
- `src/BloodPact.Data/Content/assets_manifest.json`
- `docs/CONTENT_PLAN.md`

## Requirements:
1. Author/update JSON files under `src/BloodPact.Data/Content/prologue/` implementing the full *Ashes of Vesper* pack from `docs/CONTENT_PLAN.md`:
   - `enemies.json`: `feral_ghoul` (HP 55, Dmg 7, Spd 2.6, Aggro 5, XP 25, `enemy_feral_ghoul`), `grave_hound` (HP 40, Dmg 8, Spd 4.2, Aggro 7, XP 30, `enemy_grave_hound`), `witch_hunter` (HP 100, Dmg 10, Spd 3.1, Aggro 6, XP 60, `enemy_witch_hunter`), `huntmaster_varr` (HP 220, Dmg 18, Spd 3.4, Aggro 8, XP 180, `enemy_huntmaster_varr`).
   - `npcs.json`: `elder_marek`, `sister_lyra`, `shrine_echo`.
   - `quests.json` & `dialogues.json`: implement the 6 quests (`awakening_thirst`, `cull_hunters`, `relic_of_red_moon`, `whispers_at_shrine`, `the_huntmaster`, `last_rites`) with prerequisite chaining and turn-in dialogue.
   - `spawns.json` (or `scenario.json`): populate Vesper Crossroads, Ruined Hunting Camp, Graveyard Hollow, Moon Shrine, and Chapel Ruins with enemies, NPCs, pickups (`item_moon_chalice`, `item_burial_token`, `item_blood_vial`), and props (`prop_gravestone`, `prop_brazier_lit`, `prop_blood_altar`, `prop_hunter_tent`, `prop_barricade`).
2. Add a cross-validation xUnit test in `tests/BloodPact.Core.Tests/PrologueContentIntegrityTests.cs` (`MethodOrSystem_StateUnderTest_ExpectedBehavior`) verifying that every `TextureKey` and `SfxKey` referenced in `prologue` JSONs exists in `assets_manifest.json` and all quest/dialogue IDs resolve.
3. Run `dotnet test BloodPact.sln --nologo -v q`.
