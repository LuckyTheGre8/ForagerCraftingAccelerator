# Forager Crafting Accelerator — Engineering Instructions (`INSTRUCTIONS.md`)

> **Purpose:** This document captures all the hard design decisions, subtle Windows/C++/C#/RE pitfalls, exact wire formats, formulas, concurrency protocols, and fail-safe rules so an implementer (e.g., Gemini Helium Medium) can write code directly for any step in [DEVELOPMENT.md](./DEVELOPMENT.md) **without guessing, cutting corners, or introducing bugs**.
>
> **Companion files:** [AGENTS.md](./AGENTS.md) (full spec & strict rules) · [DEVELOPMENT.md](./DEVELOPMENT.md) (phases & 1-commit-per-step plan).

---

## 0. Non-Negotiable Rules & Common Traps

Before writing any code for any phase, obey these hard rules:

1. **No global speedhack.** Never hook `QueryPerformanceCounter`, `QueryPerformanceFrequency`, `GetTickCount`, `GetTickCount64`, `timeGetTime`, `GetSystemTimeAsFileTime`, `NtQuerySystemTime`, or `SetTimer`.
2. **No invented offsets or addresses.** If `Forager.exe` is unavailable or a function has not been verified from disassembly/dynamic evidence, build the reusable infrastructure and emit an honest blocker report. Never paste guessed offsets from old Cheat Engine tables or `forager-coop`.
3. **Architecture must always match.** An x64 DLL cannot load into an x86 process, and an x64 injector cannot safely pass its own `LoadLibraryW` address to an x86 target. Detect target PE architecture first, then build/invoke the matching native binaries.
4. **No heavy work inside `DllMain`.** No MinHook calls, no Named Pipe server, no file I/O, no `std::thread::join`, no synchronization waits inside `DllMain` (loader lock deadlock).
5. **No fake UI state.** Desktop controls show active/enabled **only** after the native DLL returns a verified ACK (`success: true`).
6. **Zero offsets in UI code.** `src/Desktop/` must never contain RVAs, byte patterns, or struct offsets.
7. **Honest test labels.** Never report a simulated/unit test as a live game test. Label tests explicitly as `Unit`, `Simulated/Integration`, or `LiveGame`.
8. **Stop & Report instead of improvising** if:
   - `Forager.exe` is missing or uses an unexpected compilation format.
   - A byte signature matches `0` or `>1` locations.
   - An existing third-party `version.dll` is present in the game folder.
   - A hook's calling convention or ABI cannot be proven from disassembly.
   - The unload drain barrier does not hit zero before timeout.

---

## 1. PE Inspection, Architecture Detection & Deterministic Fingerprinting (Phases 1 & 6)

### 1.1 Exact PE Header Parsing Rules

Parse the file bytes read-only (never execute or load the PE):

1. Verify file length ≥ 64 bytes and DOS magic `e_magic == 0x5A4D` (`"MZ"`).
2. Read `uint32 e_lfanew` at offset `0x3C`. Bounds-check `e_lfanew + 24 <= fileLength`.
3. Verify NT signature at `e_lfanew` equals `0x00004550` (`"PE\0\0"`).
4. Read `IMAGE_FILE_HEADER` (20 bytes starting at `e_lfanew + 4`):
   - `Machine`:
     - `0x014C` → `Architecture.X86` (32-bit, PE32)
     - `0x8664` → `Architecture.X64` (64-bit, PE32+)
     - Anything else → `Architecture.Unsupported` (fail cleanly).
   - `NumberOfSections` (`uint16`)
   - `TimeDateStamp` (`uint32`)
   - `SizeOfOptionalHeader` (`uint16`)
5. Read `OptionalHeader` starting at `e_lfanew + 24`:
   - Check `OptionalHeader.Magic`: `0x010B` must match `X86`; `0x020B` must match `X64`. Reject mismatched files as corrupt.
   - Read `SizeOfImage` (`uint32`) at offset `+56` inside `OptionalHeader` (same offset for both PE32 and PE32+!).
6. Section table begins at `e_lfanew + 24 + SizeOfOptionalHeader`. Each `IMAGE_SECTION_HEADER` is 40 bytes:
   - `Name`: 8 ASCII bytes, null-padded (trim trailing `\0`).
   - `VirtualSize`: `uint32` at `+8`
   - `VirtualAddress`: `uint32` at `+12` (RVA)
   - `SizeOfRawData`: `uint32` at `+16`
   - `PointerToRawData`: `uint32` at `+20`

### 1.2 Computing Deterministic `.text` Section SHA-256 (Critical Subtlety)

