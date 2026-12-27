# build

Packaging assets. The build and `dotnet pack` both work without them, and a release does not: the
release workflow refuses packages that are unsigned or have no icon.

| File | Purpose |
| --- | --- |
| `nuget.png` | The icon every package carries unless it names its own (512x512 PNG), drawn from `nuget.svg`. |
| `barbatos.snk` | Strong-name key. **Git-ignored** - signing turns itself on only when this file is present. |

Generate a key with:

```
dotnet tool install -g dotnet-strong-name   # or use sn.exe from a VS developer prompt
sn -k build\barbatos.snk
```