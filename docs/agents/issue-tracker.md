# Issue tracker: Forgejo

Issues and specs for this repo live as issues on the self-hosted Forgejo instance at `https://git.nrth.xyz/ozoku/NexusClash`. Use the [`fj`](https://codeberg.org/forgejo-contrib/forgejo-cli) CLI (forgejo-cli) for all operations. Do not use `gh`; it cannot reach this host.

`fj` infers the repo from `git remote -v` (`origin` → `git.nrth.xyz/ozoku/NexusClash`) when run inside the clone. Check auth with `fj whoami`.

## Conventions

- **Create an issue**: `fj issue create "<title>" --body-file <file>` (or `--body "..."` for one-liners). Write multi-line bodies to a temp file with a heredoc first. Always pass `--body` or `--body-file`; otherwise `fj` opens an editor. `fj issue create` cannot set labels, so apply them in a second step (below).
- **Read an issue**: `fj issue view <n>` (title and body), then `fj issue view <n> comments` for the comment thread.
- **List issues**: `fj issue search --state open` with `--labels "<label>"` to filter, `--state closed|all` for other states, and `--all` to skip pagination. The output is plain text, not JSON. Read individual issues with `fj issue view` to get their bodies.
- **Make an issue a sub-issue of a parent**: Forgejo has no native sub-issues. Put `Part of #<parent>` at the top of the child body, and add the child to a task list (`- [ ] #<child>`) in the parent body with `fj issue edit <parent> body`.
- **Blocking**: Forgejo's **native issue dependencies**, which show in the UI. Add an edge with `fj issue depend add <child> <blocker> [<blocker>...]`, and remove one with `fj issue depend remove <child> <blocker>`. Also put a `Blocked by: #<n>, #<n>` line at the top of the child body so the edge is visible in plain text. A ticket is unblocked when every blocker is closed.
- **Count open blockers**: `fj issue depend list <n>`, then check each listed blocker's state with `fj issue view`. If any is still open, the ticket is blocked.
- **Comment on an issue**: `fj issue comment <n> "<body>"`, or `fj issue comment <n> --body-file <file>` for multi-line comments.
- **Apply / remove labels**: `fj issue edit <n> labels --add "<label>"` / `--rm "<label>"`. Labels are scoped and exclusive (see `triage-labels.md`), so adding a `Status/...` label replaces the previous one. A label must exist before you can apply it. Create a missing one with `fj repo labels create "<Scope>/<Name>" <hex-color> -d "<description>" --exclusive`.
- **Close**: `fj issue close <n> --with-msg "<explanation>"` posts the comment and closes the issue in one step.
- **Assign**: `fj issue assign <n> ozoku` / `fj issue unassign <n> ozoku`.

File issues only into `ozoku/NexusClash` (or another repo the user owns on this host). Never file into `mattpocock/skills`.

## Pull requests as a triage surface

**PRs as a request surface: no.** _(Set to `yes` if this repo treats external PRs as feature requests; `/triage` reads this flag.)_

When set to `yes`, PRs run through the same labels and states as issues, using the `fj pr` equivalents (`fj pr view`, `fj pr comment`, `fj pr edit <n> labels`, `fj pr close`). Forgejo shares one number space across issues and PRs, so a bare `#42` may be either: try `fj pr view 42` and fall back to `fj issue view 42`.

## When a skill says "publish to the issue tracker"

Create a Forgejo issue with `fj issue create`, then apply its labels with `fj issue edit <n> labels --add`.

## When a skill says "fetch the relevant ticket"

Read it as in **Read an issue** above.

## Wayfinding operations

Used by `/wayfinder`. The **map** is a single issue with **child** issues as tickets. Wayfinder labels follow the repo's `Scope/Name` format. Create any that are missing with `fj repo labels create` (`Wayfinder/Map` non-exclusive; the type labels `--exclusive`).

- **Map**: a single issue labelled `Wayfinder/Map`, holding the Notes / Decisions-so-far / Fog body.
- **Child ticket**: an issue with `Part of #<map>` at the top of its body, listed in a task list in the map body. Its type label is one of `Wayfinder/Research`, `Wayfinder/Prototype`, `Wayfinder/Grilling`, or `Wayfinder/Task`. Once claimed, the ticket is assigned to the driving dev.
- **Blocking**: see **Blocking** under Conventions.
- **Frontier query**: list the map's open children (`fj issue search --state open --labels ...`, scoped to the map's task list). Drop any with an open blocker (see **Count open blockers**) or an assignee. The first one in map order wins.
- **Claim**: `fj issue assign <n> ozoku`, the session's first write.
- **Resolve**: `fj issue comment <n> "<answer>"`, then `fj issue close <n>`, then append a context pointer (gist + link) to the map's Decisions-so-far.
