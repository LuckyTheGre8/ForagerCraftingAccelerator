# Forager Crafting Accelerator

A dedicated Windows desktop application and native runtime engine that accelerates **Forager** crafting and production timers **independently of global game time**.

> **Status:** Phase 0 — Repository setup and environment inspection. No native hooks or acceleration binaries are implemented yet.

## Strict Scope

Unlike a generic Cheat Engine Speedhack, this project targets **actual verified crafting and production mechanisms** so that unrelated gameplay systems stay at normal speed (`1×`):

- **Intended to accelerate (independently configurable):**
  - Workbench crafting
  - Forge and furnace production
  - Factory and industrial production
  - Automated production structures
  - Queued crafting operations
- **Must NOT be accelerated:**
  - Player movement, attack speed, mining, combat, enemy AI, NPC behaviour, animations, day/night cycles, weather, general physics, UI animations, and global game time.
- **No global timing API hooks** (`QueryPerformanceCounter`, `GetTickCount*`, `timeGetTime`, etc.).
- **No invented offsets or blind patching** of unsupported game builds.

## Project Documentation

- [AGENTS.md](./AGENTS.md) — Full technical product specification and strict engineering rules.
- [DEVELOPMENT.md](./DEVELOPMENT.md) — 18-phase, 126-step development roadmap (one git commit per step).
- [INSTRUCTIONS.md](./INSTRUCTIONS.md) — Deep engineering guide covering PE fingerprinting, GameMaker YYC ABI/timer math, IPC wire protocol (`FCA1`), MinHook safety, memory scanning, injection, and WPF state management.
- [docs/ARCHITECTURE.md](./docs/ARCHITECTURE.md) — System architecture (outline).
- [docs/REVERSE_ENGINEERING.md](./docs/REVERSE_ENGINEERING.md) — Reverse-engineering database & schema (outline).
- [docs/COMPATIBILITY.md](./docs/COMPATIBILITY.md) — Supported game builds & version profiles (outline).
- [docs/TESTING.md](./docs/TESTING.md) — Verification methodology and results (outline).
