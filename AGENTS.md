# Agent Instructions — Blood Pact

Top-down 2D Vampire Action-RPG built with **.NET 10**, **MonoGame (DesktopGL)**, and **Arch ECS**.

## Context & Token Optimization Rules
- **DO NOT** read `docs/*.md` or `.github/copilot-instructions.md` unless explicitly instructed in the prompt or when resolving an architectural conflict.
- **Be concise:** Output zero conversational filler, preambles, or step-by-step explanations. Execute tool calls directly.
- **Targeted reads:** Only read files directly relevant to the requested task.

## Build & Test Commands
```bash
export PATH="HOME/.dotnet:PATH"
dotnet build BloodPact.sln --nologo -v q
dotnet test BloodPact.sln --nologo -v q
```

## Critical Architecture Rules
1. **Strict ECS (`Arch`):**
   - Components (`src/BloodPact.Core/Ecs/Components/`): Plain data `struct`s ONLY. Zero methods, zero MonoGame types.
   - Systems (`src/BloodPact.Core/Ecs/Systems/`): All logic lives here. Cache `QueryDescription` and `ForEach` delegates. Validate bounds and guard against overlapping `Update()` calls.
2. **Core Decoupling:**
   - `BloodPact.Core` MUST NOT reference `Microsoft.Xna.Framework`. Use `System.Numerics.Vector2` in Core; map to MonoGame types only in `BloodPact.Client`.
3. **Zero GC Pressure:**
   - Pre-allocate and reuse collections/buffers in systems and renderers. No heap allocations inside `Update()` or `Draw()`.
4. **Input Abstraction:**
   - Never poll hardware input in `BloodPact.Core`. Use `GameAction` / `InputFrame` mapped via `MonoGameInputService`.
5. **Testing:**
   - Add headless `xUnit` tests in `tests/BloodPact.Core.Tests/` for every new system or Core mechanic using naming convention: `MethodOrSystem_StateUnderTest_ExpectedBehavior`.
6. **Completion Output:**
   - End your response ONLY with the test pass/fail summary and a suggested imperative Git commit message.
