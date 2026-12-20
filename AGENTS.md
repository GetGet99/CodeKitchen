# AGENTS.md

Guidance for AI coding agents working in this repository. This is project context, not a task list.

## What this project is

CodeKitchen is a local-first desktop application that manages orders and benches (CodeKitchen-owned
git worktrees) for one git repository. Only `git` is required at runtime; the app, SQLite, and all
other dependencies ship with it.

Read the document that owns the area before changing it:

- `CodeKitchen Product Direction.md` — product behavior, terminology, order and bench states, and
  scope. It wins when documents disagree about what the product does.
- `high level design.md` — backend and code design: layers, interfaces, persistence, core flows,
  git and ownership safety. It is authoritative for architecture and backend behavior.
- `Frontend Architecture and Design System Plan.md` — design direction, component layers, and the
  migration phases behind the frontend redesign.
- `Frontend Architecture Implementation Spec.md` — frontend implementation contract: tokens,
  component and page contracts, activation, accessibility, and frontend tests. It is authoritative
  for frontend structure and visuals.

The frontend documents supersede earlier frontend guidance where they differ. `high level design.md`
§11 and this file's visual design section summarize the same system; follow the implementation spec
for component, page, and visual detail, and update the summaries when they drift.
`agents-doc/ui-design-system.md` is the short checklist for UI changes.

Do not implement post-v0 features (v0.1 chat, v0.2 pause/order descriptions/dependencies/recall,
v0.3 diff/push/PR/`mr`, or v0.4+ features such as scheduled cleanup and violation-recovery UI)
unless the user asks for them.

## Documentation principle

Code is the source of truth. Document only:

- Important product decisions and why a behavior exists.
- Constraints that are not obvious from reading the code.
- Banned patterns with their rationale.
- External contracts the code must match.

Do not document what readable code already says: file layouts, class names, default values, or
step-by-step flows. When something is removed, remove every mention of it. No revision residue.

`AGENTS.md` holds rules. Area detail lives in the project documents above or in `agents-doc/*.md`;
add an `agents-doc` file only when neither this file nor those documents covers the area. Keep
markdown lines under 150 characters outside ASCII diagrams and run
`scripts/validate-markdown-lines.sh` on the files you edited.

## Tech stack

- Uno Platform via `Uno.Sdk` in `global.json`; do not bump individual Uno packages.
- .NET 11; the app targets `net11.0-desktop`, libraries target `net11.0`.
- QuickMarkup for product UI; no XAML pages.
- SQLite through `Microsoft.Data.Sqlite`; central package management.
- App project: `CodeKitchen.FE/CodeKitchen.FE.csproj`.
- Tests follow the test project layout and coverage in `high level design.md` §14.

Build and run:

```bash
dotnet build CodeKitchen.FE/CodeKitchen.FE.csproj -f net11.0-desktop
dotnet run --project CodeKitchen.FE/CodeKitchen.FE.csproj -f net11.0-desktop
```

## Architecture rules

Dependency direction must stay one-way:

```text
CodeKitchen.FE -> CodeKitchen.Contracts
CodeKitchen.FE -> CodeKitchen.Hosting -> adapters -> CodeKitchen.Application -> Contracts
```

- `Contracts` has no business behavior and no project references.
- `Application` has no SQL, git, process, filesystem, Uno, or QuickMarkup code.
- `Storage.Sqlite`, `Git`, and `Platform` implement ports and make no business decisions.
- `Hosting` is the only backend composition root. The UI never constructs adapters; its own
  `KitchenUiComposition` creates state models and the shell.
- `KitchenShell` owns active route-page views; each window composition owns its shell and current
  kitchen state.
- The frontend talks only to feature APIs and receives DTOs.
- No static mutable stores, no god provider, no service locator for business services.
- Business logic is stateless per request. Durable state lives in SQLite.

## Native AOT

- Libraries set `IsAotCompatible=true`; the app publishes with `PublishAot=true`.
- Construct object graphs with `new` or explicit factories. No `Activator.CreateInstance`,
  `Type.GetType`, `Assembly.Load`, assembly scanning, runtime code generation, or `dynamic`.
- Use a source-generated `JsonSerializerContext`; never rely on reflection-based serialization.
- For object-backed controls, use typed QuickMarkup `ItemTemplate=template (...)` instead of string
  member paths such as `DisplayMemberPath`, so property access is generated at compile time.
- Product UI is created by the composition root, not by `Frame.Navigate(Type)` or XAML type strings.
- A dependency must be AOT-compatible. Reject packages that need reflection or runtime compilation.
- Verify with:

```bash
dotnet publish CodeKitchen.FE/CodeKitchen.FE.csproj -c Release -f net11.0-desktop -r linux-x64 \
  -p:PublishAot=true -p:TrimmerSingleWarn=false
```

  Warnings from Uno's own Win32, macOS, and WebView code are expected; warnings from CodeKitchen
  code are defects.

## Async and transactions

- Everything that can block is async. No `.Wait`, `.Result`, `_ =`, or `async void`.
- Background work is owned and cancelled with its session. Exceptions must surface.
- Database transactions are short. Never hold one open across git, a setup script, or an agent call.
- Commit a reservation and its operation row before starting external work.
- Git mutations are serialized and non-cancellable. Queries are cancellable.
- Expected failures return `Result` with a `KitchenError`; exceptions are for programmer errors.

## Git and ownership safety

