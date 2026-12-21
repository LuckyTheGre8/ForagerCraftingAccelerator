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
