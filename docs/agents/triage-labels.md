# Triage Labels

The skills speak in terms of five canonical triage roles. This file maps those roles to the actual label strings used in this repo's issue tracker (GitHub Issues, at github.com/ozokuz/NexusClash).

| Label in mattpocock/skills | Label in our tracker    | Meaning                                  |
| -------------------------- | ----------------------- | ---------------------------------------- |
| `needs-triage`             | `Status/Needs Triage`   | Maintainer needs to evaluate this issue  |
| `needs-info`               | `Status/Need More Info` | Waiting on reporter for more information |
| `ready-for-agent`          | `Status/Ready for Agent` |Fully specified, ready for an AFK agent  |
| `ready-for-human`          | `Status/Ready for Human` |Requires human implementation            |
| `wontfix`                  | `Reviewed/Won't Fix`    | Will not be actioned                     |

When a skill mentions a role (e.g. "apply the AFK-ready triage label"), use the corresponding label string from this table.

Labels in this repo are **scoped by name**: `Scope/Name`, and an issue carries at most one label per scope. GitHub has no exclusive labels, so keep that rule by hand: when you add a `Status/...` label, remove the issue's other `Status/...` label in the same command (`gh issue edit <n> --add-label "Status/Ready for Agent" --remove-label "Status/Needs Triage"`). The same holds for `Reviewed/...`. When you need a label that doesn't exist yet, create it in the same `Scope/Title Case` format.

Edit the "Label in our tracker" column to match whatever vocabulary you actually use.
