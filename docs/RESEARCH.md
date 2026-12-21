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
