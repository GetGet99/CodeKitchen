# CodeKitchen

A local-first desktop application for managing orders and benches (CodeKitchen-owned git
worktrees) in one git repository.

Project documents:

- `CodeKitchen Product Direction.md` — product behavior, terminology, and v0 scope.
- `high level design.md` — architecture, interfaces, persistence, and safety rules.
- `AGENTS.md` — guidance for coding agents.

Requires the .NET 11 SDK and `git`. Build and run:

```bash
dotnet build CodeKitchen/CodeKitchen.csproj -f net11.0-desktop
dotnet run --project CodeKitchen/CodeKitchen.csproj -f net11.0-desktop
```
