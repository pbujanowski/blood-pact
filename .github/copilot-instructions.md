# Project Context & AI Coding Guidelines — Blood Pact

## Project Overview

We are building **Blood Pact**, a **2D Isometric Dark Gothic Vampire Action-RPG** using **MonoGame (DesktopGL)** targeting **Windows and Linux**. The game features real-time combat, chunk-based seamless world streaming, quests, vampire-specific mechanics (Blood Pool, nocturnal Moon Phases, Blood Pact / Vampiric Power Tree), and a custom ECS-driven UI supporting both Keyboard/Mouse and Gamepad.

## Tech Stack & Dependencies

- **Framework:** .NET 10+ / MonoGame.Framework.DesktopGL (Cross-platform: Windows & Linux).
- **Architecture:** Pure **Entity Component System (ECS)**. Use `Arch` (lightweight, high-performance, zero-allocation C# ECS) or a clean custom ECS implementation. Avoid heavy external frameworks.
- **Map Format:** Custom JSON or Tiled (`.tmj` JSON format) parsed via `System.Text.Json`. No bloated external map engines.
- **Testing:** `xUnit` + `FluentAssertions` + `NSubstitute`.

## Architectural & Coding Standards (CRITICAL)

1. **Strict ECS Separation:**
   - **Components** (`struct`s preferred for cache locality) MUST contain ONLY data. No methods, no business logic, no MonoGame `ContentManager` references.
   - **Systems** contain ALL logic. Systems iterate over entity queries and mutate component data.
   - **Decouple Core from MonoGame:** Keep gameplay logic, math, stats, inventory, and AI in the `BloodPact.Core` class library independent of `Microsoft.Xna.Framework.Graphics`. Use `System.Numerics.Vector2` in Core, mapping to MonoGame types only in `BloodPact.Client`.
2. **SOLID & Clean Code:**
   - Keep classes and systems small, adhering to the Single Responsibility Principle.
   - Prefer composition over inheritance.
   - Avoid static mutable state and Singletons. Use Dependency Injection or an explicit `GameContext` / `World` container.
3. **Performance & Memory (GC Pressure):**
   - Minimize heap allocations inside the `Update()` and `Draw()` loops.
   - Use object pooling for projectiles, particles, damage numbers, and chunk data.
   - Use `Span<T>`, `ReadOnlySpan<T>`, and struct enumerators where applicable.
4. **Input Abstraction:**
   - Never poll `Keyboard.GetState()` or `GamePad.GetState()` directly inside gameplay systems. All inputs must pass through an `IInputService` mapping raw hardware inputs to semantic `GameAction`s (e.g., `Move`, `PrimaryAttack`, `Dash`, `Feed`, `Interact`).
5. **Testing Requirements:**
   - Every new gameplay system (Combat, Blood Drain, Experience, Quest progression, Chunk loading) MUST have corresponding unit tests in `BloodPact.Core.Tests`.
