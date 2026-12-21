# Crafting Lifecycle & Timer Discovery Report

> **Honesty Rule:** Static string/disassembly leads are clearly separated from dynamically verified timers. Because Ghidra, x32dbg, and a live test-save session are not yet active, every timer entry below is marked `PENDING_DYNAMIC_AND_GHIDRA_VERIFICATION` until verified in-game against a **test save copy**.

## 1. 9-Stage Production Lifecycle Template (Step 4.1)

Every supported crafting system must be traced through all 9 stages before any hook is approved:

| Stage | Description | Verification Question |
|---:|---|---|
| 1 | Crafting begins | Which UI/script event initiates production? |
| 2 | Required resources checked | Where are input item counts validated? |
| 3 | Resources consumed | Are inputs deducted on start or on completion? |
| 4 | Duration/timer initialized | What variable/field stores duration or deadline? |
| 5 | Progress updated | Which function/line increments or decrements progress each step? |
| 6 | Completion evaluated | Exact comparison (`>=`, `==`, `<= 0`)? |
| 7 | Resulting item produced | Which routine spawns/awards the output item? |
| 8 | Queue advances | How is the completed slot popped or decremented? |
| 9 | Next item begins | Does next item start same frame or next step? |

### False-Positive Timer Rejection Checklist
A candidate is **NOT** approved until all 7 checks pass:
1. Changes while crafting one known item.
2. Stops changing when crafting pauses/finishes or game pauses.
3. Resumes changing when crafting starts again.
4. Scales proportionally for a different-duration recipe.
5. Modifying it alters **actual item completion moment**, not just UI visuals (`craftingTimerVisual` is explicitly suspect!).
6. Scope confirmed: per-station instance vs shared/global.
7. Non-crafting systems (movement, combat, day/night) remain at `1×`.

## 2. Guided Dynamic Timer Discovery Workflow (Step 4.2)