On disk, `.text` is padded up to `FileAlignment` (so `SizeOfRawData >= VirtualSize`), while in memory the trailing padding may be zeroes or unmapped.

To ensure **disk hash (C# `Core`) and in-memory/profile hash (C++ `Native`) always match**:
- Find section named `".text"` (case-sensitive).
- Hash length on disk = `min(VirtualSize, SizeOfRawData)` when `VirtualSize > 0`, otherwise `SizeOfRawData`.
- Hash bytes `[PointerToRawData .. PointerToRawData + hashLength)`.
- Bounds-check `PointerToRawData + hashLength <= fileLength`.
- Store SHA-256 as **lowercase 64-char hex string** everywhere (C#, C++, JSON profiles).
- Always compute `.text` hash in C++ from the **disk image** during profile validation, NOT from patched live memory (which changes after hooks are installed!).

### 1.3 Live Process Architecture via `IsWow64Process2`

Common bug: treating `processMachine == IMAGE_FILE_MACHINE_UNKNOWN (0)` as an error! It means the process is **NOT running under WOW64**, so it uses `nativeMachine`:

```text
if IsWow64Process2(hProcess, out processMachine, out nativeMachine) succeeds:
    effectiveMachine = (processMachine == 0x0000) ? nativeMachine : processMachine
    if effectiveMachine == 0x014C -> X86
    else if effectiveMachine == 0x8664 -> X64
    else -> Unsupported
else (older Windows fallback):
    use IsWow64Process + GetNativeSystemInfo
```

### 1.4 Checking `data.win` (GM Format Check)

Read-only check in same folder as `Forager.exe`:
- If missing → record `dataWinPresent = false` (do not assume error; some builds pack/rename).
- If present → compute SHA-256, read first 8 bytes:
  - Magic `"FORM"` + `uint32` little-endian total size (`size + 8` should match file length).
  - First chunk after `"FORM"` header is typically `"GEN8"`. Inspect only read-only.
  - Note: in YYC builds, `data.win` contains assets/metadata and stub/empty `CODE` entries; native GML logic lives in `Forager.exe`. Never claim UndertaleModTool can edit YYC native code.

---

## 2. Reverse Engineering & ABI Verification Rules (Phases 3 & 4)

### 2.1 Proving Calling Convention (Never Guess)

Verify every hook target from disassembly **and** at least one caller:

| Architecture | Evidence in Disassembly | Calling Convention |
|---|---|---|
| **x86** | Ends with `ret` (no immediate); caller cleans stack (`add esp, N`) | `__cdecl` |
| **x86** | Ends with `ret N` (`N > 0`); caller does **not** adjust `esp` | `__stdcall` |
| **x86** | Reads `ecx` before writing; ends with `ret N` | `__thiscall` |
| **x86** | Reads `ecx` and `edx` before writing; ends with `ret N` | `__fastcall` |
| **x64** | Standard Windows x64 ABI: `rcx, rdx, r8, r9` (int/ptr), `xmm0–xmm3` (float/double), 32-byte shadow space | Microsoft x64 (`__fastcall`) |

**x86 `__thiscall` MinHook detour trick:** MSVC cannot declare a free function `__thiscall`. Declare the detour as `__fastcall` with a dummy second parameter:
```cpp
using OrigFn = void(__thiscall*)(void* self, double dt);
void __fastcall DetourFn(void* self, void* /*unusedEdx*/, double dt);
```
Register `edx` is safely absorbed and stack cleanup (`ret N`) matches `__thiscall` identically. **Verify with disassembly before using.**

### 2.2 The 5 Timer Models & Exact Safe Transformations

Once a crafting system's real update routine is verified, pick the matching formula:

Let `M = effectiveMultiplier` (validated finite, `M >= 1.0`).

| Model | Original Game Logic | Safe Accelerated Logic | Edge Cases / Traps |
|---|---|---|---|
| **A. Progress accumulation** | `progress += delta` | `scaledDelta = delta * M` (pass `scaledDelta` to original OR add `delta * (M - 1.0)`) | Do **not** let `progress` become `NaN`/`Inf`. Prefer scaling `delta` passed into original so original completion check runs naturally. |
| **B. Countdown timer** | `remaining -= delta` | `next = remaining - delta * M; if (next < 0) next = 0` | Clamp at `0` if original checks `remaining <= 0`; if original checks exact `remaining == 0`, clamping to `0` is mandatory. |
| **C. Fixed job duration** | `duration = recipeTime` (set once at job start) | On job **init only**: `duration = max(kMinSafeDuration, recipeTime / M)` | **Huge trap:** If mutated inside the per-frame Step hook, duration gets divided by `M` every frame (`recipeTime / M^60`)! Only divide at initialization, OR track original duration per `(instancePtr, jobId)`. |
| **D. Absolute timestamp deadline** | `deadline = now + duration` | Each tick while active: `remaining = deadline - now; if (remaining > 0) deadline -= min(remaining, dt * (M - 1.0))` | Adjusting `deadline` monotonically each tick keeps live multiplier changes smooth (switching `10× → 2×` never jumps backwards!). Never move `deadline` below `now`. |
| **E. Frame counter / GM Alarm** | `alarm[i] -= 1` per step | **Fractional accumulator** per `(instancePtr, alarmIndex)`: `acc += M; ticks = (int)floor(acc); acc -= ticks; apply ticks (stop immediately when alarm reaches 0)` | Do **not** just subtract `floor(M)` (breaks `M = 1.5` or `2.5`). Always clamp so an alarm firing at `0` executes completion **exactly once** and resets `acc = 0`. |

### 2.3 Safe Instant Crafting Rules

Never:
- Write items directly into inventory arrays.
- Skip resource checks or resource consumption.
- Call the completion routine in a loop inside a single hook call.

Instead:
- Only activate when the station is **actively crafting a started job** (resources already validated & consumed by the game).
- Advance the authoritative progress/countdown/deadline straight to the **exact completion boundary** (`progress = threshold`, `remaining = 0`, `deadline = now`, or `alarm = 0`).
- Let the **original game completion logic** execute **once**.
- Track a per-instance re-entrancy/one-shot guard if needed so a single job cannot trigger completion twice.
- Default behavior for queues under Instant mode: **1 item completed per game step** (prevents single-frame infinite loops when hundreds of items are queued).

### 2.4 False-Positive Timer Rejection Checklist

Before labeling ANY variable or function a crafting timer, verify all 7:
1. Changes while crafting one known item.
2. Stops changing when crafting pauses / finishes / game pauses.
3. Resumes changing when crafting starts again.
4. Changes rate proportionally for a different-duration recipe.
5. Modifying it actually alters the **real item completion moment**, not just the visual progress bar.
6. Scope confirmed: per-station instance vs shared/global.
7. Non-crafting controls (player movement, combat, day/night) stay at `1×`.

---

## 3. Version Profile JSON Schema & Strict Validation (Phases 6 & 8)

Use one identical JSON schema for both `Core` (C#) and `Native` (C++):

```json
{
  "schemaVersion": 1,
  "profileId": "forager-example-x86",
  "gameVersion": "unknown",
  "architecture": "x86",
  "hashes": {
    "exeSha256": "<64 lowercase hex chars>",
    "textSha256": "<64 lowercase hex chars>",
    "dataWinSha256": "<optional 64 lowercase hex chars or null>"
  },
  "runtime": {
    "engine": "GameMaker-YYC",
    "version": "<detected runtime string>"
  },
  "modules": ["Forager.exe"],
  "structures": {
    "RValue": { "verified": false, "sizeBytes": 0, "fields": {} }
  },
  "hooks": [
    {
      "id": "workbench_step",
      "category": "Workbench",
      "rva": "0x00000000",
      "signature": "55 8B EC ?? ??",
      "expectedPrologueBytes": "55 8B EC",
      "requireExactRvaMatch": true,
      "callingConvention": "cdecl",
      "timerModel": "ProgressAccumulation",
      "verified": false,
      "notes": ""
    }
  ],
  "notes": ""
}
```

### Strict Validation Pipeline (Order Matters)

Run steps 1–9 in order. **Never install a hook if any required step fails:**

1. `schemaVersion == 1` and required fields present.
2. `architecture` matches **both** host DLL build **and** target `Forager.exe`.
3. `hashes.exeSha256` equals disk SHA-256 of running `Forager.exe` (lowercase ordinal match).
4. `hashes.textSha256` equals disk `.text` section SHA-256.
5. If `hashes.dataWinSha256 != null`, verify `data.win` hash matches.
6. Skip any hook where `verified == false` (never install unverified stubs).
7. Run masked signature scan across the executable `.text` section bounds **to the very end** (never stop at the first match!).
8. Require **exact match count == 1**. `0` matches → fail (`SignatureNotFound`); `>= 2` matches → fail (`SignatureAmbiguous`).
9. Verify `matchBytes` start with `expectedPrologueBytes`. If `requireExactRvaMatch == true`, verify `(matchAddr - moduleBase) == parsedRva`.

Unknown builds must return `UnsupportedBuild` with **zero hooks installed** and **zero patches applied**.

---

## 4. Masked Signature Scanner Algorithm (Phase 8)

### 4.1 Pattern Syntax

Accept space-separated hex bytes with `??` (or `?`) wildcards:
- Example: `"55 8B EC 83 EC ?? A1 ?? ?? ?? ??"`
- Parse into two parallel arrays: `std::vector<uint8_t> pattern` and `std::vector<uint8_t> mask` (`0xFF` = exact, `0x00` = wildcard).
- Reject empty patterns, malformed tokens, or **all-wildcard** patterns.

### 4.2 Exact Scan Behavior

- Bounds come from target module's `.text` PE header (`base + textVirtualAddress`, length `textVirtualSize`).
- Guard against integer overflow when computing `scanEnd = textStart + textSize - pattern.size()` (if `textSize < pattern.size()`, return `ZeroMatches`).
- Fast anchor: pick the first non-wildcard byte index `anchorIdx` and use `memchr` to jump candidates quickly, then verify remaining non-wildcard bytes.
- **Do NOT return on first hit.** Continue scanning to end of `.text` (can stop once `matchCount == 2`, since `>= 2` is already ambiguous).
- Result enum:
  - `ZeroMatches`
  - `UniqueMatch { uintptr_t address; uint32_t rva; }`
  - `AmbiguousMatches { size_t count; uintptr_t first; uintptr_t second; }`
- Optional RIP-relative target check (x64):
  `target = instrAddr + instrLen + read<int32_t>(instrAddr + dispOffset)`
  Verify `target` lies inside expected module bounds before trusting.

---

## 5. MinHook Lifecycle, Atomic Hot Path & Safe DLL Unload (Phases 8, 9, 10)

### 5.1 `DllMain` Rule

Inside `DllMain(hModule, reason, reserved)`:
- On `DLL_PROCESS_ATTACH`:
  1. Call `DisableThreadLibraryCalls(hModule)`.
  2. Store `g_hModule = hModule`.
  3. Call `CreateThread(nullptr, 0, WorkerThreadProc, nullptr, 0, nullptr)` and immediately `CloseHandle(hThread)` (if creation succeeds).
  4. Return `TRUE`.
- On `DLL_PROCESS_DETACH`:
  - **Do not** block or call `MH_Uninitialize()` if `reserved != nullptr` (process is terminating; OS reclaims everything safely).
  - If clean detach happened via IPC `SHUTDOWN`, hooks are already removed and drained before `FreeLibraryAndExitThread`.

### 5.2 Lock-Free Atomic Runtime State

Hot-path hooks run potentially hundreds of times per frame. **Zero mutexes, zero heap allocations, zero string ops, zero file I/O inside detours.**

```cpp
enum class CraftCategory : uint32_t {
    Workbench    = 0,
    ForgeFurnace = 1,
    Industrial   = 2,
    Automated    = 3,
    Queue        = 4,
    Count        = 5
};

struct alignas(64) CategoryState {
    std::atomic<bool>   enabled{false};
    std::atomic<double> multiplier{0.0}; // 0.0 means "inherit global multiplier"
    std::atomic<uint64_t> callCount{0};
};

struct RuntimeState {
    std::atomic<bool>     shuttingDown{false};
    std::atomic<bool>     masterEnabled{false};
    std::atomic<bool>     instantMode{false};
    std::atomic<double>   globalMultiplier{1.0};
    std::atomic<uint64_t> inFlightDetours{0};
    CategoryState         categories[static_cast<size_t>(CraftCategory::Count)];
};
```

Effective multiplier helper (strictly branch-light, `memory_order_relaxed`):
- If `shuttingDown` or `!masterEnabled` → return `1.0`.
- If `!categories[c].enabled` → return `1.0`.
- `double catM = categories[c].multiplier;`
- `double m = (catM > 0.0) ? catM : globalMultiplier;`
- If `!std::isfinite(m) || m < 1.0` → return `1.0`.
- Clamp `m = std::min(m, 1000.0)` (configurable max safety cap `kMaxMultiplier`).

### 5.3 In-Flight Drain Barrier & Safe Unload Sequence

**Critical crash prevention:** Unloading a DLL while *any* game thread is inside a detour or trampoline immediately causes an access violation (`0xC0000005`).

Every detour must start with an RAII guard:
```cpp
struct InFlightGuard {
    std::atomic<uint64_t>& counter;
    explicit InFlightGuard(std::atomic<uint64_t>& c) : counter(c) {
        counter.fetch_add(1, std::memory_order_acq_rel);
    }
    ~InFlightGuard() {
        counter.fetch_sub(1, std::memory_order_acq_rel);
    }
};
```

And use a `thread_local bool t_inHook` re-entrancy guard if a hooked function can call itself (recursively or mutually).

Exact `SHUTDOWN` sequence (in `WorkerThreadProc`, **never** inside a hook!):
1. `g_state.shuttingDown.store(true, std::memory_order_release);`
2. `g_state.masterEnabled.store(false, std::memory_order_release);`
3. `g_state.instantMode.store(false, std::memory_order_release);`
4. Call `MH_DisableHook(MH_ALL_HOOKS)`.
5. Poll `g_state.inFlightDetours.load(std::memory_order_acquire)` in 5 ms sleeps up to `3000 ms`.
6. **If counter is STILL `> 0` after timeout:** DO NOT call `FreeLibraryAndExitThread`! Keep the DLL pinned in memory, log warning, return `errorCode: "UNLOAD_DEFERRED_THREADS_ACTIVE"` to IPC client, and exit worker cleanly. (Pinned DLL with disabled hooks is harmless; unloading mid-instruction crashes Forager.)
7. When counter == `0`, sleep an extra `100 ms` quiescence margin (lets threads executing the final `jmp`/`ret` epilogue out of the trampoline leave DLL pages completely).
8. Restore any runtime data modified (if model D/E stored carry/deadlines, clear/restore cleanly).
9. Call `MH_RemoveHook(...)` for tracked hooks → `MH_Uninitialize()`.
10. Send final `SHUTDOWN` ACK, flush/close pipe handle.
11. Call `FreeLibraryAndExitThread(g_hModule, 0)`.

---

## 6. IPC Binary Wire Protocol — Exact Contract (`FCA1`) (Phases 7 & 8)

Both C# (`Core/IPC`) and C++ (`Native/IPC`) must implement this **identical** byte layout. Do not pass raw C++ structs over the pipe (avoids x86/x64 padding/packing bugs!).

### 6.1 Pipe Name & Security

- Pipe name: `\\.\pipe\ForagerCraftingAccelerator.<PID>` (decimal PID, e.g., `ForagerCraftingAccelerator.12340`).
- Mode: duplex, byte-stream (we do our own framing), single active client instance (`nMaxInstances = 1`), local only (`PIPE_REJECT_REMOTE_CLIENTS`).
- **Security descriptor (SDDL):** allow **only** the current user SID (never `Everyone` / anonymous). Obtain current user SID via `OpenProcessToken` + `GetTokenInformation(TokenUser)` + `ConvertSidToStringSidW` (C++), format `"D:(A;;GA;;;<USER_SID>)"`, pass to `ConvertStringSecurityDescriptorToSecurityDescriptorW`. On C#, construct matching `PipeSecurity` with `WindowsIdentity.GetCurrent().User` and `PipeAccessRights.ReadWrite`.

### 6.2 Frame Header (12 bytes, Little-Endian)

| Offset | Size | Type | Field | Rule |
|---:|---:|---|---|---|
| `0` | 4 | `uint32` | `magic` | Must equal `0x46434131` (ASCII `"FCA1"` stored LE: bytes `31 41 43 46`) |
| `4` | 2 | `uint16` | `protocolVersion` | Must equal `1` |
| `6` | 2 | `uint16` | `flags` | Reserved, send `0` |
| `8` | 4 | `uint32` | `payloadLength` | UTF-8 JSON byte length. Must satisfy `1 <= payloadLength <= 65536` |
| `12` | `N` | UTF-8 bytes | `payload` | Valid UTF-8 JSON object |

**Framing rules:**
- Always read with a `ReadExact(buf, count)` loop (a single `ReadFile` / `Stream.ReadAsync` may return fewer bytes than requested!).
- Always validate header **before** allocating `payload` buffer (prevents OOM from corrupt `payloadLength = 0xFFFFFFFF`).
- Reject invalid magic / version / oversized payload → send error response (if header sane enough) or disconnect & reset pipe cleanly so a reconnect can succeed.
- Never allow a JSON parse exception to crash the injected DLL.

### 6.3 JSON Message Envelope

**Request:**
```json
{
  "requestId": 1,
  "command": "SET_MULTIPLIER",
  "pid": 12340,
  "fingerprint": "<exeSha256 or empty for HELLO>",
  "payload": { "multiplier": 10.0 }
}
```

**Response:**
```json
{
  "requestId": 1,
  "command": "SET_MULTIPLIER",
  "pid": 12340,
  "fingerprint": "<exeSha256>",
  "success": true,
  "errorCode": "",
  "errorMessage": "",
  "payload": { "appliedMultiplier": 10.0 }
}
```

### 6.4 Exact Command Table (All 11 Commands)

| Command | Request Payload | Key Response Fields |
|---|---|---|
| `HELLO` | `{ "clientVersion": "1.0.0" }` | `protocolVersion`, `dllArch`, `targetPid`, `exeSha256`, `textSha256`, `profileId`, `compatible` |
| `GET_STATUS` | `{}` | `masterEnabled`, `globalMultiplier`, `instantMode`, `hooksInstalled`, `categories[]` |
| `GET_GAME_INFO` | `{}` | `exePath`, `arch`, `peTimestamp`, `imageSize`, `exeSha256`, `textSha256`, `dataWinSha256`, `runtimeVersion`, `loadedModules[]` |
| `SET_MULTIPLIER` | `{ "multiplier": 10.0 }` | `appliedMultiplier` (reject NaN, Inf, `< 1.0`, `> max`) |
| `SET_CATEGORY_MULTIPLIER` | `{ "category": "Workbench", "enabled": true, "multiplier": null }` | `category`, `enabled`, `effectiveMultiplier` (`null` = inherit global) |
| `SET_INSTANT_MODE` | `{ "enabled": true }` | `instantMode` |
| `ENABLE_HOOK` | `{ "hookId": "all" }` or specific ID | `enabledHooks[]`, `failedHooks[]` |
| `DISABLE_HOOK` | `{ "hookId": "all" }` or specific ID | `disabledHooks[]` |
| `GET_HOOK_STATUS` | `{}` | `hooks[]`: `{ id, category, rva, signatureStatus, active, callCount, timerModel }` |
| `RESTORE` | `{}` | `restored: true`, resets multipliers to `1.0`, instant `false`, disables hooks |
| `SHUTDOWN` | `{}` | `unloading: true` (or `UNLOAD_DEFERRED_THREADS_ACTIVE` if drain barrier times out) |

### 6.5 Disconnect & Re-Attach Handling

When client disconnects (`ERROR_BROKEN_PIPE`, `ERROR_PIPE_NOT_CONNECTED`, EOF):
- Do **not** kill the DLL or remove active hooks automatically (unless the client sent `SHUTDOWN` or `RESTORE`).
- Call `DisconnectNamedPipe(hPipe)` and loop back to `ConnectNamedPipe(hPipe, ...)` so the desktop app can re-attach to the still-running game.
- Wait: make `ConnectNamedPipe` cancellable (using overlapped I/O + manual-reset stop event) so `SHUTDOWN` never hangs!

---

## 7. Built-in Memory Scanner — Hard Engineering Details (Phase 11)

### 7.1 Safe Region Enumeration (`VirtualQueryEx`)

Iterate from `lpMinimumApplicationAddress` up to `lpMaximumApplicationAddress`:
- **Include** only when **all** hold:
  - `mbi.State == MEM_COMMIT`
  - `(mbi.Protect & (PAGE_GUARD | PAGE_NOACCESS)) == 0`
  - `(mbi.Protect & (PAGE_READONLY | PAGE_READWRITE | PAGE_WRITECOPY | PAGE_EXECUTE_READ | PAGE_EXECUTE_READWRITE | PAGE_EXECUTE_WRITECOPY)) != 0`
- Advance cursor with `checkedAdd(BaseAddress, RegionSize)`; break on overflow or `RegionSize == 0`.
- Default max buffer chunk: `1 MiB` (`1024 * 1024` bytes).

### 7.2 Chunk Overlap Bug Prevention

When scanning a region in `1 MiB` chunks, a 4-byte or 8-byte value can **straddle** a chunk boundary.
- Read `chunkSize = min(remaining, 1 MiB + (valueSize - 1))`, scan starting offsets strictly in `[0, stepSize)` where `stepSize = min(remaining, 1 MiB)`.
- That guarantees every candidate starting offset is checked **exactly once**, even across boundaries.

### 7.3 Memory Efficiency for `UnknownInitialValue`

**Trap:** Storing one C# object per candidate address (`new ScanCandidate { Address = ..., Value = ... }`) for a 400 MB process consumes **>10 GB RAM** and crashes the app!

Use **compact flat storage**:
- First `UnknownInitialValue` scan: save raw byte slices per `(uintptr_t regionBase, uint32_t size, byte[] bytes)` + optional compact bitset/run-length list of active offsets.
- Subsequent refinement scans: filter in place against the previous snapshot bytes, swapping to the new live bytes only for surviving offsets, and switch to compact `(ulong address, ulong rawBits)` arrays once surviving count drops below e.g. `2,000,000`.
- UI table cap: **never** bind 500k rows directly to a WPF `DataGrid`. Keep total count + duration accurate, and display only the first `N` (e.g., `500`) rows with paging.

### 7.4 Float/Double & Pointer-Width Traps

- **Floating-point comparisons:** support epsilon tolerance (`abs(a - b) <= eps`, default `1e-4` for `Float`, `1e-7` for `Double`). For `Exact` float searches, treat `NaN` as **never equal**, and reject `NaN` from `Increased`/`Decreased`/`Between` comparisons (otherwise `!(a < b)` silently passes!).
- **Pointer type width:** always use target process pointer width (`4` bytes if target is `X86`, `8` bytes if target is `X64`), **not** `IntPtr.Size` of the x64 Desktop app!
- **Read-only default:** open scanner handle with `PROCESS_QUERY_INFORMATION | PROCESS_VM_READ`. Only reopen/request `PROCESS_VM_WRITE | PROCESS_VM_OPERATION` inside an explicit user-confirmed write action, and close/downgrade immediately after.
- **Guarded write sequence:** verify bytes written == requested length; call `VirtualProtectEx` only if region is non-writable and restore original protection in `finally`; call `FlushInstructionCache` only if region is executable.

---

## 8. Process Injection & Proxy DLL Safety (Phase 12)

### 8.1 Avoiding the Cross-Bitness `LoadLibraryW` Trap

**Huge bug to avoid:** An **x64** C# desktop app calling `GetProcAddress(GetModuleHandle("kernel32.dll"), "LoadLibraryW")` gets the **64-bit** address of `LoadLibraryW`. Passing that address to `CreateRemoteThread` inside a **32-bit x86** `Forager.exe` immediately crashes Forager!

**Clean solution:** Ship two tiny native CLI helper executables:
- `Injector.x86.exe` (loads `ForagerHook.x86.dll` into x86 `Forager.exe`)
- `Injector.x64.exe` (loads `ForagerHook.x64.dll` into x64 `Forager.exe`)

Desktop app picks the matching helper based on Phase 6 `IsWow64Process2` result and runs it with strict arguments (`--pid <pid> --dll <fullPath>`).

### 8.2 Safe Injection Sequence

1. Verify target PID exists and its executable name is `Forager.exe` (and path matches user's selected process).
2. Verify injector bitness == target bitness == hook DLL bitness.
3. Verify hook DLL exists and is readable (prefer absolute canonical path).
4. `VirtualAllocEx` (`MEM_COMMIT | MEM_RESERVE`, `PAGE_READWRITE`) for UTF-16 null-terminated DLL path bytes.
5. `WriteProcessMemory` full byte length; verify `written == byteLen`.
6. Resolve `LoadLibraryW` in matching-bitness `kernel32.dll`.
7. `CreateRemoteThread(..., loadLibraryW, remoteBuf, 0, ...)`.
8. `WaitForSingleObject(hThread, 10000)`.
   - **If timeout:** do **not** call `VirtualFreeEx` (remote thread may still read `remoteBuf`). Report timeout error honestly.
   - **If signaled:** call `VirtualFreeEx(hProcess, remoteBuf, 0, MEM_RELEASE)`.
9. **Verify success properly** (do NOT trust `GetExitCodeThread` on x64 because `DWORD` truncates 64-bit `HMODULE`!):
   - Confirm hook DLL appears in `CreateToolhelp32Snapshot(TH32CS_SNAPMODULE | TH32CS_SNAPMODULE32, pid)`.
   - Connect via Named Pipe and complete `HELLO` handshake verifying matching `targetPid`, `protocolVersion`, and `exeSha256`.
   - Only then transition UI state to `Attached`.

### 8.3 `version.dll` Proxy Rules (Fallback Only)

Only build/install a `version.dll` proxy if launcher injection is blocked:
- Before writing anything to Forager's folder, check if `version.dll` already exists.
- If it exists and is NOT our signed/hashed proxy manifest → **STOP** and report third-party conflict. Never overwrite.
- Load real system DLL explicitly from `GetSystemDirectoryW() + L"\\version.dll"` (never plain `LoadLibraryW("version.dll")`, which loops onto itself!).
- Forward **all** required standard `version.dll` exports cleanly.

---

## 9. WPF Desktop Concurrency & State Machine (Phases 13 & 14)

### 9.1 Explicit Connection State Machine

```text
NotDetected  <-->  Detected
Detected      -->  Injecting  -->  Handshaking  -->  Attached_Compatible
                                                -->  Attached_UnsupportedBuild
                                                -->  Error (back to Detected)
Attached_*    -->  Detaching  -->  Detected
Any Attached  -->  (process exited unexpectedly) --> NotDetected / Detected
```

- Start a lightweight process watcher timer (e.g., every 1–2 s, checking `Process.HasExited` / PID existence — **never** scanning memory continuously!).
- Serialize all IPC commands through a single `SemaphoreSlim(1, 1)` so rapid clicks or slider changes never interleave pipe frames.
- Debounce custom multiplier text input (`150 ms`) or apply strictly on Enter / `Apply Settings` button.
- Parse numeric multipliers using `CultureInfo.InvariantCulture` (avoid `,` vs `.` locale bugs!).
- Validate multipliers: finite, `>= 1.0`, `<= 1000.0` (show inline validation message on failure; never send `NaN`/`Infinity`/`0`/`-1` over IPC).
- Throttle memory scanner `IProgress<ScanProgress>` updates to ~10 Hz on the UI thread.

### 9.2 Revert-on-Failure Rule for Toggles

When user clicks a category toggle or `Instant Crafting`:
1. Send IPC command (`SET_CATEGORY_MULTIPLIER` / `SET_INSTANT_MODE`).
2. Wait for response.
3. Update bound confirmed state **from response payload only**.
4. If IPC fails or times out, leave toggle at its last confirmed native value and show a clear error toast.

---

## 10. Atomic File Ops & Backup Integrity (Phases 6 & 17)

- Write config/profile/manifest files atomically: write to `<path>.tmp`, flush to disk, then `File.Move(tmp, path, overwrite: true)`.
- Backup manifest JSON: `{ originalPath, backupPath, createdUtc, originalSha256, sizeBytes }`.
- Restore sequence: verify backup file exists → compute backup SHA-256 → must match `originalSha256` (refuse restore if tampered/corrupt!) → copy to temp beside target → verify temp hash → atomic move.
- Hard rule: never touch Forager save files.

---

## 11. Testing Traps & Verification Guide (Phases 15 & 16)

### 11.1 Mandatory Unit Tests (`Core.Tests` & `Native.Tests`)

- **Multiplier math:** `1×`, `2×`, `5×`, `10×`, `25×`, `50×`, `100×`, fractional custom (`2.5×`), invalid (`0`, `-5`, `NaN`, `Inf`, `1e9`).
- **Timer models A–E:** verify Model C never double-divides on repeated ticks; Model D stays monotonic when dropping `10× → 2×`; Model E fractional accumulator delivers average `M` ticks/step and stops cleanly at `0`.
- **IPC framing:** valid round-trip, partial 1-byte chunked reads, bad magic, bad version, `payloadLength = 0`, `payloadLength > 65536`, invalid UTF-8, missing JSON fields, non-finite numbers (`1e309`).
- **Signature scanner:** 0 matches, 1 exact match, 1 wildcard match, 2 matches (must return `AmbiguousMatches`!), pattern longer than `.text`, pattern right at end of `.text` (boundary off-by-one test!).
- **Profile matcher:** exact match passes; single-bit flip in exe hash, `.text` hash, or wrong arch fails.
- **Scanner chunk overlap:** place a known 4-byte/8-byte value strictly straddling the `1 MiB` chunk boundary and assert it is found **exactly once**.
- **Atomic concurrency (C++):** spawn multiple reader threads simulating hook hot path while writer thread toggles multipliers/instant/categories — verify zero crashes/tearing.

### 11.2 Honest Live Benchmark Math (Frame Granularity Trap)

In a 60 FPS GameMaker game (`16.67 ms` per frame):
- A `1.0 s` craft at `100×` theoretically takes `10 ms`, which **cannot** finish faster than 1 frame (`~16.7 ms`), and queue transitions may add 1 frame per item.
- When reporting `docs/TESTING.md`, compute both **expected ideal time** and **frame-quantized floor (`max(ideal, 1/fps)`)**, and record actual repeated-trial mean + min/max honestly.

---

## 12. Quick Phase-to-Section Lookup (For Helium Medium)

| Working On | Read Before Writing Code |
|---|---|
| Phases 0–2 (Env, Recon, Research) | §0, §1.1–1.4 |
| Phases 3–4 (YYC RE & Timers) | §0.2, §2.1–2.4 |
| Phase 5 (Scaffold & CMake) | §0.3, §8.1 |
| Phase 6 (Detection & Profiles) | §1.1–1.4, §3, §10 |
| Phase 7 (Core IPC & Config) | §6.1–6.5, §9.1 |
| Phase 8 (Native Foundations) | §3, §4, §5.1–5.3, §6.1–6.5 |
| Phases 9–10 (Hooks & Engine) | §0.1, §2.1–2.4, §5.2–5.3 |
| Phase 11 (Memory Scanner) | §7.1–7.4 |
| Phase 12 (Injector & Attach) | §1.3, §8.1–8.3 |
| Phases 13–14 (WPF Desktop UI) | §0.5–0.6, §9.1–9.2 |
| Phases 15–16 (Tests & Live Game) | §0.7, §11.1–11.2 |
| Phase 17 (Packaging & Release) | §10, §0.7–0.8 |
