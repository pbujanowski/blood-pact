# Game Design Document (GDD) — Blood Pact

## 1. High Concept

**Blood Pact** is a dark gothic, orthographic top-down 2D Action-RPG in pixel art. Play as a vampire bound by an ancient blood covenant, navigating a cursed, decadent world. Survival requires balancing your insatiable thirst for blood with the growing threat of witch hunters and nocturnal monstrosities.

## 2. Core Gameplay Loop

1. **Explore** interconnected dark gothic regions (ruined cathedrals, fog-shrouded villages, cursed forests) from an orthographic top-down view via seamless chunk streaming.
2. **Hunt & Combat** enemies in fast-paced real-time top-down combat using melee weapons, vampiric dashes, and blood magic.
3. **Feed** on weakened enemies or unsuspecting NPCs to replenish your Blood Pool and temporarily boost attributes.
4. **Progress** by completing story/side quests, gaining XP, leveling up core attributes, and unlocking nodes in the Vampiric Power Tree.

## 3. Vampire-Specific Mechanics

- **The Blood Pool (Core Resource):**
  - Acts as both **Mana** (fueling vampiric abilities) and **Sustenance**.
  - Slowly drains over time. If it hits `0%`, the player enters *Blood Frenzy* (increased melee damage, disabled health regeneration, gradual HP drain).
  - **Feeding Mechanic:** Enemies below `20%` HP become *Staggered*, allowing a lethal *Feed* finisher that restores Blood Pool, heals HP, and grants brief invulnerability frames.
- **Nocturnal Cycle (Moon Phases):**
  - Since **Blood Pact** takes place under eternal gothic night, time progresses through **Moon Phases** (New Moon, Waxing, Blood Moon, Waning) rather than lethal sunlight.
  - *Blood Moon:* Enemies are stronger and more aggressive, but XP gain, loot rarity, and Blood Magic potency increase significantly.
- **Vampiric Masquerade / Suspicion:**
  - Feeding openly or using overt powers near human settlements raises local *Suspicion*, eventually spawning elite Witch Hunters.

## 4. Character Attributes & Progression

- **Core Attributes (Allocated on Level Up):**
  - **Strength (STR):** Physical melee damage and heavy weapon stagger.
  - **Dexterity (DEX):** Attack speed, movement speed, critical hit chance, and dash cooldown reduction.
  - **Vitality (VIT):** Maximum Health and resistance to physical/holy damage.
  - **Blood Potency (BLD):** Maximum Blood Pool capacity, feeding efficiency, and Blood Magic damage.
  - **Occultism (OCC):** Cooldown reduction for powers, status effect duration, and shadow/mesmerize effectiveness.
- **Vampiric Power Tree (3 Branches):**
  1. *Crimson Path (Sanguine Magic):* Blood lance, crimson nova, life drain aura.
  2. *Shadow Path (Stealth & Mobility):* Mist dash (pass through enemies), bat swarm teleport, invisibility in shadows.
  3. *Beast Path (Ferocity):* Claws frenzy, wolf form sprint, fear-inducing howl.

## 5. Real-Time Combat & Controls

- **Keyboard & Gamepad Twin-Stick / Directional Aiming:**
  - *Keyboard:* `WASD` to move, `Arrow Keys` to aim (or attacks follow movement/facing direction), `E` or `Right Ctrl` Primary Attack, `Q` or `Right Shift` Vampiric Power, `Space` Mist Dash, `F` Feed/Interact, `+`/`-` to zoom, `WASD`/`Arrow Keys` + `Enter`/`E` + `Esc` for UI navigation.
  - *Gamepad:* `Left Stick` move, `Right Stick` aim, `RT/RB` attacks/powers, `A/Cross` Dash, `X/Square` Feed/Interact, `D-Pad`/`Left Stick` + `A`/`B` for UI navigation.