Always execute on a **dedicated test save copy** (never the user's primary save):

1. **Idle Baseline:** Load test save with zero active crafting; capture initial snapshot (`UnknownInitialValue`).
2. **Start Single Item:** Queue **1** known recipe on **1** target station.
3. **Timed Wait & Refine:** Wait a fixed interval (e.g., 1–2 seconds), capture snapshot, refine `Increased` / `Decreased` / `Changed` values across `Float`, `Double`, `Int32`, `Int64`, `UInt32`, `UInt64`, and `Pointer` (4-byte x86).
4. **Pause Check:** Pause game (or wait for completion) and confirm candidate stops changing (`Unchanged`).
5. **Resume Check:** Resume / start second craft and confirm candidate resumes changing.
6. **Recipe Duration Check:** Craft a slower recipe and confirm range/rate differs from the first recipe.
7. **Scope Check:** Start a second identical station and verify whether the candidate is per-instance (two distinct addresses) or global (one shared address).
8. **Write-Trace Check:** Attach hardware write breakpoint (x32dbg / Cheat Engine "Find out what writes to this address") to capture the **exact `.text` RVA** updating the authoritative timer.
9. **Static Cross-Check:** Confirm in Ghidra that the write RVA belongs to the expected routine (`HandleCrafting`, `HandleQueue`, `obj*_Step_0`, etc.) and reject visual-only copies (e.g., `craftingTimerVisual`).

## 3. Workbench & General Station Crafting (Step 4.3)

- **Observed Objects & Events (from `Forager.exe` `.rdata`):**
  - `objCarpentryStation`: `Create_0`, `PreCreate_0`, `Other_10`, `Other_11`, `Step_0`
  - `objSewingStation`: `Create_0`, `PreCreate_0`, `Other_10`, `Other_11`, `Step_0`
  - `objCookpot`: `Create_0`, `PreCreate_0`, `Other_10`, `Other_11`, `Step_0`
  - `objCauldron`: `Create_0`, `PreCreate_0`, `Other_10`, `Other_11` *(no `Step_0`)*
  - `objInscriptionTable`: `Create_0`, `PreCreate_0`, `Other_10`, `Other_11` *(no `Step_0`)*
- **Shared Script Lead:** `gml_Script_HandleCrafting` (Entry **`RVA 0x000AB790`**)
- **Variable Name Leads in `.rdata` (unverified until traced):** `craftingTime`, `craftingTimer`, `craftingTimerTarget`, `craftingTimerVisual`, `craftingInstance`
- **Status:** `STATIC_CANDIDATE` / `PENDING_DYNAMIC_AND_GHIDRA_VERIFICATION`
- **Next Check:** Confirm in Ghidra/x32dbg whether all workbench stations call `HandleCrafting` with `self` = station instance, and separate `craftingTimer` (logic) from `craftingTimerVisual` (UI).

## 4. Forge & Furnace Production (Step 4.4)

- **Observed Objects & Events (from `Forager.exe` `.rdata`):**
  - `objForge`: `Create_0`, `PreCreate_0`, `Other_10`, `Other_11`, `Step_0`
  - `objFurnace`: `Create_0`, `PreCreate_0`, `Other_7`, `Other_10`, `Other_11`, `Step_0`
- **Notable Observation:** Both have `Step_0` (active tick loop) and `Other_10`/`Other_11` (user events, typically interact/update). `objFurnace` also has `Other_7` (Animation End).
- **Shared Script Lead:** `gml_Script_HandleCrafting` (Entry **`RVA 0x000AB790`**) — verify whether `objForge`/`objFurnace` route through it or maintain independent timers.
- **Status:** `STATIC_CANDIDATE` / `PENDING_DYNAMIC_AND_GHIDRA_VERIFICATION`

## 5. Factory & Industrial Production (Step 4.5)

- **Observed Objects & Events (from `Forager.exe` `.rdata`):**
  - `objFactory`: `Create_0`, `PreCreate_0`, `Other_7`, `Other_10`, `Other_11`, `Step_0`
  - `objPowerPlant`: `CleanUp_0`, `Create_0`, `PreCreate_0`, `Other_10`, `Other_11`, `Step_0`
- **Notable Observation:** `objFactory` mirrors `objFurnace`'s exact event set (`Other_7` + `Other_10` + `Other_11` + `Step_0`). Verify whether `objPowerPlant` modifies crafting speed multipliers globally/locally in-game — if so, our hook must remain compatible with in-game Power Plant buffs without corrupting base rates.
- **Status:** `STATIC_CANDIDATE` / `PENDING_DYNAMIC_AND_GHIDRA_VERIFICATION`

## 6. Automated Production Structures (Step 4.6)

Distinct `Handle*` scripts were discovered in `Forager.exe` `.rdata`, strongly suggesting **separate routines** from `HandleCrafting`:

| Structure | Object Events | Dedicated Script Lead | Script Xref / Entry RVA |
|---|---|---|---|
| Bank | `Alarm_0`, `Create_0`, `Destroy_0`, `Draw_0`, `Other_10`, `Other_11`, `Step_0` | `gml_Script_HandleBanks` | Entry `0x000B3310` |
| Fish Trap | `Create_0`, `Draw_0`, `Other_10`, `Other_11`, `Step_0` | `gml_Script_HandleFishTraps` | Xref `0x000B198F` |
| Miner | `Create_0`, `Draw_0`, `PreCreate_0`, `Step_2` | `gml_Script_HandleMiners` | Xref `0x000B5DA0` |
| Mining Rod | `Alarm_1`, `CleanUp_0`, `Create_0`, `Draw_0`, `Other_10`, `Other_11`, `Other_13`, `Step_0`, `Step_2` | `gml_Script_HandleMiningRods` | Xref `0x000B81D0` |
| Ballista | `Alarm_0`, `Create_0`, `Draw_0`, `Other_10`, `Other_11`, `Step_0` | `gml_Script_HandleBallistas` | Xref `0x000BAFCF` |
| Quarry | `Create_0`, `Other_10`, `Step_0` | *(none matched; verify in Ghidra)* | — |
| Droid | `Alarm_0`, `Alarm_1`, `Collision_*`, `Create_0`, `Draw_0`, `Other_10`, `Step_2` | *(none matched; verify in Ghidra)* | — |

- **Notable Observation:** `objBank`, `objMiningRod`, `objBallista`, and `objDroid` all contain GameMaker `Alarm_*` events — check specifically for **Model E (frame-based alarm counter)** alongside `timerCurrent`/`timerMax` variables.
- **Status:** `STATIC_CANDIDATE` / `PENDING_DYNAMIC_AND_GHIDRA_VERIFICATION`

## 7. Queued Crafting Operations (Step 4.7)

- **Dedicated Script Leads:**
  - `gml_Script_HandleQueue` (Entry **`RVA 0x004279C0`**)
  - `gml_Script_AddToQueue` (Xref `RVA 0x004288A9`)
  - `gml_Script_ItemIsBeingCrafted` (Xref `RVA 0x002BE1FC`)
- **Variable Name Leads in `.rdata`:** `queue`, `queued`, `queue_id`, `craftingTimer`, `craftingTimerTarget`
- **Key Risk to Verify:** Check whether `HandleQueue` pops the completed item and starts the next item on the **same step** or **next step**. Under **Instant Crafting**, complete at most **1 item per step** by default unless verified single-tick queue looping is proven safe against resource/inventory duplication.
- **Status:** `STATIC_CANDIDATE` / `PENDING_DYNAMIC_AND_GHIDRA_VERIFICATION`

## 8. Scaling & Instant-Mode Verification Matrix (Step 4.8)

| Category | Primary Script/Event Lead | Suspected Scope | Candidate Timer Model (to confirm in Ghidra/Live) | Planned Safe Instant-Mode Trigger | Verification State |
|---|---|---|---|---|---|
| Workbench | `HandleCrafting` (`0x000AB790`) | Shared across stations | Model A (`craftingTimer` → `craftingTimerTarget`) or Model B | Set authoritative timer to exact completion boundary once/job | `PENDING_VERIFICATION` |
| Forge & Furnace | `HandleCrafting` / `objForge_Step_0` / `objFurnace_Step_0` | Shared or per-object | Model A or B (verify `Other_7` interaction) | Same as above; preserve animation/queue state | `PENDING_VERIFICATION` |
| Industrial | `objFactory_Step_0` / `objPowerPlant_Step_0` | Shared or per-object | Model A or B (preserve Power Plant buff) | Same as above; do not override Power Plant multiplier | `PENDING_VERIFICATION` |
| Automated | `HandleBanks` (`0x000B3310`), `HandleFishTraps`, `HandleMiners`, `HandleMiningRods`, `HandleBallistas` | Dedicated per-type scripts | Model A/B/E (fractional accumulator for `Alarm_*`) | Advance timer/alarm to `0` once per cycle | `PENDING_VERIFICATION` |
| Queues | `HandleQueue` (`0x004279C0`) | Shared queue helper | Handoff / pop logic | Complete **1 item/step** default to prevent infinite loops | `PENDING_VERIFICATION` |

> **Gate Before Phase 9:** No production hook may be enabled in `profiles/forager/*.json` (`verified: true`) until its corresponding row above moves from `PENDING_VERIFICATION` to `DYNAMIC_VERIFIED` using Ghidra + a live **test save copy**.
