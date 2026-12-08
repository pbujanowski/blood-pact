# Agent Instructions — Blood Pact

This repository contains **Blood Pact**, a dark gothic orthographic top-down 2D Vampire Action-RPG built with **.NET 10**, **MonoGame (DesktopGL)**, and **Arch ECS**.

Read [copilot-instructions.md](.github/copilot-instructions.md) and the project docs before making architectural or gameplay changes:
- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) — ECS architecture, coordinate math, rendering, chunking, UI, and input abstraction
- [docs/GAME_DESIGN.md](docs/GAME_DESIGN.md) — Core loop, Blood Pool, Moon Phases, attributes, and controls
- [docs/ROADMAP_AND_TESTING.md](docs/ROADMAP_AND_TESTING.md) — Phased implementation checklist and testing standards
- [docs/ART_AUDIO_AI_PIPELINE.md](docs/ART_AUDIO_AI_PIPELINE.md) — Pixel-art and audio guidelines

## Build & Test Commands

```bash
# Ensure dotnet is on PATH (MonoGame's mgcb task invokes `dotnet mgcb`)
export PATH="$HOME/.dotnet:$PATH"
dotnet build BloodPact.sln
dotnet test BloodPact.sln
dotnet run --project src/BloodPact.Client/BloodPact.Client.csproj
```

## Critical Coding & Architecture Rules

1. **Strict ECS Separation:**
   - Components (`src/BloodPact.Core/Ecs/Components/`) MUST be plain data `struct`s with zero methods or MonoGame references.
   - Systems (`src/BloodPact.Core/Ecs/Systems/`) contain all update logic, cache `QueryDescription` and `ForEach` delegates, validate inputs/component bounds, and guard against overlapping `Update()` calls.
2. **Core Decoupling:**
   - `BloodPact.Core` MUST NOT reference `Microsoft.Xna.Framework` or MonoGame graphics/input types. Use `System.Numerics.Vector2` in Core and map to MonoGame types only in `BloodPact.Client`.
3. **Minimal GC Pressure:**
   - Reuse buffers/lists inside systems and renderers; avoid per-frame heap allocations inside `Update()` and `Draw()`.
4. **Input Abstraction:**
   - Never poll `Keyboard`, `Mouse`, or `GamePad` in `BloodPact.Core`. Map hardware inputs to `GameAction` / `InputFrame` in `MonoGameInputService`.
5. **Testing & Documentation:**
   - Every new ECS system or Core mechanic requires headless `xUnit` unit tests in `tests/BloodPact.Core.Tests/` following `MethodOrSystem_StateUnderTest_ExpectedBehavior`.
   - Keep `docs/ARCHITECTURE.md` and `docs/ROADMAP_AND_TESTING.md` updated as milestones are completed.
6. **Workflow & Reporting:**
   - After finishing a unit of work or milestone, always provide a suggested Git commit message matching the repository's imperative style.
