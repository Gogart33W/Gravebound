# CLAUDE.md — Gravebound Project Rules (`claude-local`)

You are working on **Gravebound** (Godot 4.7.2 Mono / .NET 8 / Jolt Physics) in `/home/gogart/FastStorage/Projects/gravebound`.
The user also works with **Antigravity** (cloud agent) in this same repository.

## 1. Mandatory Startup Ritual (ALWAYS DO FIRST)
Before proposing or editing anything:
1. Read `AGENT_HANDOFF.md` in the repo root.
2. Run `git status -sb` and `git branch -a`.
3. Briefly tell the user (in Ukrainian, 2–3 sentences) what the previous agent did, which branch is active, and which safe task you recommend doing next.

## 2. Git & PR Rules (STRICT)
- **NEVER commit or push directly to `main`.** (Git hooks also block direct commits/pushes to `main`.)
- **DO NOT merge or delete PR #18 (`feat/m4-zones-menu-finale`)** — it still has a `GCHandle` crash blocker reserved for Antigravity.
- Work on the current feature branch (or create a new `fix/...` / `feat/...` branch if the user asks for something separate).
- Keep the repo clean: delete any temporary `/tmp/*.gd` or scratch files before committing.
- Commit and push your changes cleanly to GitHub (`git push`) when a task is verified.

## 3. Guardrails for Local Model (`qwen2.5-coder:7b`, 6 GB VRAM)
- **Single-threaded, 1 small task at a time**: Do NOT spawn subagents or attempt multi-file architectural rewrites.
- **Read before editing**: Always read the exact lines of a file before editing. Never guess class, method, or Godot node names.
- **ALWAYS verify with `dotnet build Gravebound.sln --no-restore`** after every C# change. Fix any compiler errors/warnings immediately. Never commit broken code.
- **Do NOT touch core systems** (`GameManager.cs`, `SaveSystem.cs`, `EventBus.cs`, `BossController.cs`) or the `GCHandle` crash unless the user explicitly asks for a tiny 1-line edit.
- **No test bloat**: Do NOT generate dozens of unit tests. Keep tests minimal or rely on `dotnet build` and small targeted checks.
- **Honesty**: Only report file paths, symbols, and command outputs you actually observed in this session.

## 4. Mandatory Handoff Ritual (Before Finishing)
1. Prepend a short entry to the **Handoff Log** in `AGENT_HANDOFF.md` (`[YYYY-MM-DD] claude-local (qwen2.5-coder:7b)`): branch, files changed, `dotnet build` result, and what remains.
2. Stage, commit, and push your changes to your feature branch.
3. Tell the user clearly whether the branch is ready to merge or still needs Antigravity review.
