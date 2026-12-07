# Gravebound — Shared Agent Handoff & Status

> **Both `Antigravity` (cloud) and `claude-local` (local Ollama `qwen2.5-coder:7b`) MUST read this file at the start of every session and update the Handoff Log before finishing.**

---

## 1. Current Repository & Branch State

- **Active Branch**: `feat/m4-zones-menu-finale` (HEAD at last cloud pause: `4f71d89`)
- **Open PR**: **PR #18** (`feat/m4-zones-menu-finale` -> `main`) — **DO NOT MERGE OR DELETE YET** (has open gate blockers below).
- **`main` Branch**: `c59c8d5` (stable, verified M1–M4a: Hub, Quests, NPCs, Trade, 4 GDD Skills, Items/Loot Pillars, CC0 Audio, 7 Enemy Archetypes, Horn & Mor-Gul Bosses).
- **Tech Stack**: Godot 4.7.2 Mono / .NET 8 / Jolt Physics (`Gravebound.sln`).
- **Build Command**: `dotnet build Gravebound.sln --no-restore`
- **Test Command**: `dotnet test` (keep test additions minimal; do NOT write hundreds of tests).

---

## 2. What Is Safe for `claude-local` (`qwen2.5-coder:7b`) vs Reserved for Antigravity

### Safe, Scoped Tasks for `claude-local` (pick 1 small task at a time)
1. **`docs/ASSET_CREDITS.md` update** (trivial/safe):
   - Add a credit row for `LiberationSans` / `LiberationSerif` fonts (`assets/ui/fonts/OFL.txt`, SIL Open Font License 1.1).
2. **`scripts/npc/MerchantNPC.cs` prop attachment fix** (1-file surgical fix, ~lines 249-257):
   - Problem: `NpcPropHand` (`BoneAttachment3D`) is added via `AddChild(handSlot)` BEFORE setting `UseExternalSkeleton`/`ExternalSkeleton`, causing NPC held props (staff/axe/potion) to sit at `Y=0` on the ground.
   - Fix: Attach `handSlot` directly as a child of `skel` (`skel.AddChild(handSlot)` with `UseExternalSkeleton = false`). Run `dotnet build Gravebound.sln --no-restore` after editing.
3. **Small UI / Dialogue / Lore / Scene polish** (e.g. text, tooltips, minor layout tweaks, `Ghoul.tscn` / `DummyEnemy.cs` if carefully scoped to 1 edit + `dotnet build`).

### Reserved for Antigravity / Cloud Team (DO NOT attempt with 7B local model)
1. **CRITICAL `GCHandle` lifecycle crash on PR #18**:
   - During full 4-zone E2E run + `EndingScreen.ContinueExploring()` / `Ashgraves`, `.NET` GC finalization hits `SwapGCHandleForType` / `SetGodotObjectPtr` (`Handle is not initialized`) and exit-134 `gchandle.is_released()`. Suspected area: `GameManager._itemCache` / cached `Resource` lifecycle across scene switches.
2. **PR #18 Re-Audit, Merge to `main`, and Milestone 5 (`M_FINAL`)** full headless Package A verification.

---

## 3. Handoff Log (Newest First)

### [2026-12-04] Antigravity (`/teamwork` — Graceful Pause at 8% Weekly Quota)
- **Branch**: `feat/m4-zones-menu-finale` (`4f71d89`, PR #18 open)
- **Merged to `main`**: `M_R1` (`dc2effb`), `M_CORE` (PR #15 `1edf7be`), `M_COMBAT_ITEMS` (PR #16 `88f3b64`), `M4A_ENEMIES_BOSSES` (PR #17 `c59c8d5`).
- **Built on `feat/m4-zones-menu-finale`**: `MainMenu`, `EndingScreen`, `RunicObelisk`+`ObeliskUI`, `LorePedestal`, `QuestPickupNode`, `FloorTrap`, `EmberGate`, `OlgerdConfessionTrigger`, `DeathOverlay`, and all 4 Package A zones (`HubOakhaven`, `Ashgraves`, `LostCatacombs`, `ObsidianNecropolis`).
- **Verification**: `dotnet build` (`0W/0E`), `dotnet test` (`95/95`).
- **Next**: Fix the 3 blockers in Section 2 (`GCHandle` crash, `MerchantNPC.cs` `NpcPropHand`, `Ghoul` mesh, `ASSET_CREDITS.md` `OFL.txt`) before merging PR #18. Detailed cloud orchestrator notes are in `.agents/teamwork/teamwork_orchestrator_1/RESUME_HANDOFF.md`.
