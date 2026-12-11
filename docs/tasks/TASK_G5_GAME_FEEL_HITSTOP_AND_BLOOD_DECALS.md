# TASK G5: Combat Game Feel — Hitstop, Directional Screen Shake, Blood Decals & Floating Damage (`BloodPact.Client`)

Follow `AGENTS.md` strictly:
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md`.
- **Zero conversational filler:** Output no preambles, step-by-step explanations, or summaries. Execute tool calls directly.
- **Zero GC Pressure:** Pre-allocate fixed-size pools/arrays. Zero heap allocations inside `Update()` or `Draw()`.
- **Completion output:** End ONLY with the `dotnet test` pass/fail summary and one imperative Git commit message.

## Context files to read (ONLY these):
- `src/BloodPact.Core/Events/GameplayEventBuffer.cs`
- `src/BloodPact.Client/Game1.cs`
- `src/BloodPact.Client/Rendering/TopDownMapRenderer.cs`
- `src/BloodPact.Client/Rendering/PixelBitmapFont.cs`

## Requirements:
1. **Hitstop & Directional Camera Trauma (`BloodPact.Client`):**
   - Create `CameraFeedbackController` in `BloodPact.Client/Rendering/`:
     - Consumes `GameplayEvent`s from `GameplayEventBuffer`:
       - `MeleeHit`: triggers brief hitstop (`0.035s` simulation freeze-frame) and subtle directional camera impulse (`2.5px`).
       - `FeedExecuted`: triggers heavier hitstop (`0.065s`) and stronger shake (`5.0px`).
       - `BeastHowl` / `BloodFrenzyTriggered`: triggers low-frequency camera rumble (`0.25s`).
     - Decays trauma smoothly and exposes a deterministic screen-space offset applied to the camera transform without allocating memory.
2. **Pre-Allocated Blood Decal & Particle Pool (`BloodPact.Client`):**
   - Create `BloodEffectsRenderer` (`IDisposable`, pre-allocated ring buffer of `128` ground blood decals and `256` crimson pixel droplets):
     - On `MeleeHit` and `FeedExecuted`, spawn directional crimson pixel droplets (`#9E1B24`, `#D92638`, `#5E0B15`) that arc briefly and settle into persistent ground blood splatters on the terrain (`Depth` sorted right above floor tiles).
     - Render decals and droplets using `SamplerState.PointClamp` with zero per-frame allocations.
3. **Zero-Allocation Floating Combat Numbers (`BloodPact.Client`):**
   - Add a fixed pool of `32` floating combat text structs (`WorldPosition`, `VelocityY`, `RemainingTime`, pre-formatted char/span buffer for damage/heal digits) rendered via `PixelBitmapFont` on `MeleeHit` (crimson/white) and `FeedExecuted` (bright crimson `+HP` / `+Blood`).
4. **Verification:**
   - Run `dotnet build BloodPact.sln --nologo -v q` and `dotnet test BloodPact.sln --nologo -v q`.
