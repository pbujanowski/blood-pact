<h1>
  <img src="src/BloodPact.Client/Icon.png" alt="Blood Pact Icon" width="32" height="32" align="absmiddle" />
  Blood Pact
</h1>

> **A Dark Gothic 2D Isometric Vampire Action-RPG built with MonoGame and C# (.NET 10).**

**Blood Pact** is a cross-platform (Windows & Linux) action role-playing game set in a cursed, eternal night. Play as a vampire bound by an ancient blood covenant, mastering real-time isometric combat, blood magic, and nocturnal stealth while balancing your insatiable thirst for blood against relentless witch hunters and eldritch horrors.

---

## ✨ Key Features

- **Real-Time Isometric Action Combat:** Fast-paced, responsive combat with twin-stick/cursor aiming, Mist Dash (i-frames), and lethal *Feed* finishers on staggered foes.
- **Vampire Survival & Progression:** Manage your **Blood Pool** (both mana and sustenance), adapt to shifting **Moon Phases** (including the high-risk, high-reward *Blood Moon*), manage local *Suspicion*, and unlock abilities across three Vampiric Power branches (*Crimson*, *Shadow*, *Beast*).
- **Seamless World Streaming:** Explore an interconnected gothic world powered by asynchronous `32x32` chunk streaming with persistent world state.
- **Pure ECS Architecture:** Built on a strict Entity Component System (`Arch`) with complete decoupling between core gameplay logic (`BloodPact.Core`) and rendering (`BloodPact.Client`).
- **Dual Input & Custom ECS UI:** Full, seamless support for both **Keyboard + Mouse** and **Gamepad** across gameplay and custom-built ECS UI menus.

---

## 🏗️ Solution Architecture

```text
BloodPact.sln
├── .github/
│   └── copilot-instructions.md   # AI coding standards & architectural rules
├── docs/
│   ├── ARCHITECTURE.md           # Technical Design Document (ECS, IsoMath, Chunking, UI)
│   ├── GAME_DESIGN.md            # Game Design Document (Mechanics, Stats, Combat)
│   ├── ART_AUDIO_AI_PIPELINE.md  # Pixel-art & audio generation guidelines
│   └── ROADMAP_AND_TESTING.md    # Phased roadmap & QA strategy
├── src/
│   ├── BloodPact.Core/           # Pure C# gameplay logic, ECS components/systems (Zero Graphics dependencies)
│   ├── BloodPact.Client/         # MonoGame DesktopGL entry point, rendering, audio, input
│   └── BloodPact.Data/           # JSON schemas, chunk maps, quests, entity templates
└── tests/
    └── BloodPact.Core.Tests/     # xUnit unit & integration tests
```

---

## 🛠️ Tech Stack

- **Runtime:** [.NET 10 SDK](https://microsoft.com)
- **Framework:** [MonoGame (DesktopGL)](https://monogame.net) — Cross-platform OpenGL backend for Windows and Linux
- **ECS:** [Arch](https://github.com) — High-performance, zero-allocation C# Entity Component System
- **Testing:** [xUnit](https://xunit.net), [FluentAssertions](https://fluentassertions.com), [NSubstitute](https://github.io)

---

## 🚀 Getting Started

### Prerequisites

- [.NET 10.0 SDK](https://microsoft.com) or newer
- **Linux additional dependencies (Ubuntu/Debian):**
  ```bash
  sudo apt-get update && sudo apt-get install -y libsdl2-2.0-0 libopenal1
  ```

### Build & Run

1. **Clone the repository:**

   ```bash
   git clone https://github.com
   cd BloodPact
   ```

2. **Restore dependencies and build:**

   ```bash
   dotnet build BloodPact.sln
   ```
3. **Run unit tests:**
   ```bash
   dotnet test BloodPact.sln
   ```
4. **Launch the game:**
   ```bash
   dotnet run --project src/BloodPact.Client/BloodPact.Client.csproj
   ```

---

## 📚 Documentation

- [**Technical Architecture (TDD)**](docs/ARCHITECTURE.md) — Coordinate math, depth sorting, chunk streaming, and custom UI architecture.
- [**Game Design Document (GDD)**](docs/GAME_DESIGN.md) — Core loop, vampire mechanics, attributes, and controls.
- [**AI Art & Audio Pipeline**](docs/ART_AUDIO_AI_PIPELINE.md) — Dark gothic pixel-art standards, palette rules, and AI generation prompts.
- [**Roadmap & Testing Strategy**](docs/ROADMAP_AND_TESTING.md) — Development milestones and headless ECS testing guidelines.

---

## 📄 License

This project is licensed under the **MIT License** — see the [LICENSE.md](LICENSE.md) file for details.
