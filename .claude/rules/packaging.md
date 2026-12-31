---
paths:
  - "**/*.csproj"
  - "Directory.Build.*"
  - "Directory.Packages.props"
  - "build/**"
  - ".github/workflows/**"
---

# What gets packed, and how it is published

After touching a `.csproj`, `Directory.Build.*`, `Directory.Packages.props` or anything else that
changes what gets packed:

```
pwsh build/package-smoke/verify-packages.ps1
```

It packs, then builds a consumer against the `.nupkg` files. A `ProjectReference` build resolves
assemblies from `bin/` and cannot see a packaging mistake - both found so far were invisible to the
whole test suite.

The script also reads every package: the README, the icon, the licence and the notices are inside, the README
has no relative link, and the symbols are beside it. With `-RequireSigned` it refuses an assembly without a
strong name, which is how the publishing workflow calls it.

- **The version is in one place**, `<Version>` in `Directory.Build.props`. The tag of a release is
  `v` and that version, and `CHANGELOG.md` has a section for it. The workflow refuses a release
  where they differ.
- **The strong-name key is never committed.** `build/*.snk` is git-ignored; CI has it in a secret. A build
  without it is unsigned and says nothing, so an unsigned package must be caught before it is pushed.
- **Nobody pushes a package or a tag from a session.** A release is the owner's: see the skill
  [`barbatos-dev-release`](../skills/barbatos-dev-release/SKILL.md).
- An action in a workflow is pinned to a major version that runs on a Node version GitHub still supports.
- **The solution has the applications under `apps/` too, and nothing of them is packed**: `apps/Directory.Build.props`
  says so. CI builds and tests them with the packages. The workflow that publishes takes every folder below `/apps/`
  out of its own copy of the solution first, so all of an application belongs into one.
- `dotnet restore`, `build` and `test` run on the solution. `-f` on the solution fails with
  `NETSDK1005`, because the source generator is `netstandard2.0`.
