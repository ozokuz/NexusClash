# Contributing to NexusClash

Playtesting, bug reports, ideas, art and code are all welcome. For playtesting and bug reports, open an issue that says what you did, what happened and what you expected, with the match's mode, world, Factions and seed if you know them.

The rest of this page is for code and art.

## Before your first pull request

1. **Settle the terms.** The owner may sell the game one day, so every contributor signs a short agreement about their work first. Ask for it. Nothing is merged without it.
2. **Claim a ticket.** Most open issues are already built and stay open until `main` catches up, so an open issue isn't a free one. Comment on the issue you want, or ask for one, and wait for a yes.

## Set up

Install what the [README](README.md#play-it-from-source) lists, plus [uv](https://docs.astral.sh/uv/), which brings its own Python.

1. Fork the repository **with all its branches**: on GitHub, untick "Copy the `main` branch only". `gh repo fork` copies them all by default.
2. Clone your fork, then add this repository as `upstream`:

   ```sh
   git remote add upstream https://github.com/ozokuz/NexusClash.git
   git fetch upstream
   git switch -c fix/my-change upstream/integration/all
   ```

3. Set `GODOT_BIN` to the full path of your Godot 4.7.2 .NET executable. On Windows, use the one whose name ends in `_console.exe`:

   ```powershell
   $env:GODOT_BIN = "C:\Tools\Godot\Godot_v4.7.2-stable_mono_win64_console.exe"
   ```

4. Prepare the checkout. This imports both Godot projects and builds everything:

   ```sh
   uv run tools/setup_worktree.py
   ```

The tools are written for Windows and Linux, but lately they have only been used on Linux. If something fails on Windows, open an issue; it may well be our fault.

## Make the change

- One ticket for each branch and pull request. Keep other clean-ups out of it.
- Follow [CODING_STANDARDS.md](CODING_STANDARDS.md), and use the words in [GLOSSARY.md](GLOSSARY.md).
- Commit messages look like `fix(sim): what changed`.
- For a new idea, or a change in how the game plays or looks, ask first.
- Match traces are recordings that show whether play has changed. If `MatchTraceTests` fails after a refactor, fix the refactor. Record new ones only when the change is intended, and say so in the pull request.

While you work, run only the tests you need:

```sh
uv run tools/run_tests.py --suite simulation --filter "FullyQualifiedName~SomeTests"
```

Commit, then run the whole check once before you open the pull request. It needs about 9 GB of free memory:

```sh
uv run tools/check.py
```

## Send it

Push to your fork and open a pull request **to `integration/all`**, not to `main`.

If the push fails while uploading LFS files, you are sending files that are already on our server. Push again without them:

```sh
GIT_LFS_SKIP_PUSH=1 git push        # Linux
$env:GIT_LFS_SKIP_PUSH = 1; git push   # Windows PowerShell
```

If you added or changed LFS files yourself (`.blend` files and concept art, see `.gitattributes`), say so in the pull request. Only the owner can upload those, so send them another way.

Tests for forks run on GitHub's machines. The owner has to approve the first run, and decides what is merged and when.

## Working with AI agents

That's fine; most of this project is made that way.

- Have your agent read [AGENTS.md](AGENTS.md) first. Its notes on Forgejo and on the owner's own machines don't apply to you.
- You answer for what you send. Read it, run it and play it before you open the pull request.
- Say in the pull request which parts an agent made.
- Agents must not merge, change other people's issues or comment on them unasked.
- Agents have deleted people's files before. Let yours delete recursively only in folders it made itself.
