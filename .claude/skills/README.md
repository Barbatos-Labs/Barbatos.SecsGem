# Barbatos.SecsGem skills

Claude Code finds each `<name>/SKILL.md` here when it opens the repository. It lists the
descriptions and loads a body when a task calls for it. There are three kinds, for three readers.

## For applications that use the packages: `barbatos-secsgem-*`

They are part of the product, and distributed with the repository.

| Skill | Covers |
| --- | --- |
| [`barbatos-secsgem-setup`](barbatos-secsgem-setup/SKILL.md) | Equipment or host, packages, the link's settings, disposing. The entry; it leads to the others |
| [`barbatos-secsgem-equipment`](barbatos-secsgem-equipment/SKILL.md) | The machine: model, events, alarms, commands, spooling |
| [`barbatos-secsgem-host`](barbatos-secsgem-host/SKILL.md) | The host: reports, data, commands, recipes |
| [`barbatos-secsgem-messages`](barbatos-secsgem-messages/SKILL.md) | Items, ownership, custom messages, conversion, mapping, the catalogue |
| [`barbatos-secsgem-gem300`](barbatos-secsgem-gem300/SKILL.md) | Carriers, wafers, jobs and their joins |
| [`barbatos-secsgem-troubleshooting`](barbatos-secsgem-troubleshooting/SKILL.md) | From a symptom to its cause |

**To use them in an application**, copy the six folders into that repository's `.claude/skills/`, or
into `~/.claude/skills/` for every project. On claude.ai, zip each folder and upload it as a skill.
A copy does not update itself: copy again after changing the package version.

## For whoever works in SecsGemStudio: `secsgem-studio`

[`secsgem-studio`](secsgem-studio/SKILL.md) shows an agent how to draw, run and read a scenario with the
tools of [Studio](../../apps/SecsGemStudio/README.md). It is a part of Studio: its MCP server gives it to
whoever connects, so nobody fetches or copies it. The same files are in the folder `skills` beside the program,
for a client that takes skills from a folder only. Other files put into that folder here go with it.
Its examples are one session. `SkillTests` in `apps/SecsGemStudio/tests/Mcp.UnitTests` sends them to a
Studio, in their order, and compares what comes back.

## For work on this repository: `barbatos-dev-*`

| Skill | Covers |
| --- | --- |
| [`barbatos-dev-verify`](barbatos-dev-verify/SKILL.md) | Which checks a change needs, and scripts for them |
| [`barbatos-dev-chapter`](barbatos-dev-chapter/SKILL.md) | One piece of work, from measuring to the record |
| [`barbatos-dev-add-file-format`](barbatos-dev-add-file-format/SKILL.md) | A new `Serialization.<Format>` package |
| [`barbatos-dev-release`](barbatos-dev-release/SKILL.md) | Public API, versions and publishing |

What holds for a part of the code is in [`../rules`](../rules), which load when a matching file is opened.
[`CLAUDE.md`](../../CLAUDE.md) lists both.

## Keeping them right

An agent follows a skill that is out of date as surely as one that is not. When a public member or
its behaviour changes, look for it here in the same change, and compile the examples:

```
grep -rn "MemberName" .claude/skills .claude/evals README.md
pwsh .claude/skills/barbatos-dev-verify/scripts/check-snippets.ps1
```

CI compiles them too. The compiler does not see a sentence that is wrong, so run what a sentence
claims before writing it.
[`../evals/barbatos-secsgem-skills.json`](../evals/barbatos-secsgem-skills.json) has prompts and
what a right answer to each contains; an entry that expects old behaviour marks a right answer as
wrong. [`../evals/secsgem-studio.json`](../evals/secsgem-studio.json) has the same for Studio.
