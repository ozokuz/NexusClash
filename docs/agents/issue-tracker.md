# Issue tracker: GitHub

Issues and specs for this repo live as GitHub issues at `https://github.com/ozokuz/NexusClash`. Use the `gh` CLI for all operations.

`gh` infers the repo from `git remote -v` (`origin` → `github.com/ozokuz/NexusClash`) when run inside the clone. Check auth with `gh auth status`.

## Conventions

- **Create an issue**: `gh issue create --title "<title>" --body-file <file>` (or `--body "..."` for one-liners). Write multi-line bodies to a temp file with a heredoc first. Always pass `--body` or `--body-file`; otherwise `gh` opens an editor. Add labels in the same command with `--label "<label>"`.
- **Read an issue**: `gh issue view <n>` (title and body), then `gh issue view <n> --comments` for the comment thread. Add `--json title,body,labels,state` for machine-readable output.
- **List issues**: `gh issue list --state open` with `--label "<label>"` to filter, `--state closed|all` for other states, and `--limit <n>` to see more than the default 30.
- **Make an issue a sub-issue of a parent**: GitHub's **native sub-issues**. Look up the child's issue id (`gh api repos/{owner}/{repo}/issues/<child> --jq .id`), then `gh api repos/{owner}/{repo}/issues/<parent>/sub_issues -X POST -F sub_issue_id=<id>`. List them with `gh api --paginate repos/{owner}/{repo}/issues/<parent>/sub_issues`. Also put `Part of #<parent>` at the top of the child body so the link is visible in plain text.
- **Blocking**: GitHub's **native issue dependencies**, which show in the UI. Look up the blocker's issue id as above, then add an edge with `gh api repos/{owner}/{repo}/issues/<child>/dependencies/blocked_by -X POST -F issue_id=<blocker id>`, and remove one with `gh api repos/{owner}/{repo}/issues/<child>/dependencies/blocked_by/<blocker id> -X DELETE`. Also put a `Blocked by: #<n>, #<n>` line at the top of the child body so the edge is visible in plain text. A ticket is unblocked when every blocker is closed.
- **Count open blockers**: `gh api --paginate repos/{owner}/{repo}/issues/<n>/dependencies/blocked_by --jq '.[] | select(.state == "open") | .number'`. If it prints anything, the ticket is blocked.
- **Comment on an issue**: `gh issue comment <n> --body "<body>"`, or `--body-file <file>` for multi-line comments.
- **Apply / remove labels**: `gh issue edit <n> --add-label "<label>"` / `--remove-label "<label>"`. Labels are scoped by name but GitHub doesn't enforce exclusivity (see `triage-labels.md`), so remove the old `Status/...` label when adding a new one. A label must exist before you can apply it. Create a missing one with `gh label create "<Scope>/<Name>" --color <hex> --description "<description>"`.
- **Close**: `gh issue close <n> --comment "<explanation>"` posts the comment and closes the issue in one step.
- **Assign**: `gh issue edit <n> --add-assignee ozokuz` / `--remove-assignee ozokuz`.

`gh api` fills in `{owner}` and `{repo}` from the current clone. File issues only into `ozokuz/NexusClash` (or another repo the user owns). Never file into `mattpocock/skills`.

## Pull requests as a triage surface

**PRs as a request surface: no.** _(Set to `yes` if this repo treats external PRs as feature requests; `/triage` reads this flag.)_

When set to `yes`, PRs run through the same labels and states as issues, using the `gh pr` equivalents (`gh pr view`, `gh pr comment`, `gh pr edit <n> --add-label`, `gh pr close`). GitHub shares one number space across issues and PRs, so a bare `#42` may be either: try `gh pr view 42` and fall back to `gh issue view 42`.

## When a skill says "publish to the issue tracker"

Create a GitHub issue with `gh issue create`, passing its labels with `--label`.

## When a skill says "fetch the relevant ticket"

Read it as in **Read an issue** above.

## Wayfinding operations

Used by `/wayfinder`. The **map** is a single issue with **child** issues as tickets. Wayfinder labels follow the repo's `Scope/Name` format. Create any that are missing with `gh label create`.

- **Map**: a single issue labelled `Wayfinder/Map`, holding the Notes / Decisions-so-far / Fog body.
- **Child ticket**: a native sub-issue of the map with `Part of #<map>` at the top of its body. Its type label is one of `Wayfinder/Research`, `Wayfinder/Prototype`, `Wayfinder/Grilling`, or `Wayfinder/Task`. Once claimed, the ticket is assigned to the driving dev.
- **Blocking**: see **Blocking** under Conventions.
- **Frontier query**: list the map's open sub-issues (`gh api --paginate repos/{owner}/{repo}/issues/<map>/sub_issues --jq '.[] | select(.state == "open")'`). Drop any with an open blocker (see **Count open blockers**) or an assignee. The first one in map order wins.
- **Claim**: `gh issue edit <n> --add-assignee ozokuz`, the session's first write.
- **Resolve**: `gh issue comment <n> --body "<answer>"`, then `gh issue close <n>`, then append a context pointer (gist + link) to the map's Decisions-so-far.

## History

Issues #1–#25 were moved from the earlier Forgejo repo at git.nrth.xyz/ozoku/NexusClash with the same numbers. The Forgejo repo is now a mirror that runs CI (see **CI** in `AGENTS.md`); don't file or update issues there.
