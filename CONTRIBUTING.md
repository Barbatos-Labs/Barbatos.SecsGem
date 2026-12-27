# Contributing

Thank you for wanting to help. The most useful thing anybody can bring is **a message from a real
tool or host that this library reads or writes wrongly**, as SML, with the names in it changed. Open
an [issue](https://github.com/Barbatos-Labs/Barbatos.SecsGem/issues) with it, and say what it should
have been and how you know.

## What must not come in

- **Text of a SEMI standard.** They are copyrighted. Say which section a fact is from, in your own words.
- Anything a customer or an employer owns: recipes, addresses, logs with real identifiers.

## Building

The .NET 10 SDK, the .NET 8 and 9 runtimes, and PowerShell 7 for the scripts.

```
dotnet build Barbatos.SecsGem.slnx
pwsh .claude/skills/barbatos-dev-verify/scripts/run-tests.ps1
```

The strong-name key is not in the repository, and a build without it works.

## Before a pull request

1. For a new package, a new dependency or a change of public API, open an issue first.
2. [`CLAUDE.md`](CLAUDE.md) is the working agreement for people as well as agents, and leads to the
   rules for each part of the code.
   [`barbatos-dev-verify`](.claude/skills/barbatos-dev-verify/SKILL.md) says which checks a change
   needs.
3. Every new behaviour has a test, and you have seen that test fail without the change.
4. The package's `README.md`, `API-REFERENCE.md` and `CHANGELOG.md` say what changed.

By contributing you agree that your work is under the [MIT licence](LICENSE.md).
