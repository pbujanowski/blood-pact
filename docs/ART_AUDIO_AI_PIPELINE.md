# AI Asset Generation & Pipeline Guidelines — Blood Pact

## 1. Visual Style Bible (Dark Gothic Pixel Art)

- **Aesthetic:** Dark Gothic Fantasy inspired by *Castlevania*, *Blasphemous*, and *Diablo II*. High contrast, deep shadows, desaturated cold stone/slate blues, accented by vibrant crimson reds, pale moonlight, and toxic greens.
- **Resolution & Scale:**
  - Base orthographic tile: `16x16` pixels, rendered with point sampling and no interpolation.
  - Standard Humanoid Character Sprite: `16x20` or `16x24` pixels per frame, with consistent top-down proportions.
  - Pixel Density: Consistent `1x1` pixel grid. **Strictly NO mixels** (no rotated or scaled sprites with mismatched pixel sizes).
- **Lighting & Outlines:**
  - Selective dark outlines (`#141018` deep purple-black, never pure `#000000`).
  - Top-left directional light source (`45°`) across all tiles and characters for visual consistency.

## 2. AI Sprite & Tile Generation Workflow

1. **Prompting Standard for AI Image Generators (Midjourney / Flux / ComfyUI):**
   - *Tiles:* `"orthographic top-down 16x16 game tile, dark gothic cobblestone and moss, pixel art, crisp pixels, dark fantasy, limited palette, isolated on solid magenta #FF00FF background --no anti-aliasing, blur, 3d render"`
   - *Characters:* `"orthographic top-down game sprite sheet, dark gothic vampire warrior, pixel art, four/eight-directional movement, idle and attack frames, crisp pixel edges, consistent 16x20 frame grid, limited color palette, solid #FF00FF background"`
2. **Post-Processing Pipeline (Mandatory):**
   - Downscale/quantize AI outputs using **Aseprite** or automated Python scripts (`Pillow`) to enforce exact palette limits (max 32–48 colors per biome) and crisp nearest-neighbor pixel edges.
   - Pack sprites into Texture Atlases (`.png` + `.json` metadata) to minimize `SpriteBatch` texture swaps.
3. **AI-Assisted Level Design:**
   - World chunks are stored in clean JSON format (`chunk_X_Y.json`).
   - AI tools can generate chunk layouts by outputting 2D integer arrays representing tile IDs and entity spawn coordinates validated against `ChunkSchema.json`.

## 3. AI Audio Generation Pipeline

- **Sound Effects (SFX):**
  - Generate raw retro/dark fantasy SFX using **SFXR/ChipTone** (for UI clicks, retro feedback) and **ElevenLabs Sound Effects / AudioGen** (for sword slashes, blood splatter, monstrous growls, gothic wind).
  - Export as `44.1kHz, 16-bit WAV` (Mono for spatial SFX, Stereo for ambient/music).
- **Music (Dark Gothic Ambient / Synth-Orchestral):**
  - Use **Suno AI / Udio** with prompts like: `"dark gothic castle ambient, pipe organ, melancholic cello, subtle harpsichord, loopable video game background music, atmospheric, no vocals"`.
  - Format as `.ogg` (Vorbis) for seamless looping and small cross-platform footprint on Windows and Linux.
