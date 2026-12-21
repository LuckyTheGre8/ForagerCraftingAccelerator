# Ecosystem Research & Backend Evaluation

> Technical reference notes only. No offsets, signatures, or third-party code are copied from these projects.

## 1. `melogo5/forager-coop` — Native Hooking Reference (Step 2.1)

- **Repository:** https://github.com/melogo5/forager-coop
- **Relevance:** Demonstrates production-style native modding on **Forager 4.1.9 (GameMaker Studio 2 YYC, x86)**.
- **Key Architectural Takeaways:**
  - Because YYC compiles GML into native machine code rather than VM bytecode, traditional script-injection approaches cannot modify compiled core game logic directly.
  - Uses native **MinHook** function interception inside a Windows DLL loaded into the `Forager.exe` process.
  - Uses a `version.dll` proxy placed in the game directory (with an optional Workshop loader bridge) to bootstrap into the process.
- **How Our Project Adapts (and Differs):**
  - We use **launcher-controlled targeted DLL injection** (`Injector.x86.exe` → `ForagerHook.x86.dll`) as our preferred runtime-only mechanism so the game folder stays unmodified and attach/detach is reversible (keeping `version.dll` proxy strictly as a fallback with third-party conflict detection).
  - We will **never** reuse `forager-coop` offsets, addresses, or signatures blindly — all targets must be independently verified against our local binary fingerprint (`ad2b90f1...`).

## 2. `AlejandroAkbal/Forager-Cheater-Mod` — Mod API Reference (Step 2.2)

- **Repository:** https://github.com/AlejandroAkbal/Forager-Cheater-Mod
- **Relevance:** Community utility/cheat mod targeting Forager's modding ecosystem.
- **Architectural Observations:**
  - Forager exposes an official scripting interface (`[Forager_Scripting]` seen in `options.ini`) allowing mod scripts enabled via the in-game Mods menu to interact with live GameMaker object instances and variables.
  - Typical GML-based mods operate using standard scoping (`with (obj*)`) and instance properties rather than native machine-code hooks.
- **Limitations Relative to Our Goal:**
  - Requires installing mod scripts into the game's mod directory and enabling them inside the in-game Mods menu.
  - Does not provide a standalone attach/detach Windows desktop controller or native per-function hook lifecycle out of the box.
- **Note:** Only high-level public metadata was reviewed; no source code or offsets were imported.

## 3. `CainDev/Forager-Mods` & Official Mod API Patterns (Step 2.3)

- **Reference URL:** https://github.com/CainDev/Forager-Mods
- **Lookup Status:** Public search did **not** index an active `CainDev/Forager-Mods` repository; noted honestly as unreachable/unavailable during automated lookup.
- **Official Forager Mod API Patterns (from public modding documentation):**
  - Built on GameMaker Studio 2 GML object/instance conventions (`obj*` objects, `par*` parent objects).
  - Mods typically access instances via `with (<object>)` and read/write instance variables directly (e.g., `id`, `object_index`, `x`/`y`, and custom structure variables such as crafting progress counters — **note:** exact internal names in our `Forager.exe` build must still be verified in Phases 3–4, never assumed).
  - Community tooling commonly pairs GML scripts with GMEdit syntax definitions.
- **Takeaway:** Useful conceptual confirmation of Forager's instance-based structure model, which helps guide our Phase 3 YYC reverse-engineering pass.

## 4. Fast Crafting Workshop Mod (`1974431336`) — Functional Reference (Step 2.4)

- **Workshop URL:** https://steamcommunity.com/sharedfiles/filedetails/?id=1974431336
- **Author:** Zamie
- **Dependency Status:** **ZERO dependency** — used strictly as a functional outcome reference.
- **Desired User-Facing Outcome:**
  - Dramatically reduces crafting wait times (reference mod targets near-instant / 1-second crafting).
- **How Our Standalone Application Goes Further:**
  - Works independently of Steam Workshop or manual mod subscription/enabling.
  - Supports **live configurable multipliers** (`1×`, `2×`, `5×`, `10×`, `25×`, `50×`, `100×`, custom) and safe **Instant Crafting** mode without restarting the game.
  - Provides **independent toggles** per crafting system (workbench, forge/furnace, industrial, automated structures, queues).
  - Cleanly attaches, detaches, and restores original behavior.

## 5. `UndertaleModTool` Applicability Assessment (Step 2.5)

- **Repository:** https://github.com/UnderminersTeam/UndertaleModTool
- **Confirmed Local Build Type:** **GameMaker Studio 2 YYC (native x86)** — `data.win` contains **no** `CODE`, `VARI`, or `FUNC` chunks.
- **What `UndertaleModTool` CAN do on our build:**
  - Read-only inspection of **non-code** assets in `data.win` (sprites, textures, audio, fonts, object definitions, room metadata, strings).
  - Useful optionally as a cross-reference for object names and hierarchy alongside `Forager.exe` `.rdata` strings.
- **What `UndertaleModTool` CANNOT do on our build:**
  - Cannot decompile, view, edit, or inject GML code/bytecode (there is no VM bytecode to edit in YYC).
  - Should **not** be used to modify `data.win` for crafting acceleration on this build.
- **Decision:** Keep `UndertaleModTool` strictly optional as a **read-only asset inspector**, not a patching backend.