- A kitchen is a repository identity, an order is a task, a bench is a CodeKitchen-owned worktree.
- CodeKitchen acts only on branches referenced by an order and worktrees referenced by a bench.
- Never adopt an existing directory or worktree as a bench.
- Never run destructive git on a user repository from a test, script, or ad-hoc command.
  No `git reset --hard`, `git clean`, branch deletion, or worktree removal outside the defined flows.
- A dirty bench is never selected for new work. Checks are point-in-time, not continuous.
- Normal serve and abandon require a clean bench. Discarding changes is the separate, confirmed
  `AbandonAndDiscardAsync` flow.
- After a failed activation, release the bench only when the safety check in
  `high level design.md` §8.3 passes; otherwise keep the reservation and its diagnostic.
- Never delete or reset a worktree to "repair" an unknown state. Manifest the error instead.

## Testing isolation

- Tests use temporary git repositories and a temporary `CODEKITCHEN_HOME`.
- Never point a test at `~/.codekitchen` or the user's real repository.
- Git tests use the real `git` CLI; that is the external contract.
- Storage tests start from an empty database and apply every migration.
- Do not require network access, third-party accounts, or an installed agent CLI.

## Persistence rules

- All SQL lives in `CodeKitchen.Storage.Sqlite`; no SQL strings elsewhere.
- Every connection sets WAL, foreign keys, and a busy timeout.
- Order and bench ids use `INTEGER PRIMARY KEY AUTOINCREMENT`; never `MAX(id) + 1`.
- The bench row owns the order assignment through a unique `assigned_order_id`.
- Timestamps are UTC Unix milliseconds.
- Migrations are embedded, ordered, and transactional. Refuse to open a newer schema.
- Operation rows are written before mutating git/filesystem work.

## Frontend rules

`Frontend Architecture Implementation Spec.md` defines component, page, activation, and test
contracts. These rules are the non-negotiable subset:

- Load `.agents/skills/quickmarkup/SKILL.md` before writing or editing QuickMarkup.
- QuickMarkup UI edits are rarely applied reliably by Hot Reload; restart the app after changes.
- For FE compile verification, the desktop build above is authoritative. Hot Reload often misses
  QuickMarkup diagnostics and is not a substitute for a successful build.
- QuickMarkup is reactive, not MVVM. Use `[QuickRefs]` for screen state and
  `[QuickMarkupConstructor]` parameters for dependencies.
- Each window's `KitchenUiComposition` creates state for its current kitchen and the shell.
  `KitchenShell` owns active route views; the composition owns the shell lifetime. Never place a
  provider in a component.
- Constructor arguments are stable and evaluated once. Changing data goes through reactive refs or
  `required` refs, including when a parent passes it to a child in markup.
- `provide`/`inject` is for stable shell context only, not for business services.
- Feature state models are recreated when the kitchen changes. No stale state leaks.
- Long-running mutations go through `OperationFeedState`; a card never calls an API directly.
- Use awaited `ContentDialog`s for modal forms and confirmations instead of page-tree overlays, so
  platform dismissal and focus behavior stay native. Put form content in typed QuickMarkup components.
- Pass a window-bound dialog helper explicitly; it sets `XamlRoot` before `ShowAsync`.
- Close dialogs before long operations and use the operation feed for progress. In destructive
  confirmations, place Cancel in `SecondaryButtonText`, the destructive action in
  `PrimaryButtonText`, and set `DefaultButton=Secondary` so Enter cancels.
- No blanket "refresh all". Mutations return the affected DTO; events trigger targeted reloads.
- `null` means absent; do not use `""` for a missing value.

## Visual design: Fluent first

The frontend documents define the tokens and component boundaries; these invariants apply everywhere:

- Use native WinUI/Uno controls and their default styles.
- Use theme resources for colors, brushes, spacing, and typography. No hex colors, custom brushes,
  or hardcoded sizes when a theme resource exists.
- Support light, dark, and high contrast. Never assume a specific background.
- Do not apply Card background or stroke to interactive controls.
- Use built-in `FontIcon`/`SymbolIcon` glyphs instead of image assets for actions and status.
- Every action needs `AutomationProperties.AutomationId`, a keyboard path, and a visible focus state.
- Custom styling needs a reason; the independent status glyphs are the main exception.
- Use the semantic tokens and component boundaries in the frontend documents and
  `agents-doc/ui-design-system.md`; shared presentation components stay domain-neutral so repeated
  UI behavior stays consistent.
- The shell owns awaited route activation; states load data and report outcomes without navigating.
- Show expected API failures inline, successful-action notices at the page boundary, and long work in
  `OperationFeedState` so errors stay actionable and work survives navigation.

## Windows portability

CodeKitchen is desktop-focused, but keep code portable to a Windows target:

- Use all four `Thickness` arguments; the two-value constructor is not available on WinUI.
- Construct brushes explicitly; do not rely on implicit `Brush` conversion from `Colors`.
- Window-bound dialogs and pickers go through a window helper. Never pass a null window.
- Prefer compile-time OS constants over runtime `OperatingSystem.Is...` checks when behavior differs
  per target.

## Repository conventions

- Do not stage or commit changes unless the user asks.
- Do not add packages without a need; update `Directory.Packages.props`, not a project file.
- Keep comments rare. Do not restate code, and do not leave revision residue.
- Markdown lines stay under 150 characters; run `scripts/validate-markdown-lines.sh`.
- Prefer targeted searches and edits. Do not run filesystem-wide `find /` commands.
