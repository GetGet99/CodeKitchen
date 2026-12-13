# CodeKitchen — High Level Design

Status: architecture draft for v0, with explicit extension points for v1 and later.

Product behavior is defined by `CodeKitchen Product Direction.md`. This document defines how that
behavior is built: layers, interfaces, wiring, persistence, file layout, and the safety rules that
keep the database and the filesystem from drifting apart.

Contents:

1. [Goals and constraints](#1-goals-and-constraints)
2. [Architecture at a glance](#2-architecture-at-a-glance)
3. [Solution structure](#3-solution-structure)
4. [Layering and responsibility](#4-layering-and-responsibility)
5. [Composition and startup wiring](#5-composition-and-startup-wiring)
6. [Domain model](#6-domain-model)
7. [Public interface](#7-public-interface)
8. [Core flows](#8-core-flows)
9. [Git strategy](#9-git-strategy)
10. [Persistence](#10-persistence)
11. [Frontend architecture](#11-frontend-architecture)
12. [Concurrency, async, and failure model](#12-concurrency-async-and-failure-model)
13. [Safety and ownership rules](#13-safety-and-ownership-rules)
14. [Testing strategy](#14-testing-strategy)
15. [Scope and extension points](#15-scope-and-extension-points)
16. [Implementation order](#16-implementation-order)
17. [Decisions](#17-decisions)
18. [Agent guardrails](#18-agent-guardrails)
19. [Appendix A: File structure](#appendix-a-file-structure)

---

## 1. Goals and constraints

CodeKitchen is a local-first desktop application that manages orders and benches for one git
repository. The design must satisfy the product constraints:

- Self-contained: only `git` is required at runtime. SQLite is bundled through
  `Microsoft.Data.Sqlite`; the database, process handling, and UI ship with the application.
- Uno Platform with QuickMarkup. No XAML for product UI.
- Frontend, business logic, and infrastructure are separate, like a web application:
  `UI -> application -> storage / git / operating system`.
- The business layer is stateless per request. Durable state lives in SQLite.
- Everything that can block is asynchronous; no UI thread blocking.
- Interfaces are explicit so that ACP, OpenCode, remote kitchens, and future merge tooling can be
  added without rewriting the order/bench core.
- Safety over convenience: no destructive git action without a fresh check and confirmation.
- Target framework: libraries target `net11.0`; the Uno application targets `net11.0-desktop`. The
  existing app project is renamed to `CodeKitchen.FE` during the restructure, keeping the
  `CodeKitchen` application title and executable name.

Editor, terminal, and file-manager launching are optional conveniences. Missing commands produce a
clear error; they do not make the order/bench core unusable.

The primary risk is not UI complexity. It is the ownership model: CodeKitchen owns branches,
worktrees, and rows in a database, while the user can change the same repository from an editor or
terminal. The architecture treats every check as point-in-time and every mutating operation as a
journaled, serialized, idempotent attempt.

### 1.1 Terminology in code

Product terms are used in code where they describe the product concept:

- `Kitchen` — one git repository managed by CodeKitchen.
- `Order` — one task, identified by a monotonically increasing number.
- `Bench` — one CodeKitchen-owned worktree.
- `Logbook` — the finished-order query.
- `Served` / `Abandoned` — finished order states.

Git terms remain git terms: `Worktree`, `Branch`, `BaseRef`, `Remote`. A `Bench` is a worktree, but
only a worktree that CodeKitchen created and owns.

---

## 2. Architecture at a glance

```text
CodeKitchen.FE (Uno + QuickMarkup)
  Pages / Components
        │ commands, DTOs, events
        ▼
  Feature state models
        │ CodeKitchen.Contracts feature APIs
        ▼
──────────────── application boundary ────────────────
CodeKitchen.Hosting
  CodeKitchenRuntime: open/close kitchen, lock, build session
        │ IKitchenSession
        ▼
CodeKitchen.Application
  use cases + domain invariants + ports
  (stateless per request)
        │
        +----------------+------------------+---------------------+
        v                v                  v                     v
Storage.Sqlite     Git (git CLI)      Platform (process,     Agents (v1)
repositories       worktrees,         filesystem, lock,      ACP / OpenCode
                   branches           launcher, logs
```

Rules that make this wiring hold:

1. `CodeKitchen.Contracts` contains only DTOs, enums, results, event types, and feature interfaces.
   It has no business behavior and no project dependencies.
2. `CodeKitchen.Application` contains domain rules and use cases. It references only Contracts, the
   BCL, and framework abstractions such as logging and DI abstractions. It never references SQLite,
   git, a process launcher, Uno, or any UI type.
3. `CodeKitchen.Git`, `CodeKitchen.Storage.Sqlite`, and `CodeKitchen.Platform` implement ports
   defined by Application. They make no business decisions.
4. `CodeKitchen.Hosting` is the only project that knows every concrete implementation. It owns
   application lifecycle and per-kitchen composition.
5. `CodeKitchen.FE` (the UI project) references Contracts and Hosting only. It never runs git, opens
   SQLite, reads
   files, or starts processes. Those are application/infrastructure concerns.
6. A page or component never talks to a repository, a git process, or an `HttpClient`. It talks to a
   feature API and receives DTOs.
7. No static mutable store. Settings, recents, and last-opened state are persisted through an API.
8. No "refresh everything" method. A mutation returns the affected DTO; an event identifies what
   changed and the frontend reloads that target only.

---

## 3. Solution structure

```text
CodeKitchen.slnx

CodeKitchen.Contracts/              public boundary between UI and application
CodeKitchen.Application/            business logic, domain model, ports
CodeKitchen.Storage.Sqlite/         SQLite repositories, migrations, registry
CodeKitchen.Git/                    git CLI adapter, worktree/branch probes
CodeKitchen.Platform/               process runner, filesystem, lock, launcher, logs
CodeKitchen.Hosting/                backend composition root and kitchen lifecycle
CodeKitchen.FE/                     Uno Platform application (renamed from the current project)
CodeKitchen.Agents/                 v1 agent adapters (ACP, OpenCode)
tests/
  CodeKitchen.Application.Tests/
  CodeKitchen.Git.Tests/
  CodeKitchen.Storage.Tests/
  CodeKitchen.Hosting.Tests/
  CodeKitchen.Architecture.Tests/
```

### 3.1 Project references

| Project | Responsibility | References |
| --- | --- | --- |
| `CodeKitchen.Contracts` | API surface: DTOs, enums, results, events, feature interfaces | BCL only |
| `CodeKitchen.Application` | Domain rules, use cases, ports, event publishing abstraction | Contracts, logging/DI abstractions |
| `CodeKitchen.Storage.Sqlite` | `IUnitOfWork`, repositories, migrations, kitchen registry | Application, Contracts, Microsoft.Data.Sqlite |
| `CodeKitchen.Git` | `IGitProbe`, worktree/branch operations, output parsing | Application, Contracts |
| `CodeKitchen.Platform` | `IProcessRunner`, `IFileSystem`, `IKitchenInstanceCoordinator`, `IWorkspaceLauncher`, logs | Application, Contracts |
| `CodeKitchen.Hosting` | `CodeKitchenRuntime`, DI, kitchen session construction, reconciliation call | Application, Contracts, all adapters |
| `CodeKitchen.Agents` (v1) | `IAgentProvider` implementations | Application, Contracts |
| `CodeKitchen.FE` | Uno UI and QuickMarkup components | Contracts, Hosting |

Dependency direction:

```text
CodeKitchen.FE ────────────────► CodeKitchen.Contracts
        │
        └──────────────────────► CodeKitchen.Hosting
                                      │
                                      ├──► CodeKitchen.Application ──► CodeKitchen.Contracts
                                      ├──► CodeKitchen.Storage.Sqlite
                                      ├──► CodeKitchen.Git
                                      └──► CodeKitchen.Platform
```

`CodeKitchen.Hosting` is deliberately separate from the UI project. It can be used by headless
tests, a future CLI, or a remote host without dragging QuickMarkup or Uno into the process.

### 3.2 Native AOT compatibility

Native AOT is a supported publish mode, not an optional experiment. Cross-compilation is not
supported, so each operating system publishes on its own host.

- Every library sets `IsAotCompatible=true`, which enables the trim and AOT analyzers.
- The app sets `PublishAot=true`. `dotnet build` and `dotnet run` stay unchanged; only publish
  produces native code.
- Construction is static. `KitchenUiComposition` creates pages and state models with `new`, and
  QuickMarkup markup calls generated constructors. No `Activator.CreateInstance`, `Type.GetType`,
  `Assembly.Load`, assembly scanning, runtime code generation, or `dynamic`.
- JSON uses a source-generated `JsonSerializerContext`; recovery records already do.
- No `Frame.Navigate(Type)` or XAML type strings for product UI. The window content is a page
  created by the composition root.
- A dependency is accepted only when it is AOT-compatible. A package that needs reflection,
  dynamic code, or a runtime compiler is rejected even if it works in a JIT build.
- Warnings from CodeKitchen code are defects. Uno's internal Win32, macOS, and WebView warnings are
  external and stay visible instead of being suppressed project-wide.

Verified with the current toolchain: `net11.0-desktop` publishes with `PublishAot=true`, and an
AOT-published console exercised QuickMarkup constructor injection, `[QuickRefs]` models,
`Microsoft.Extensions.DependencyInjection`, and `Microsoft.Data.Sqlite` at runtime. QuickMarkup
runs its own integration tests under Native AOT.

---

## 4. Layering and responsibility

### 4.1 Frontend (`CodeKitchen.FE`)

The frontend owns only UI state that is necessary to render a screen:

- Which page is visible, which order is open, whether a dialog is open.
- Loaded DTOs for the visible page.
- Operation banners and transient toasts.
- Split-button selection and form drafts.
- Nothing durable and nothing business-critical.

The frontend never decides whether a transition is legal. It may disable a button when a DTO says
the action is obviously unavailable, but the application revalidates and is authoritative.

Feature state models are plain C# classes, often with `[QuickRefs]`, not UI controls:

- `OrderBoardState` loads and holds `OrderBoard`.
- `OrderDetailsState` holds one `OrderDetail`.
- `BenchesState` holds `BenchList`.
- `LogbookState` holds finished orders.
- `OperationFeedState` owns in-flight command tasks, progress banners, and error mapping.
- `KitchenShellState` owns navigation, selected order, and window-level UI context.
- `ToastsState` owns transient notifications.

A page or component receives the model and DTOs by constructor/properties. QuickMarkup
`provide`/`inject` is reserved for stable shell context such as the host window, navigation, and
toasts. It is not a service locator for business services.

### 4.2 Business layer (`CodeKitchen.Application`)

Responsibilities:

- Load state through repository ports.
- Enforce order and bench state transitions.
- Validate base refs and branch ownership rules.
- Reserve a bench, create the branch/worktree, run preparation, and commit the transition.
- Record every long-running attempt in the operation journal.
- Publish "something changed" events after commit.
- Return immutable DTOs or explicit errors.

Non-responsibilities:

- No UI types, dispatcher, toast, or dialog.
- No SQL strings.
- No `ProcessStartInfo`, `File.Exists`, or shell command construction.
- No cached list of orders or benches between requests.
- No knowledge of QuickMarkup.

Representative use cases:

- `OpenKitchenHandler` (called by Hosting during composition)
- `SaveKitchenSetupHandler`
- `CreateOrderHandler`
- `StartOrderHandler`
- `FinishOrderHandler`
- `OrderBoardQuery`
- `OrderDetailsQuery`
- `BenchListQuery`
- `RemoveBenchHandler`
- `ReleaseBenchOwnershipHandler`
- `RemoveUnusedBenchesHandler`
- `ReconcileKitchenHandler`

Small query and command handlers are preferred over one `OrderService`/`BenchService` that grows
into a god class.

### 4.3 Storage (`CodeKitchen.Storage.Sqlite`)

- Opens SQLite connections per unit of work.
- Runs migrations.
- Implements repositories and the per-kitchen unit of work.
- Maps rows to domain objects; query handlers map domain objects to DTOs. Storage adds no business
  validation beyond database constraints.
- Uses `INTEGER PRIMARY KEY AUTOINCREMENT` for monotonic order and bench numbers.
- Enables WAL, foreign keys, and a busy timeout on every connection.
- Never touches git or the filesystem outside its database files.

### 4.4 Git (`CodeKitchen.Git`)

- All git access in the application goes through this project.
- Builds argument lists and passes them to `IProcessRunner`; never builds a shell command string.
- Returns a `GitResult` with exit code, stdout, stderr, and a display-safe command line.
- Parses porcelain output into typed models.
- Has no opinion about order states. It answers questions and performs requested mutations.
- Unit tests use real temporary repositories because git is the external contract.

### 4.5 Platform (`CodeKitchen.Platform`)

- Process execution with streamed stdout/stderr.
- Shell selection for the preparation script (`cmd.exe /d /s /c` on Windows, `/bin/sh -c`
  elsewhere). The script runs with no timeout; a non-zero exit code fails the operation. It is
  trusted local code, not sandboxed, and is terminated if the app shuts down mid-run.
- Filesystem existence/canonicalization and safe directory removal.
- OS file lock plus activation endpoint for one instance per kitchen.
- Editor/terminal/file-manager launching.
- Operation log files.
- Clock.

### 4.6 Hosting (`CodeKitchen.Hosting`)

- Builds the app-level service provider once.
- Drives kitchen opening through the `OpenKitchenHandler` use case, builds the per-kitchen service
  provider, calls reconciliation, and returns the session.
- Disposes the old session when a different kitchen is opened.
- Owns session lifetime and the instance lease.
- Contains no order/bench business rules.

---

## 5. Composition and startup wiring

### 5.1 App-level services

Built once at application start:

- `IKitchenRegistry` (global `kitchens.db`)
- `IAppSettingsApi` (global settings)
- `IGitProbe` (identity resolution; the per-kitchen probe is bound to a repository root)
- `IKitchenPathLayout`
- `IKitchenInstanceCoordinator`
- `IProcessRunner`, `IFileSystem`, `IClock`
- `IWorkspaceLauncher`
- `CodeKitchenRuntime`

### 5.2 Open-kitchen sequence

`CodeKitchenRuntime` (Hosting) owns lifecycle, but the preparation rules live in an Application use
case, not in the composition root:

1. The UI calls `IKitchenRuntime.OpenKitchenAsync(folder)`.
2. Hosting calls `OpenKitchenHandler.PrepareAsync(folder)`.
3. The handler runs `IGitProbe.ResolveAsync(folder)`:
   `git rev-parse --show-toplevel`, `--git-common-dir`, and a bare-repository check.
4. The common git directory is canonicalized with `realpath`/`Path.GetFullPath`. This is the
   kitchen identity, so a subfolder, symlink, or linked worktree resolves to the same kitchen.
5. `IKitchenRegistry.UpsertAsync(identity)` creates or updates the global kitchen row and returns
   the stable kitchen id.
6. `IKitchenPathLayout` ensures `~/.codekitchen/kitchens/{id}` exists.
7. `IKitchenInstanceCoordinator.AcquireAsync(kitchenId)` tries an exclusive OS lock on
   `kitchens/{id}/.lock` and, when it wins, opens a small activation endpoint (Unix domain socket or
   named pipe) for the lifetime of the session.
   - If the lock is held, it tries the endpoint with a short timeout and sends `activate`.
   - `Acquired` returns a lease; `ActivatedExisting` means another instance was raised and this one
     must exit; `Failed` means the lock is held but the owner is unreachable.
8. On `ActivatedExisting`, Hosting returns `KitchenOpenResult(ActivatedExistingInstance)` and the UI
   exits without opening a database.
9. The kitchen database is opened and migrated. If the schema is newer than the app, the open is
   refused instead of risking corruption.
10. The handler returns an `OpenKitchenContext` containing the kitchen id, repository root, database
    path, bench root, log root, and the instance lease.
11. Hosting builds the per-kitchen service provider and `IKitchenSession` from that context.
12. Hosting calls `ReconcileKitchenHandler`, which marks interrupted operations and compares database
    rows with `git worktree list --porcelain` and branch existence.
13. The session is returned to the UI as `KitchenOpenResult(Opened)`. The runtime keeps it as the
    current kitchen.
14. If any step after the lease fails, Hosting disposes the partial provider and releases the lease.

Closing a kitchen calls `IKitchenRuntime.CloseKitchenAsync()`, which disposes the session, releases
the lease, and disposes the per-kitchen service provider. Releasing the lease closes the activation
endpoint and the lock. The UI disposes its `KitchenUiComposition` and replaces all feature state
models so no stale order or bench state leaks across kitchens.

### 5.3 Per-kitchen services

Built for one kitchen and discarded on close:

- `IUnitOfWorkFactory` bound to `kitchens/{id}/kitchen.db`.
- `IGitProbe`, worktree and branch services bound to the repository root.
- `IOperationJournal` bound to the operation log directory.
- `IKitchenEventPublisher` (in-process channel).
- `IKitchenSession` and its feature API implementations.
- `IKitchenSetupApi`, `IOrderBoardApi`, `IOrderApi`, `IBenchApi`, `ILogbookApi`, `IGitRefsApi`,
  `IWorkspaceApi`, `IOperationApi`, `IKitchenEvents`, `IKitchenActivationApi`.

The session is a service graph, not a state holder. It can be long-lived, but it stores no order or
bench data between requests.

### 5.4 Wiring sketch

```csharp
var services = new ServiceCollection();

services.AddCodeKitchenPlatform();
services.AddCodeKitchenStorage();
services.AddCodeKitchenGit();
services.AddCodeKitchenApplication();
services.AddCodeKitchenHosting();

var runtime = services.BuildServiceProvider().GetRequiredService<IKitchenRuntime>();

var opened = await runtime.OpenKitchenAsync(folderPath, cancellationToken);

if (opened.Status == KitchenOpenStatus.ActivatedExistingInstance)
{
    Shutdown();
    return;
}

if (opened.Status == KitchenOpenStatus.Failed)
{
    ShowError(opened.Error!);
    return;
}

currentUi = new KitchenUiComposition(opened.Session!, runtime.Settings, hostWindow);
SetWindowContent(currentUi.CreateShell());
```

`currentUi` is an app-level field, disposed when the window closes or another kitchen is opened.

`KitchenUiComposition` is the frontend composition root. It builds feature state models through
their constructors, creates `KitchenShell` through its generated QuickMarkup constructor, and owns
the models for the window lifetime. It never exposes an `IServiceProvider`. On window close or when
another kitchen is opened, the app disposes the composition and calls
`IKitchenRuntime.CloseKitchenAsync()`; the runtime owns the session and lease.
`ActivatedExistingInstance` is a successful handoff, not an error, so the second process exits
quietly.

#### 5.4.1 QuickMarkup and dependency injection

QuickMarkup does not need a container for a component to receive dependencies. The parameters of a
`[QuickMarkupConstructor]` method become parameters of both generated public constructors, so a
component is a normal constructor-injected type:

```csharp
[QuickMarkupConstructor]
private void Ctor(OrderBoardState board, BenchState benches)
{
    Board = board;
    Benches = benches;
    Init(board, benches);
}
```

A component created from C# uses that constructor. A component created in markup receives its
arguments in the tag:

```quickmarkup
<OrderBoardPage(`Board`) />
<OrderCard(`order`) />
```

Rules:

- Constructor arguments are evaluated once when the component is constructed. Use them for stable
  dependencies such as state models, APIs, and the window; never for data that changes over time.
- Changing data goes through reactive refs and `required` refs, which are assigned before
  `[QuickMarkupConstructor]` runs and stay reactive afterwards.
- Child components pass data and callbacks explicitly. There is no implicit resolution from a
  container.
- `[QuickRefs]` state models keep their hand-written constructors and are ordinary DI targets; the
  source generator does not replace them.
- `provide`/`inject` remains limited to stable shell context (`HostWindow`, `KitchenShellState`,
  `ToastsState`). It is not a business-service locator.

v0 uses explicit composition in `KitchenUiComposition`; the graph is small enough that a container
would add indirection without removing code. If the graph grows, a per-kitchen `ServiceCollection`
may live inside that class. Pages and state models are then registered with factory delegates
(`AddTransient(sp => new OrderBoardPage(sp.GetRequiredService<OrderBoardState>()))`) so lifetimes,
constructor choice, and Native AOT activation stay explicit. The container never leaves the
composition class.

Verified against QuickMarkup `0.1.25-beta4`: the generated constructor that takes the declared
parameters is what `ActivatorUtilities.CreateInstance<T>` selects, even though an `Action<T>`
overload is also generated, and a markup-created child receives constructor arguments as shown.
Explicit factory registration is still preferred because it says which constructor runs.

Per-kitchen construction is explicit:

```csharp
var context = new KitchenContext(
    kitchenId: registered.Id,
    repositoryRoot: identity.RootPath,
    databasePath: paths.DatabasePath,
    benchRoot: paths.BenchRoot,
    logRoot: paths.LogRoot,
    settings: registered.Settings);

var sessionServices = new ServiceCollection();
sessionServices.AddSingleton(context);
sessionServices.AddCodeKitchenKitchen();
using var provider = sessionServices.BuildServiceProvider();
var session = provider.GetRequiredService<IKitchenSession>();
```

### 5.5 How this avoids the UnoVibe wiring problems

| UnoVibe pattern | CodeKitchen rule |
| --- | --- |
| One aggregator `UnoVibeProviders` passed through QuickMarkup context | Narrow feature APIs in Contracts; sessions compose them in Hosting |
| `UnoVibeProviders` injected as a global service locator | `KitchenUiComposition` passes dependencies as constructor parameters |
| Provider classes mix UI state, network, and orchestration | Frontend state models, application use cases, and adapters have separate homes |
| Static `SettingsStore` / `RecentConnectionsStore` | Settings and recents go through an API over SQLite; no static mutable state |
| Pages depend on many providers | Pages depend on one feature model plus DTOs |
| Event pump started with `_ = Task.Run(...)` | Owned background services with explicit start/stop and error reporting |
| Errors surfaced from deep providers as toasts | Expected failures are `Result` errors at the API boundary; UI maps them once |
| "Refresh all" escape hatches | Mutations return the affected DTO; events identify the affected entity |

---

## 6. Domain model

### 6.1 Kitchen

A kitchen is the registered repository and its configuration.

| Field | Meaning |
| --- | --- |
| `Id` | Global monotonic id from `kitchens.db`; also names the kitchen directory |
| `Name` | Display name, initially the repository folder name |
| `RepositoryRoot` | Main worktree path of the repository |
| `GitCommonDir` | Canonical identity; unique in the global registry |
| `DefaultBaseRef` | Local branch or remote-tracking ref selected during setup |
| `SetupScript` | User-provided shell script run for every bench activation |
| `BenchWarningLimit` | Default 15; advisory warning threshold |
| `BenchMaxLimit` | Default 20; refuses new bench creation |
| `BenchRoot` | Optional override; default `~/.codekitchen/benches/{kitchenId}` |

Changing `DefaultBaseRef` affects future starts only. Each order records the base ref it actually
used.

### 6.2 Order

| Field | Meaning |
| --- | --- |
| `Number` | Monotonic order number; never reused; displayed as `#012` |
| `Title` | Single-line user title |
| `Status` | `Planned`, `Active`, `Paused` (v1), `Served`, `Abandoned` |
| `BranchName` | Order branch, set when the order starts or a start attempt reserves it |
| `BaseRef` | Exact base selected for this order; source of truth for ancestry |
| `CreatedAt`, `UpdatedAt` | UTC timestamps |
| `StartedAt` | First successful activation |
| `FinishedAt` | Seen only in finished states |

An order does not store a bench id. The bench row stores its assigned order, and the 1:1 assignment
is enforced by a unique index. This avoids two owners for the same relationship.

A planned order may have a branch and base ref after a failed activation attempt. That is
intentional: retrying start must reuse the reserved branch instead of creating a second one. An
active or paused order must have both.

A finished order still owns its branch until the order is deleted or the branch is explicitly
unlinked. Serving or abandoning releases the bench, not the branch.

### 6.3 Bench

| Field | Meaning |
| --- | --- |
| `Number` | Monotonic bench number; never reused; displayed as `Bench 01` |
| `Path` | Absolute worktree path; unique |
| `State` | `Available`, `Preparing`, `Ready`, `Occupied` |
| `Health` | `Ok`, `Dirty`, `Missing`, `Broken` |
| `AssignedOrderNumber` | Null only when `Available` |
| `CreatedAt`, `LastPreparedAt`, `LastUsedAt` | UTC timestamps |
| `Diagnostic` | Short human-readable reason for a non-OK health |

`State` is the lifecycle. `Health` is orthogonal. An occupied bench can be dirty or missing, and
that must be visible without pretending the order has no bench. The product direction speaks of
`dirty` as a bench state; here it is a health value so that "occupied and dirty" is representable.
A bench whose cause is unresolved stays visible and is never selected for new work.

Invariants:

- `Available` has no assigned order.
- `Preparing`, `Ready`, and `Occupied` have exactly one assigned order.
- A bench can be assigned to only one order at a time.
- Only `Available` + `Ok` benches are selected for new work.
- A bench row means CodeKitchen owns the worktree. Removing the row releases ownership.

### 6.4 Operation

An operation is the durable record of a mutating attempt.

| Field | Meaning |
| --- | --- |
| `Id` | Monotonic operation id |
| `Kind` | `BenchActivation`, `BenchPreparation`, `BenchRelease`, `BenchRemoval`, future merge kinds |
| `OrderNumber`, `BenchNumber` | Optional references for correlation |
| `State` | `Running`, `Succeeded`, `Failed`, `Interrupted` |
| `StartedAt`, `FinishedAt` | UTC timestamps |
| `LogPath` | Full log file, relative to the kitchen directory |
| `LogTail` | Last few KB for UI and diagnostics |
| `ErrorCode`, `ErrorMessage` | Failure summary |
| `RecoveryJson` | Typed payload recording facts needed for idempotent retry |

The operation row is written before any mutating git or filesystem step. On application start,
`Running` rows become `Interrupted`; they are never silently retried. Reconciliation decides what is
safe to resume.

`RecoveryJson` is serialized through a named `JsonSerializerContext`, not reflection, so enabling
Native AOT or trimming later does not break recovery records.

### 6.5 Order state machine

```text
Planned ──Start──► Active ──Serve────► Served
   │                  │
   │                  ├──Abandon────► Abandoned
   │                  │
   │                  └──Pause──────► Paused ──Resume──► Active      (v1)
   │
   └──Abandon────────────────────────► Abandoned

Served / Abandoned ──Recall──► Planned or Active                     (v1)
```

v0 implements `Planned`, `Active`, `Served`, and `Abandoned`. `Paused` is reserved in the enum and
database check so v1 does not need a destructive table rebuild, but v0 never writes it.

All transitions are implemented in domain methods and unit-tested independently of git and SQL.
The application first runs a preflight, then mutates git/filesystem, then revalidates inside the
database transaction before committing the new state.

### 6.6 Bench state machine

```text
(no row) --create--> Available --reserve--> Preparing
Preparing --script ok--> Ready --activate--> Occupied
Occupied --serve / abandon / release--> Available (HEAD detached)

Health is orthogonal: Ok, Dirty, Missing, Broken.
Any state can become non-OK; only Available + Ok is selected for new work.
```

`Preparing` and `Ready` are durable so a crash after worktree creation or setup can be resumed
without pretending the bench is free. If activation fails, the order stays `Planned`, the bench
stays reserved with a failed operation, and the UI offers retry or release.

### 6.7 Branch naming

Order branches are created from the order number and an ASCII slug of the title:

1. Keep ASCII letters and digits.
2. Convert runs of whitespace to a single `-`.
3. Drop punctuation and every non-ASCII character, including lookalike characters.
4. Collapse repeated `-`, trim leading/trailing `-`, lowercase.
5. Truncate the slug so the full ref stays under git's ref limit.
6. Prefix with `codekitchen/` and the zero-padded order number.
7. If the order row already records a branch from a failed start, reuse that branch and never
   generate a second one.
8. Otherwise, if a local branch with the generated name already exists (for example, created outside
   CodeKitchen), append `-2`, `-3`, ... until free.
9. If the slug is empty, use only the number.

Examples:

```text
#12 Implement User Authentication -> codekitchen/012-implement-user-authentication
#13 Don't do this!?                -> codekitchen/013-dont-do-this
#14 հеⅼⅼо ԝо𝗋ⅼd                  -> codekitchen/014
#15 สวัสดี                         -> codekitchen/015
```

The branch is created without upstream tracking:

```bash
git worktree add --no-track -b <branch> <bench-path> <base-ref>
# or, when reusing a bench:
git -C <bench-path> checkout --no-track -b <branch> <base-ref>
```

If the order branch already exists from a previous failed attempt and is not checked out anywhere,
start checks it out instead of creating it again. `git branch -B` is never used; it would discard
work.

### 6.8 Bench limits

- Default warning: 15 owned benches.
- Default maximum: 20 owned benches.
- Both are configurable per kitchen.
- The count is rows in `benches`, not the user's unrelated worktrees.
- Starting an order reuses a healthy available bench first.
- A new bench is created only when none is available and the owned count is below the maximum.
- At the maximum with an available bench, start still succeeds by reusing it. The cap limits growth,
  not usage.
- At the maximum with no available bench, Start is refused. Planned orders can still be created.
- Warning is advisory and shown on the Benches navigation item.

---

## 7. Public interface

The following is the representative shape, not an exhaustive method list. All DTOs are immutable
records. All expected failures use `Result`, not exceptions.

### 7.1 Results and errors

```csharp
public sealed class Result<T>
{
    public bool IsSuccess { get; }
    public T? Value { get; }
    public KitchenError? Error { get; }
}

public sealed class Result
{
    public bool IsSuccess { get; }
    public KitchenError? Error { get; }
}

public sealed record KitchenError(
    KitchenErrorCode Code,
    string Message,
    string? Detail,
    string? Hint,
    long? OperationId);

public enum KitchenErrorCode
{
    NotAGitRepository,
    GitNotFound,
    BaseRefNotFound,
    BranchAlreadyCheckedOut,
    BenchLimitReached,
    NoBenchAvailable,
    BenchMissing,
    BenchDirty,
    BenchBusy,
    OrderNotFound,
    InvalidOrderState,
    BenchNotClean,
    WrongBranchCheckedOut,
    GitOperationInProgress,
    KitchenLocked,
    SetupRequired,
    OperationFailed,
    Unexpected
}
```

- `Message` is user-facing and safe to show.
- `Detail` may contain verbatim git output and is shown in an expandable area or copied by the user.
- `Hint` suggests recovery.
- `OperationId` points to the full log when available.
- Exceptions are reserved for programmer errors and catastrophic host failures. Any exception that
  escapes a use case is logged and mapped to `Unexpected`.

### 7.2 Feature APIs

```csharp
public enum KitchenOpenStatus
{
    Opened,
    ActivatedExistingInstance,
    Failed
}

public sealed record KitchenOpenResult(
    KitchenOpenStatus Status,
    IKitchenSession? Session,
    KitchenError? Error);

public interface IKitchenRuntime
{
    IAppSettingsApi Settings { get; }
    Task<KitchenOpenResult> OpenKitchenAsync(string folderPath, CancellationToken ct);
    Task CloseKitchenAsync();
    Task<Result<IReadOnlyList<RecentKitchen>>> GetRecentAsync(CancellationToken ct);
}

public interface IAppSettingsApi
{
    Task<Result<AppSettings>> GetAsync(CancellationToken ct);
    Task<Result> SaveAsync(AppSettings settings, CancellationToken ct);
}

public sealed record AppSettings(string? EditorCommand, string? TerminalCommand);

public interface IKitchenSession : IAsyncDisposable
{
    IKitchenSetupApi Setup { get; }
    IOrderBoardApi Board { get; }
    IOrderApi Orders { get; }
    IBenchApi Benches { get; }
    ILogbookApi Logbook { get; }
    IGitRefsApi Refs { get; }
    IWorkspaceApi Workspace { get; }
    IOperationApi Operations { get; }
    IKitchenEvents Events { get; }
    IKitchenActivationApi Activation { get; }
}

public interface IKitchenSetupApi
{
    Task<Result<KitchenProfile?>> GetProfileAsync(CancellationToken ct);
    Task<Result<KitchenProfile>> SaveSetupAsync(SaveKitchenSetupRequest request, CancellationToken ct);
}

public interface IOrderBoardApi
{
    Task<Result<OrderBoard>> GetAsync(CancellationToken ct);
}

public interface IOrderApi
{
    Task<Result<OrderDetail>> GetAsync(long orderNumber, CancellationToken ct);
    Task<Result<OrderDetail>> CreateAsync(CreateOrderRequest request, CancellationToken ct);
    Task<Result<OrderDetail>> StartAsync(StartOrderRequest request);
    Task<Result<OrderDetail>> FinishAsync(FinishOrderRequest request);
    Task<Result<OrderDetail>> AbandonAndDiscardAsync(long orderNumber);
}

public interface IBenchApi
{
    Task<Result<BenchList>> GetAsync(CancellationToken ct);
    Task<Result<BenchInfo>> RecheckAsync(long benchNumber, CancellationToken ct);
    Task<Result> RemoveAsync(long benchNumber);
    Task<Result> ReleaseOwnershipAsync(long benchNumber);
    Task<Result<BenchRemovalReport>> RemoveUnusedAsync();
}

public interface ILogbookApi
{
    Task<Result<Logbook>> GetAsync(CancellationToken ct);
}

public interface IGitRefsApi
{
    Task<Result<RefCatalog>> GetAsync(CancellationToken ct);
}

public interface IWorkspaceApi
{
    Task<Result> OpenBenchAsync(long benchNumber, WorkspaceTarget target);
    Task<Result> OpenKitchenAsync(WorkspaceTarget target);
}

public interface IOperationApi
{
    Task<Result<OperationInfo>> GetAsync(long operationId, CancellationToken ct);
}

public interface IKitchenEvents
{
    IAsyncEnumerable<KitchenEvent> ReadAllAsync(CancellationToken ct);
}

public interface IKitchenActivationApi
{
    IAsyncEnumerable<KitchenActivationRequest> ReadAsync(CancellationToken ct);
}
```

Start and finish deliberately have no cancellation token. Git mutations are serialized and
non-cancellable, and a token that only pretends to cancel them is worse than no token. Queries take
a token because they are read-only and can be abandoned.

### 7.3 Main DTOs

```csharp
public enum OrderStatus { Planned, Active, Paused, Served, Abandoned }
public enum BenchState { Available, Preparing, Ready, Occupied }
public enum BenchHealth { Ok, Dirty, Missing, Broken }

public sealed record RecentKitchen(
    long Id,
    string Name,
    string RepositoryRoot,
    DateTimeOffset LastOpenedAt);

public sealed record KitchenActivationRequest(long RequestedAtUnixMs);

public sealed record KitchenProfile(
    long Id,
    string Name,
    string RepositoryRoot,
    string DefaultBaseRef,
    string SetupScript,
    int BenchWarningLimit,
    int BenchMaxLimit,
    string? BenchRoot);

public sealed record BenchRef(long Number, string Path, BenchState State, BenchHealth Health);

public sealed record OrderCard(
    long Number,
    string Title,
    OrderStatus Status,
    string? BranchName,
    string? BaseRef,
    BenchRef? Bench,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt);

public sealed record OrderDetail(
    long Number,
    string Title,
    OrderStatus Status,
    string? BranchName,
    string? BaseRef,
    BenchInfo? Bench,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt);

public sealed record OrderBoard(
    IReadOnlyList<OrderCard> Active,
    IReadOnlyList<OrderCard> Planned,
    KitchenCapacity Capacity);

public sealed record KitchenCapacity(
    int OwnedBenches,
    int AvailableBenches,
    int WarningLimit,
    int MaxLimit);

public sealed record BenchInfo(
    long Number,
    BenchState State,
    BenchHealth Health,
    string Path,
    long? OrderNumber,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastPreparedAt,
    string? Diagnostic);

public sealed record BenchList(
    IReadOnlyList<BenchInfo> Benches,
    KitchenCapacity Capacity);

public sealed record BenchRemovalReport(IReadOnlyList<BenchRemovalResult> Results);

public sealed record BenchRemovalResult(long BenchNumber, bool Removed, KitchenError? Error);

public sealed record Logbook(IReadOnlyList<OrderCard> Finished);

public sealed record OperationInfo(
    long Id,
    string Kind,
    string State,
    string? LogTail,
    string? ErrorMessage,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt);

public enum WorkspaceTarget
{
    Terminal,
    Editor,
    FileManager
}

public enum FinishDisposition
{
    Served,
    Abandoned
}

public sealed record RefCatalog(
    IReadOnlyList<string> LocalBranches,
    IReadOnlyList<RemoteRef> RemoteBranches,
    string? DefaultBaseRef,
    string? SuggestedDefaultRef);

public sealed record RemoteRef(string Remote, string Branch)
{
    public string FullName => $"{Remote}/{Branch}";
}
```

Requests:

```csharp
public sealed record SaveKitchenSetupRequest(
    string DefaultBaseRef,
    string SetupScript,
    int BenchWarningLimit,
    int BenchMaxLimit,
    string? BenchRoot);

public sealed record CreateOrderRequest(string Title);

public sealed record StartOrderRequest(long OrderNumber, string? BaseRef);

public sealed record FinishOrderRequest(long OrderNumber, FinishDisposition Disposition);
```

`StartOrderRequest.BaseRef` with `null` means "use the kitchen default". An explicit value is always
validated by the application.

`KitchenCapacity.AvailableBenches` counts only `Available` + `Ok` benches. `OwnedBenches` counts every
bench row, including dirty, missing, and broken ones.

### 7.4 Events

Events are notifications, not state. The frontend refetches the affected entity.

```csharp
public abstract record KitchenEvent(DateTimeOffset At);

public enum OrderChange { Created, Started, Finished, Deleted }
public enum BenchChange { Created, Assigned, Released, Removed, HealthChanged }

public sealed record OrderChanged(
    long OrderNumber,
    OrderChange Change,
    DateTimeOffset At) : KitchenEvent(At);

public sealed record BenchChanged(
    long BenchNumber,
    BenchChange Change,
    DateTimeOffset At) : KitchenEvent(At);

public sealed record OperationChanged(
    long OperationId,
    DateTimeOffset At) : KitchenEvent(At);

public sealed record KitchenReconciled(DateTimeOffset At) : KitchenEvent(At);
```

The application publishes after the database transaction commits. No event claims a state that is
not durable.

### 7.5 Application ports

```csharp
public interface IUnitOfWorkFactory
{
    Task<IUnitOfWork> BeginAsync(bool readOnly, CancellationToken ct);
}

public interface IUnitOfWork : IAsyncDisposable
{
    IKitchenRepository Kitchen { get; }
    IOrderRepository Orders { get; }
    IBenchRepository Benches { get; }
    IOperationRepository Operations { get; }
    Task CommitAsync(CancellationToken ct);
}

public interface IGitProbe
{
    Task<Result<RepositoryIdentity>> ResolveAsync(string folder, CancellationToken ct);
    Task<IReadOnlyList<WorktreeInfo>> ListWorktreesAsync(CancellationToken ct);
    Task<bool> LocalBranchExistsAsync(string branch, CancellationToken ct);
    Task<bool> RemoteTrackingRefExistsAsync(string remoteRef, CancellationToken ct);
    Task<IReadOnlyList<string>> ListRemotesAsync(CancellationToken ct);
    Task<WorktreeStatus> GetWorktreeStatusAsync(string path, CancellationToken ct);
}

public interface IGitBranches
{
    Task<GitResult> FetchAsync(string remote, string branch);
    Task<GitResult> CreateInWorktreeAsync(string worktreePath, string branch, string baseRef);
    Task<GitResult> CheckoutAsync(string worktreePath, string branch);
    Task<GitResult> DetachAsync(string worktreePath);
    Task<GitResult> DeleteAsync(string branch, bool force);
}

public interface IGitWorktrees
{
    Task<GitResult> AddNewAsync(string path, string branch, string baseRef);
    Task<GitResult> AddExistingAsync(string path, string branch);
    Task<GitResult> RemoveAsync(string path, bool force);
    Task<GitResult> PruneAsync();
}

public interface IOperationJournal
{
    Task<long> BeginAsync(IUnitOfWork uow, OperationStart start, CancellationToken ct);
    Task AppendAsync(long operationId, string line, CancellationToken ct);
    Task SucceedAsync(IUnitOfWork uow, long operationId, CancellationToken ct);
    Task FailAsync(IUnitOfWork uow, long operationId, KitchenError error, CancellationToken ct);
}

public interface IKitchenEventPublisher
{
    void Publish(KitchenEvent evt);
}

public interface IKitchenInstanceCoordinator
{
    Task<KitchenInstanceAcquisition> AcquireAsync(long kitchenId, CancellationToken ct);
}

public enum KitchenInstanceStatus
{
    Acquired,
    ActivatedExisting,
    Failed
}

public sealed record KitchenInstanceAcquisition(
    KitchenInstanceStatus Status,
    IKitchenInstanceLease? Lease,
    KitchenError? Error);

public interface IKitchenInstanceLease : IAsyncDisposable
{
    long KitchenId { get; }
}
```

Additional ports: `IProcessRunner`, `IFileSystem`, `IWorkspaceLauncher`, `IKitchenInstanceCoordinator`,
`IOperationLogStore`, `IClock`, `IKitchenRegistry`, `IAppSettingsStore`.

Repository interfaces return domain objects and accept domain aggregates; SQL stays inside the
storage adapter. Storage constraints are the last line of defense, not the primary validation.

The operation journal joins the caller's unit of work so a reservation and its operation record
commit together. If a commit fails, the handler records the failure in a new short unit of work. If
the process is killed, the `Running` row is left behind for reconciliation to mark `Interrupted`.

---

## 8. Core flows

### 8.1 Setup

1. The user opens a folder.
2. The repository is resolved and the kitchen registry row is created or found.
3. `GetProfileAsync` returns `null` while the kitchen has no setup row. The UI then shows the setup
   dialog. Order/bench APIs return `SetupRequired` until setup is saved.
4. The setup dialog preselects the saved default ref, or `SuggestedDefaultRef` from `IGitRefsApi`
   (`origin/HEAD` when present), or the first local branch. The user can select another ref or type
   one.
5. `SaveSetupAsync` validates the ref:
   - A local branch must exist as `refs/heads/<name>`.
   - A remote-tracking ref must have a known remote as its first segment. The application runs
     `git fetch <remote> <branch>` best-effort.
   - If fetch fails but `refs/remotes/<remote>/<branch>` exists locally, validation succeeds.
   - If fetch fails and the remote-tracking ref does not exist, validation fails.
6. The setup row is written only after validation succeeds.
7. The setup script is stored as text in the kitchen database. It is never executed during setup.
8. The dialog explains that the script must be idempotent, runs for new and reused benches, and
   should prefer incremental installs. CodeKitchen never removes ignored files.
9. Settings edits the same profile later. Changing the default ref re-runs the same validation; an
   invalid value is rejected and the stored value stays unchanged.

The script runs during bench activation, not during setup, in the bench directory with these
environment variables:
`CODEKITCHEN_KITCHEN_ID`, `CODEKITCHEN_KITCHEN_ROOT`, `CODEKITCHEN_BENCH_NUMBER`,
`CODEKITCHEN_BENCH_PATH`, `CODEKITCHEN_ORDER_NUMBER`, `CODEKITCHEN_BRANCH`,
`CODEKITCHEN_BASE_REF`, and `CODEKITCHEN_NEW_BENCH` (`1` or `0`).

### 8.2 Create order

1. `CreateOrderAsync` validates a non-empty, single-line title.
2. The order is inserted as `Planned` with a new monotonic number.
3. No branch, worktree, or setup script runs.
4. If the user checked "Give this order a bench now", the frontend calls `StartAsync` after create
   succeeds. A failed start leaves the planned order visible, not a lost order.
5. A planned order can be abandoned (cancelled) without a bench. `FinishAsync` with `Abandoned`
   handles this case; it requires no git checks because no bench is assigned.
6. An `OrderChanged(Created)` event is published.

### 8.3 Start order

Preconditions:

- Order is `Planned`.
- Base ref is explicit or the kitchen default.
- No other operation is mutating the kitchen.
- The base ref exists with the fetch fallback rule.
- A healthy available bench exists, or a new bench can be created below the maximum, or the order
  already has a reserved bench (`Preparing`/`Ready`) from a previous attempt.
- The order branch, if it already exists, is not checked out in another worktree.

Sequence:

```text
FE ──StartAsync──► StartOrderHandler
    │
    ├─ UoW 1 (short, read): load order + kitchen
    ├─ git: resolve/validate base ref (read-only, may fetch)
    ├─ if the order already has a reserved bench (Preparing/Ready), reuse it;
    │  otherwise select a healthy available bench or plan a new bench number
    ├─ UoW 2 (short, write):
    │    reserve bench (Preparing, assigned to order),
    │    record branch + base ref on the order,
    │    insert operation (Running) with log path; commit
    ├─ git: create/reuse branch and worktree at the bench path
    ├─ platform: run setup script in the bench, stream output to log
    ├─ UoW 3 (short, write): mark bench Ready; commit
    ├─ UoW 4 (short, write):
    │    re-read and revalidate order/bench,
    │    set order Active + started_at,
    │    set bench Occupied + last_used_at,
    │    mark operation Succeeded; commit
    └─ publish OrderChanged + BenchChanged
FE ◄──Result<OrderDetail>
```

No database transaction is held while git or the setup script runs. The reservation and the
operation row are committed first, so a crash leaves a resumable state instead of a half-applied
transaction.

Failure handling:

- The order stays `Planned`, with its branch and base ref recorded.
- The operation is `Failed` with the command output and log.
- A non-zero setup script exit code fails activation; stdout and stderr are in the log.
- If the process dies, the operation is `Interrupted` on next open.
- CodeKitchen then tries to release the bench reservation automatically. Releasing here means
  `Available`, no assignment, health `Ok`; it does not delete the worktree or the branch.

A failed activation is safe to release only when all of these hold:

1. The bench path does not exist, or it is a registered worktree under the bench root.
2. If the path exists, the worktree is not in a rebase, merge, cherry-pick, revert, or bisect.
3. If the path exists, `git status --porcelain --untracked-files=normal` is empty.
4. If the path exists, the order branch is checked out and its tip is still the base commit, so the
   setup script did not create commits.
5. The order branch is not checked out in any other worktree.

When safe, the handler detaches the bench HEAD (best effort) and commits the release in a short unit
of work. The failure banner offers Retry, which reuses the recorded branch and may reuse the same
bench. When not safe, the reservation and its diagnostic stay: health is `Dirty`, `Missing`, or
`Broken`, and the banner offers Retry, Recheck, and Release ownership. A setup-script failure that
cannot be released keeps the bench `Preparing`; a successful script whose final activation commit
failed keeps it `Ready`.

No action changes the order to `Active` until the branch is checked out in its bench and the setup
script has completed successfully.

### 8.4 Finish order

Preconditions for both `Served` and `Abandoned`:

- Order is `Active` (or `Paused` in v1).
- Assigned bench exists and its path exists.
- The bench has the order's branch checked out, not another branch and not detached.
- The order branch is not checked out in any other worktree.
- The worktree is not in the middle of a rebase, merge, cherry-pick, revert, or bisect.
- `git status --porcelain --untracked-files=normal` is empty.
- No chat session is working in the bench (v1).

Abandoning a `Planned` order is the one exception: it has no bench, so there is nothing to check.
It only records the finished state; a branch reserved by a failed start remains owned by the order.

Sequence:

1. Run the full preflight.
2. Insert the operation row (`Running`) and commit it.
3. Begin a short DB transaction.
4. Re-read and revalidate the order and bench.
5. Set the order to the requested finished state and `FinishedAt`.
6. Release the bench: `Available`, no assignment, health `Ok`.
7. Commit.
8. Best-effort detach the bench HEAD at the released commit. Detaching frees the served branch from
   the worktree so later cleanup can delete it. Failure is logged and shown as a bench health
   warning; it does not undo the finished order.
9. Mark the operation `Succeeded`.
10. Publish order/bench events.

If any check fails, nothing is changed and the git output is shown verbatim. The order remains
cooking so the user can resolve the problem.

#### Abandon and dirty worktrees

Both finished states require a clean bench before the normal transition. The product also describes
discarding working-tree changes when abandoning, so v0 exposes that as an explicit destructive path.

- `Served` never discards changes. A dirty bench is refused with the git status output.
- `Abandoned` has two paths:
  - Clean bench: normal finish, same as served.
  - Dirty bench: the confirmation dialog offers "Discard changes and abandon". Confirming calls
    `AbandonAndDiscardAsync`.
- `AbandonAndDiscardAsync` rechecks immediately, runs `git reset --hard` and `git clean -fd`
  (ignored files are preserved), verifies the bench is clean and still on the order branch, then
  records the operation and abandons the order, releasing the bench.
- A failed reset or clean leaves the order cooking and shows the command output verbatim.
  CodeKitchen never silently deletes a broken worktree; the user can release ownership instead.

The destructive path is one extra use case and one confirmation dialog, so it stays in v0 rather
than becoming a recovery-only UI.

### 8.5 Bench management

- `RecheckAsync` re-runs existence, worktree registration, branch, and cleanliness probes.
- `RemoveAsync` removes an available bench:
  - `git worktree remove <path>` for a clean, registered worktree.
  - Force removal requires an explicit confirmation and is only for owned bench paths.
  - After removal, delete the DB row.
  - Occupied benches cannot be removed; the user must serve or abandon the order first.
- `ReleaseOwnershipAsync` deletes only the DB row. The worktree and files stay on disk, now
  unmanaged. This is the safe action for a dirty or missing bench.
- `RemoveUnusedAsync` attempts removal of available, healthy benches and returns a per-bench report.
  It never touches occupied, dirty, missing, or broken benches. Failures do not abort the remaining
  report.

### 8.6 Logbook

v0 shows finished orders, newest first. Recall, delete, unlink branch, and delete branch are v1.

When implemented, those actions obey:

- Recall to planned or active requires the order branch to still exist.
- Recall to active requires a bench and the same clean/ownership preconditions as start.
- Deleting an order releases branch ownership. An optional confirmation offers branch deletion.
- Unlinking a branch makes recall impossible.
- Deleting a branch is destructive and requires confirmation.

### 8.7 Reconciliation on open

Reconciliation is conservative and non-destructive:

1. Mark every `Running` operation as `Interrupted`.
2. Read `git worktree list --porcelain` and the set of local branches.
3. For each bench:
   - Path missing and bench available: unregister the bench row.
   - Path missing and bench assigned: health `Missing`.
   - Path present but not a registered worktree: health `Broken`.
   - Worktree registered: probe branch, cleanliness, and in-progress git operation.
   - Available bench that is dirty: health `Dirty`.
   - Preparing/Ready bench for a planned order with an interrupted operation: apply the activation
     failure safety check. Release the reservation when safe; otherwise keep it with health
     `Dirty`, `Missing`, or `Broken` and a diagnostic.
4. For each active/paused order, verify it has an assigned bench and the bench has its branch, and
   that the branch is not checked out in any other worktree.
   Inconsistencies are surfaced as diagnostics and block further transitions. They are not silently
   "fixed" by resetting a worktree.
5. Publish `KitchenReconciled`.

No reconciliation step deletes a branch, resets a working tree, or removes a worktree.

Reconciliation runs on open and before every mutating operation. v0 does not watch the filesystem.
If the user deletes a branch, deletes a bench, or checks out a different branch while the app is
open, the next start/finish preflight detects it and returns an explicit error. `RecheckAsync` on the
Benches page is the manual way to refresh health without mutating anything.

---

## 9. Git strategy

### 9.1 Repository identity

```bash
git rev-parse --show-toplevel
git rev-parse --git-common-dir
git rev-parse --is-bare-repository
```

The canonical `--git-common-dir` is the kitchen identity. It may be printed as a relative path; it is
resolved against the repository root before canonicalization. On Windows, normalize path casing and
separators so two spellings of the same repository map to one kitchen. The main worktree path from
`git worktree list --porcelain` is the repository root used for repository-level operations.

### 9.2 Branch and worktree probes

| Question | Command |
| --- | --- |
| Local branch exists | `git show-ref --verify --quiet refs/heads/<branch>` |
| Remote-tracking ref exists | `git show-ref --verify --quiet refs/remotes/<remote>/<branch>` |
| Known remotes | `git remote` |
| Registered worktrees | `git worktree list --porcelain` |
| Current branch | `git -C <bench> symbolic-ref --short -q HEAD` |
| Suggested default | `git symbolic-ref --quiet --short refs/remotes/origin/HEAD` |
| Clean bench | `git -C <bench> status --porcelain --untracked-files=normal` |
| Git operation in progress | inspect the worktree git dir for rebase/merge/cherry-pick/revert sentinels |

Ignored files are not dirty. This matches the product rule that setup scripts and caches are the
bench's business. A script that wants a clean slate can run `git clean -fdx` itself.

### 9.3 Branch creation

```bash
# New bench, new branch
git worktree add --no-track -b <branch> <bench-path> <base-ref>

# New bench, branch reserved by a failed attempt
git worktree add <bench-path> <branch>

# Existing bench, new branch
git -C <bench-path> checkout --no-track -b <branch> <base-ref>

# Retry after a failure where the branch already exists
git -C <bench-path> checkout <branch>
```

`--no-track` prevents `git push` from inheriting the base branch's upstream. The order branch is
never created with `-B`, force, or a reset.

### 9.4 Base ref validation

1. List known remotes.
2. If the first path segment of the ref is a known remote, treat it as `<remote>/<branch>`.
   Otherwise treat it as a local branch, even if it contains `/`.
3. Local: verify `refs/heads/<ref>`.
4. Remote: run `git fetch <remote> <branch>` without a timeout that could abandon a still-running
   fetch. If it fails and `refs/remotes/<remote>/<branch>` exists, continue. Otherwise fail.
5. Resolve to a commit for branch creation; the stored `base_ref` remains the user-facing ref string.

### 9.5 Merge and `mr` (v1.1)

- The app records `base_ref`; `mr-base` is only a mirror for the `mr` CLI.
- If the my-cli `mr` is detected (by `mr-diff` availability), set the base after branch creation with
  `mr base set <ref> --no-fetch` after CodeKitchen's own fetch. Never write `mr-base` directly.
- Merging is delegated to `mr merge` with `--squash`, an explicit `-m` message, `--no-fetch` after
  our fetch, and `--no-push`. The app runs its own clean check first.
- The order's bench must be idle; merge is refused while a chat session is working because the
  session can write during rebase.
- The base branch must be checked out in a clean, idle local worktree; for `origin/main` that is the
  local `main`. If not, merge is disabled with an explanation.
- Missing `mr`/`mr-diff` disables merge-to-base only; everything else works.
- A failed merge never marks the order served. Output is shown verbatim and no worktree is
  auto-reset.

None of this is part of v0.

---

## 10. Persistence

### 10.1 Location

```text
~/.codekitchen/
  kitchens.db                       global registry and app settings
  kitchens/
    {kitchen-id}/
      kitchen.db                    per-kitchen orders, benches, operations
      kitchen.db-wal
      kitchen.db-shm
      .lock                         single-instance OS lock
      instance.sock                 activation endpoint (named pipe on Windows)
      logs/
        app.log
        operations/
          {operation-id}.log
  benches/
    {kitchen-id}/
      bench-001/
      bench-002/
```

The bench root can be overridden per kitchen. The actual path becomes
`<override>/{kitchen-id}/bench-{number:D3}` so two kitchens cannot collide. Changing the bench root
affects only benches created afterwards; existing bench paths are stored absolute and are not moved.

`CODEKITCHEN_HOME` may override `~/.codekitchen` for portable/test runs. The database and bench
paths are always resolved to absolute paths before storage.

### 10.2 Global database (`kitchens.db`)

```sql
CREATE TABLE schema_migrations (
    version    INTEGER PRIMARY KEY,
    applied_at INTEGER NOT NULL
);

CREATE TABLE kitchens (
    id             INTEGER PRIMARY KEY AUTOINCREMENT,
    git_common_dir TEXT NOT NULL UNIQUE,
    repository_root TEXT NOT NULL,
    name           TEXT NOT NULL,
    created_at     INTEGER NOT NULL,
    last_opened_at INTEGER NOT NULL
);

CREATE TABLE app_settings (
    key   TEXT PRIMARY KEY,
    value TEXT NOT NULL
);
```

`git_common_dir` is the identity. `repository_root` is informational for display and recovery. The
global database holds no order or bench data.

### 10.3 Per-kitchen database (`kitchen.db`)

```sql
PRAGMA journal_mode = WAL;
PRAGMA foreign_keys = ON;
PRAGMA busy_timeout = 5000;

CREATE TABLE schema_migrations (
    version    INTEGER PRIMARY KEY,
    applied_at INTEGER NOT NULL
);

CREATE TABLE kitchen (
    id                  INTEGER PRIMARY KEY,
    default_base_ref    TEXT NOT NULL,
    setup_script        TEXT NOT NULL DEFAULT '',
    bench_root          TEXT,
    bench_warning_limit INTEGER NOT NULL DEFAULT 15,
    bench_max_limit     INTEGER NOT NULL DEFAULT 20,
    created_at          INTEGER NOT NULL,
    updated_at          INTEGER NOT NULL,
    CHECK (bench_warning_limit > 0),
    CHECK (bench_max_limit >= bench_warning_limit)
);

CREATE TABLE orders (
    id          INTEGER PRIMARY KEY AUTOINCREMENT,
    title       TEXT NOT NULL CHECK (length(trim(title)) > 0),
    status      TEXT NOT NULL
                CHECK (status IN ('Planned', 'Active', 'Paused', 'Served', 'Abandoned')),
    branch_name TEXT,
    base_ref    TEXT,
    created_at  INTEGER NOT NULL,
    updated_at  INTEGER NOT NULL,
    started_at  INTEGER,
    finished_at INTEGER,
    CHECK ((branch_name IS NULL) = (base_ref IS NULL)),
    CHECK (status NOT IN ('Active', 'Paused')
           OR (branch_name IS NOT NULL AND base_ref IS NOT NULL)),
    CHECK (status NOT IN ('Active', 'Paused') OR started_at IS NOT NULL),
    CHECK (status NOT IN ('Served', 'Abandoned') OR finished_at IS NOT NULL)
);

CREATE UNIQUE INDEX ux_orders_branch
    ON orders(branch_name)
    WHERE branch_name IS NOT NULL;

CREATE INDEX ix_orders_status ON orders(status, updated_at);

CREATE TABLE benches (
    id                INTEGER PRIMARY KEY AUTOINCREMENT,
    path              TEXT NOT NULL UNIQUE,
    state             TEXT NOT NULL
                      CHECK (state IN ('Available', 'Preparing', 'Ready', 'Occupied')),
    health            TEXT NOT NULL DEFAULT 'Ok'
                      CHECK (health IN ('Ok', 'Dirty', 'Missing', 'Broken')),
    assigned_order_id INTEGER UNIQUE REFERENCES orders(id) ON DELETE RESTRICT,
    created_at        INTEGER NOT NULL,
    last_prepared_at  INTEGER,
    last_used_at      INTEGER,
    diagnostic        TEXT,
    CHECK (
        (state = 'Available' AND assigned_order_id IS NULL)
        OR (state IN ('Preparing', 'Ready', 'Occupied')
            AND assigned_order_id IS NOT NULL)
    )
);

CREATE INDEX ix_benches_assignment ON benches(assigned_order_id);

CREATE TABLE operations (
    id             INTEGER PRIMARY KEY AUTOINCREMENT,
    kind           TEXT NOT NULL,
    order_id       INTEGER REFERENCES orders(id) ON DELETE SET NULL,
    bench_id       INTEGER REFERENCES benches(id) ON DELETE SET NULL,
    state          TEXT NOT NULL
                   CHECK (state IN ('Running', 'Succeeded', 'Failed', 'Interrupted')),
    started_at     INTEGER NOT NULL,
    finished_at    INTEGER,
    log_path       TEXT NOT NULL,
    log_tail       TEXT,
    error_code     TEXT,
    error_message  TEXT,
    recovery_json  TEXT
);

CREATE INDEX ix_operations_running
    ON operations(state)
    WHERE state = 'Running';

CREATE INDEX ix_operations_order ON operations(order_id);
CREATE INDEX ix_operations_bench ON operations(bench_id);
```

Notes:

- `orders.id` is the order number. `benches.id` is the bench number. SQLite `AUTOINCREMENT` uses a
  persistent sequence and never reuses a deleted maximum.
- The `kitchen` table holds exactly one row, whose `id` is the kitchen id.
- Numbers are scoped to the kitchen database. Two kitchens can both have order `#001` and bench
  `Bench 01`.
- Timestamps are UTC Unix milliseconds.
- Status/state/health are stored as readable TEXT. The application maps them to enums.
- The `bench` row is the single owner of the order-to-bench assignment. A unique index makes the
  1:1 relationship enforceable by the database.
- `ON DELETE RESTRICT` prevents deleting an order that still owns a bench. The application clears
  the assignment first.
- `Paused` is reserved in the CHECK in v0 so v1 can enable pause with no table rebuild.
- Relationships: `orders` 1—0..1 `benches` through `benches.assigned_order_id`; `orders` 1—*
  `operations`; `benches` 1—* `operations`. The `kitchen` table has a single row.

### 10.4 Future migrations (not part of v0)

v1 chat metadata:

```sql
CREATE TABLE chat_sessions (
    id                  TEXT PRIMARY KEY,
    order_id            INTEGER NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    provider            TEXT NOT NULL,
    external_session_id TEXT,
    title               TEXT NOT NULL,
    status              TEXT NOT NULL,
    created_at          INTEGER NOT NULL,
    updated_at          INTEGER NOT NULL,
    UNIQUE (provider, external_session_id)
);

CREATE INDEX ix_chat_sessions_order ON chat_sessions(order_id, updated_at);
```

v1+ order dependencies:

```sql
CREATE TABLE order_dependencies (
    order_id            INTEGER NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    depends_on_order_id INTEGER NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    PRIMARY KEY (order_id, depends_on_order_id),
    CHECK (order_id <> depends_on_order_id)
);
```

Future order description is a nullable `description` column added by migration. v0 does not create
it. Chat transcripts are not stored by CodeKitchen in v1; they remain with the agent provider, and
only local session metadata is persisted.

### 10.5 Migrations

- Each database has ordered embedded SQL migrations.
- A migration runs in a transaction and records its version.
- The app refuses to open a database whose version is newer than the app supports.
- The global and per-kitchen databases migrate independently.
- Migration tests start from an empty file and apply every version.

### 10.6 Transactions and statelessness

- Each state change uses a short unit of work that loads what it needs and commits or disposes.
- Long external work (git, setup script, agent calls) happens between units of work, never inside a
  transaction. A reservation is committed before the external work starts.
- No repository instance caches entities across requests.
- No shared mutable list of orders/benches exists in the business layer.
- The operation semaphore and event channel are process infrastructure, not business state.
- SQLite WAL plus a single-writer-per-kitchen rule keeps concurrent reads responsive.

---

## 11. Frontend architecture

### 11.1 Pages and ownership

| UI | State model | APIs used |
| --- | --- | --- |
| Kitchen picker | `KitchenPickerState` | `IKitchenRuntime` recent kitchens |
| Setup dialog | `KitchenSetupState` | `IKitchenSetupApi`, `IGitRefsApi` |
| Shell / sidebar | `KitchenShellState` | events, activation |
| Order board | `OrderBoardState` | `IOrderBoardApi`, `IOrderApi` |
| Order details | `OrderDetailsState` | `IOrderApi`, `IBenchApi` |
| Benches | `BenchesState` | `IBenchApi` |
| Logbook | `LogbookState` | `ILogbookApi` |
| Settings | `SettingsState` | `IKitchenSetupApi`, `IAppSettingsApi` |
| Operation banner | `OperationFeedState` | `IKitchenEvents`, `IOperationApi` |

Pages do not call each other's state models. Shell navigation is the only shared UI state.

### 11.2 Shell

`KitchenUiComposition` creates the feature state models and passes them to `KitchenShell`:

- `OrderBoardState`, `OrderDetailsState`, `BenchesState`, `LogbookState`, `SettingsState`.
- `OperationFeedState`.
- `IKitchenActivationApi` for the focus-existing pump.
- Host `Window`.
- UI-only `ToastsState` and navigation.

The shell passes each page the model and DTOs it needs through page constructors or markup
constructor arguments. It does not pass the whole session into a card. Components receive a DTO and
an event/callback; the page model owns the API call.

QuickMarkup `provide`/`inject` is used for:

- `HostWindow`, for dialogs and pickers on Windows.
- `KitchenShellState`, for navigation.
- `ToastsState`.

It is not used as a substitute for constructor injection inside feature models.

The shell also starts one cancellable pump over `IKitchenActivationApi` and raises the window on
each request. The pump is cancelled and awaited when the shell composition is disposed; activation
failures are logged, not shown as errors because the running window is already the destination.

### 11.3 Operation feed

Starting an order or removing a bench can take a long time. `OperationFeedState`:

- Starts the command and tracks the task explicitly. No `_ =` and no `async void`.
- Is the only path for long-running mutations; cards and pages call it instead of the feature API
  directly, so the work survives navigation.
- Shows an operation banner with the current step and expandable log tail.
- Subscribes to `IKitchenEvents` for `OperationChanged`.
- Observes exceptions and maps them once to an inline error plus a toast.
- Keeps the task alive if the user navigates to another page.
- Stops gracefully when the kitchen session is disposed.

The application operation continues even if the UI navigates away because the work is owned by the
API call, not by the page. If the whole app closes, the operation row remains and reconciliation
marks it interrupted on next open.

`IKitchenEvents` is a broadcast to all subscribers, not a work queue with competing consumers. Each
`ReadAllAsync` caller gets its own subscription, and disposing the enumeration unsubscribes. A slow
subscriber must never block the publisher; notifications may be coalesced because an event only
means "refetch this target". The shell owns one pump per interested feature model and cancels it
with the session.

### 11.4 Board behavior

- The board shows both planned and active orders. The sidebar's order list shows active orders only;
  finished orders live in the Logbook.
- Active cards first, then planned cards, then the new-order button aligned left.
- Active cards show status, bench, branch, bench commands, and the primary "Mark as served" split
  button. v0 dropdown contains "Abandon"; if the bench is dirty, its confirmation offers
  "Discard changes and abandon".
- Bench commands: open order details, open in terminal, open in editor, open in file manager.
- Planned cards show the title, a Start split button, and a secondary Abandon action. The split
  dropdown opens the base branch picker.
- Start is disabled with a tooltip when the board's `KitchenCapacity` shows no bench can be obtained.
- Cards hitbox opens the order page. Action buttons use `AutomationProperties.AutomationId` for
  reliable UI tests.
- The board does not poll. It loads on open, applies returned DTOs, and reacts to events.

### 11.5 Order creation and start dialogs

- Create dialog: title only in v0; checkbox "Give this order a bench now".
- If checked: create then start. If start fails, the planned order remains and the error is shown.
- Setup dialog: preselect the saved default ref, else `RefCatalog.SuggestedDefaultRef` from
  `origin/HEAD`, else the first local branch.
- Start dialog: list local and remote-tracking refs from `RefCatalog`, preselect the kitchen default.
- The dialog does not run git. It submits a ref string and the application validates it.

### 11.6 Benches and Logbook

- Benches list shows number, state, health, assigned order, and a manage menu.
- Available + healthy: Delete, Release ownership.
- Dirty/missing: Recheck, Release ownership; delete only after explicit confirmation.
- Occupied: navigate to order.
- Sidebar shows a warning indicator when `OwnedBenches >= WarningLimit`.
- "Remove all unused benches" reports successes and failures per bench.
- Logbook shows finished orders; v0 has no recall/delete UI.

### 11.7 Frontend state rules

- `KitchenUiComposition` creates state models when the kitchen opens; pages and cards never construct
  their dependencies or fetch them from a service locator.
- Constructor parameters carry stable dependencies; reactive refs carry changing data. A component
  does not treat a constructor argument as reactive.
- State models are recreated when the kitchen changes.
- No DTO is mutated in place; replace the DTO in the reactive list.
- Collections use `ReactiveList<T>` or an observable source with keyed `foreach` to avoid rebuilding
  every card.
- Loading, empty, error, and busy states are explicit; a page never shows stale data as if it were
  current.
- Errors are shown inline with `Message`, expandable `Detail`, and `Hint`; transient notices use
  toasts. There is no silent failure.

A state model stays small and owns only its screen:

```csharp
[QuickRefs("""
    bool IsLoading = true;
    string? ErrorMessage;
    `IReadOnlyList<OrderCard>` Active = `Array.Empty<OrderCard>()`;
    `IReadOnlyList<OrderCard>` Planned = `Array.Empty<OrderCard>()`;
    `KitchenCapacity?` Capacity;
    """)]
partial class OrderBoardState
{
    readonly IOrderBoardApi _board;

    public OrderBoardState(IOrderBoardApi board) => _board = board;

    public async Task LoadAsync(CancellationToken ct)
    {
        IsLoading = true;
        var result = await _board.GetAsync(ct);
        IsLoading = false;

        if (!result.IsSuccess)
        {
            ErrorMessage = result.Error!.Message;
            return;
        }

        ErrorMessage = null;
        Active = result.Value!.Active;
        Planned = result.Value.Planned;
        Capacity = result.Value.Capacity;
    }
}
```

Pages bind to these values and call `LoadAsync`; cards receive a DTO and a callback for actions. A
card never calls an API directly.

### 11.8 Settings

v0 Settings edits the kitchen profile (default base ref, setup script, bench warning/max limits,
bench root) through `IKitchenSetupApi`, and the app-level editor/terminal commands through
`IAppSettingsApi`. Saving re-validates the default ref and the limit relationship. Changing the
bench root does not move existing benches.

Editing the setup script does not run it. It takes effect on the next bench activation.

### 11.9 Visual design: Fluent first

The UI follows the native WinUI/Fluent look. Native styling is the default; custom styling needs a
reason.

- Use built-in controls and their default styles: `NavigationView`, `SplitButton`, `ContentDialog`,
  `InfoBar`, `ProgressRing`, `MenuFlyout`, `ListView`.
- Use theme resources for colors, brushes, spacing, and typography. No hex colors, custom brushes, or
  hardcoded pixel sizes when a theme resource exists.
- Support light, dark, and high contrast. Never assume a specific background or foreground color.
- Do not apply Card background or Card stroke to interactive controls; that deviates from Fluent.
- Use built-in `FontIcon`/`SymbolIcon` glyphs instead of image assets for actions and status.
- Let layout size itself with auto/star sizing and standard spacing; do not hardcode widths to match
  a screenshot.
- Use only built-in motion (`ProgressRing`, theme transitions).
- Every action has `AutomationProperties.AutomationId`, a keyboard path, and a visible focus state.
- If a custom visual is truly necessary, keep it to the status glyphs and document why next to the
  style.

These rules apply equally inside QuickMarkup markup; a custom brush in markup is the same violation
as one in C#.

---

## 12. Concurrency, async, and failure model

### 12.1 One instance per kitchen

The app holds an exclusive OS file lock at `kitchens/{id}/.lock` for the session lifetime and opens a
small activation endpoint (Unix domain socket or named pipe) named from the kitchen id.

A second instance that resolves the same `git_common_dir`:

1. Fails to acquire the lock.
2. Connects to the owner's activation endpoint with a short timeout and sends `activate`.
3. The owner acknowledges receipt and publishes a `KitchenActivationRequest` through
   `IKitchenActivationApi`; the shell's pump raises and focuses the window, best effort.
4. The second instance exits successfully. This is a handoff, not an error.

If the endpoint is unreachable or times out, the second instance shows the existing "kitchen is
already open" error. Window focus is best effort and never changes a successful handoff. The
single-instance guarantee is the file lock.

The lock and endpoint are released automatically when the process dies, so there is no stale lock
file to clean up. Different kitchens can be open in different instances; their per-kitchen databases
are independent, and the global `kitchens.db` uses the same WAL and busy-timeout rules for the short
registry writes.

### 12.2 Serialized git mutations

All branch/worktree mutations in a kitchen go through one serialized gate. Start, finish, bench
removal, and future merge operations cannot run concurrently. This is deliberately conservative:
git worktree metadata is shared mutable state, and parallel mutations create hard-to-reproduce
failures. Reads remain concurrent.

The gate is process-local and is sufficient because of the single-instance lock. If the app later
gains a second writer, the gate must move to a cross-process primitive.

### 12.3 Async rules

- Every I/O call is async and flows a `CancellationToken` where cancellation is meaningful.
- Git mutations do not expose cancellation. The caller waits for the operation to finish or fail.
- No UI thread blocking, `Task.Wait`, or `.Result`.
- No discard of tasks. Background work is owned by a service with explicit start/stop.
- Process output is read asynchronously; large output goes to the log file and only the tail is kept
  in memory/DB.

### 12.4 Error policy

- Expected domain/git/filesystem failures are `Result` errors with a code, message, detail, and
  hint.
- Git stderr is preserved verbatim in `Detail`; the UI never paraphrases a git failure as the only
  explanation.
- Unexpected exceptions are logged with the operation id and mapped to `Unexpected` at the API
  boundary.
- A failed destructive operation never auto-resets a worktree. The user sees the recovery commands
  or the next safe action.

---

## 13. Safety and ownership rules

1. CodeKitchen only acts on branches referenced by an order row and worktrees referenced by a bench
   row.
2. It never adopts an existing directory or worktree as a bench. A new bench path must not exist;
   an existing unowned path is an error, not an invitation to delete it.
3. A bench path must remain under the configured bench root (after canonicalization) for any
   automatic creation or deletion.
4. Removing a bench uses `git worktree remove` on a registered worktree. A missing registration does
   not authorize deleting arbitrary files.
5. Available benches are never used while `Health != Ok`.
6. An occupied bench cannot be removed or released; the order must be served or abandoned first.
7. Order branch deletion/unlink is not exposed while the order is cooking.
8. Deleting a finished order releases branch ownership. Branch deletion is always a separate
   explicit choice.
9. Setup scripts are trusted local user code, run without elevation, in the bench directory, with
   the output captured. They are never run during setup validation.
10. No operation reads or writes outside the kitchen database, its log directory, its bench root,
    and the repository's git metadata.
11. Destructive resets are limited to the explicit "abandon and discard" flow and require a fresh
    check plus confirmation.
12. Errors that cannot be recovered in v0 are shown as diagnostics; CodeKitchen does not guess and
    does not silently repair user data.

---

## 14. Testing strategy

### 14.1 Unit tests (`CodeKitchen.Application.Tests`)

- Order lifecycle transitions and invalid transitions.
- Bench lifecycle, health, and assignment invariants.
- Branch slug generation, truncation, and collision suffixing.
- Base ref parsing (remote vs local with slashes).
- Bench selection and limit rules.
- Start/finish orchestration with fake repositories and fake git.
- Failure paths: dirty bench, missing branch, wrong checked-out branch, in-progress rebase,
  setup script failure, DB commit failure.
- Operation journal and event publication ordering.
- Reconciliation decisions.

### 14.2 Git integration tests (`CodeKitchen.Git.Tests`)

- Create a temporary repository and a second worktree.
- Real `git worktree add`, checkout, detach, remove, and prune.
- Branch existence, remote-tracking refs, fetch failure behavior.
- Cleanliness detection with untracked but not ignored files.
- In-progress rebase/cherry-pick detection.
- Parsing `git worktree list --porcelain`.
- No test writes outside its temporary directory.

### 14.3 Storage tests (`CodeKitchen.Storage.Tests`)

- Migrations from an empty database.
- Foreign keys, unique assignment, check constraints.
- `AUTOINCREMENT` never reuses deleted order/bench numbers.
- WAL and busy-timeout behavior.
- Concurrent read while one writer commits.
- Repository mapping for every query used by the board, benches, logbook, and operation log.

### 14.4 Hosting tests (`CodeKitchen.Hosting.Tests`)

- Open an unregistered repository and create the global registry row.
- Reopen an existing kitchen and reuse its id.
- Second open of the same kitchen activates the owner and returns `ActivatedExistingInstance`.
- Second open falls back to `KitchenLocked` when the activation endpoint is unreachable.
- Opening a linked worktree maps to the same kitchen identity.
- A failed open releases the lease and leaves no half-built session.
- `CloseKitchenAsync` disposes the session and releases the lease.
- Per-kitchen provider disposal releases resources.

### 14.5 Architecture tests (`CodeKitchen.Architecture.Tests`)

- `CodeKitchen.Contracts` has no project references.
- `CodeKitchen.Application` does not reference Storage, Git, Platform, Hosting, or the UI.
- The UI assembly does not reference storage/git/platform implementations.
- No type outside adapters references `Microsoft.Data.Sqlite` or `System.Diagnostics.Process`.

### 14.6 UI verification

UI behavior is verified with the Uno app tooling against a temporary repository:

- First run -> setup dialog -> board, with `origin/HEAD` preselected when present.
- Create planned order.
- Start with default base, custom base, and remote base.
- Start at the limit with and without an available bench.
- Dirty an available bench and verify it is refused.
- Fail the setup script; verify safe benches are released and Retry still works.
- Abandon a dirty bench with discard, and verify the order is abandoned and the bench available.
- Finish served, verify bench is available and branch is detached.
- Remove a bench and verify the worktree is gone.
- Open another kitchen and verify the old composition and state models are disposed.
- Second instance focus-existing handoff, or its lock-error fallback.

### 14.7 Native AOT verification

- CI publishes the desktop app with `-p:PublishAot=true -p:TrimmerSingleWarn=false` on each host
  that produces a release.
- AOT publish is not part of the inner build loop; the analyzers catch most regressions first.
- Fail when a warning originates in a CodeKitchen assembly. Uno's own Win32, macOS, and WebView
  warnings are recorded as external.
- A headless test host that composes the backend is AOT-published and run, so storage, git, and
  hosting are exercised in native code. GUI behavior stays covered by the UI verification above.

---

## 15. Scope and extension points

### 15.1 v0

- Local only.
- Kitchen registry, setup, single-instance lock, focus-existing handoff.
- Order board: planned and active.
- Create, start, serve, abandon, and abandon-with-discard.
- Bench creation, reuse, preparation script, safe auto-release on failed activation, health, delete,
  release ownership, remove-all-unused.
- Logbook: read-only list.
- Open in terminal/editor/file manager.
- Reconciliation and operation logs.
- No chat, pause, description, dependencies, recall, branch cleanup, diff view, push, PR/MR,
  `mr`, scheduled cleanup, or violation recovery UI.

### 15.2 v1: chat sessions

`CodeKitchen.Agents` is added. It implements an agent port defined by Application:

```csharp
public interface IAgentProvider
{
    string ProviderId { get; }
    Task<Result<AgentSessionRef>> CreateSessionAsync(
        CreateAgentSessionRequest request,
        CancellationToken ct);

    IAsyncEnumerable<AgentEvent> ReadEventsAsync(
        string externalSessionId,
        CancellationToken ct);

    Task<Result> SendPromptAsync(
        AgentPrompt prompt,
        CancellationToken ct);
}
```

- ACP is the first implementation.
- An OpenCode v2 implementation is added behind the same port.
- `chat_sessions` stores local metadata only.
- Session states map to the card icons from the product direction:
  question, permission request, working, completed, idle.
- Order/bench services never reference an agent provider. Chat is a separate feature that uses the
  order's bench path and branch.
- The frontend chat page borrows the UnoVibe message/tool-view rendering ideas, but not its provider
  wiring: chat state is its own model and API.

### 15.3 v1.1: git review and merge

- `IGitReviewApi` for diff, stage/unstage, commit, push.
- `IMergeTool` adapter for my-cli `mr`/`mr-diff`.
- Detection by `mr-diff` availability.
- Merge delegated to `mr merge` with the flags from the product direction.
- Missing merge tool disables merge only.
- Order remains cooking until merge succeeds.
- Publishing a PR/MR does not change the order state.

### 15.4 Later

- Pause/resume.
- Order dependencies.
- Recall and logbook management.
- Branch cleanup advisor and scheduled prompt. Staleness uses the order's finished state, not a
  merge check. A branch is deletable only when it is finished, not checked out, not the recorded
  `base_ref` of any unfinished order, and not referenced by any worktree's `mr base`.
- Remote kitchen. The Contracts boundary, async APIs, ports, and stateless application services are
  the preparation: a remote host implements the same feature APIs and the UI does not change.
- CodeKitchen-owned agent loop with a user-provided OpenAI-compatible key.

---

## 16. Implementation order

1. Create the solution projects, Contracts, DI skeleton, and architecture tests.
2. Add global/per-kitchen SQLite, migrations, registry, and unit-of-work tests.
3. Add git probe/worktree/branch adapters with real repository tests.
4. Add platform process, filesystem, instance coordination, log, and launcher adapters.
5. Implement Hosting open/close, single-instance coordination, and reconciliation.
6. Implement setup dialog and ref catalog.
7. Implement order create/board and the planned card.
8. Implement start: bench reservation, worktree/branch creation, setup script, journal, failure
   recovery.
9. Implement finish served/abandon, bench release, and detach.
10. Implement benches page actions and the operation feed.
11. Implement logbook read-only and settings.
12. Add v0 UI polish, diagnostics, and end-to-end verification.
13. Start v1 with the agent port and ACP adapter.

Each step should leave the app runnable. v0 is not a throwaway prototype: the contracts and
persistence written in steps 1-5 stay for v1.

---

## 17. Decisions

### Architecture

- One application window owns exactly one kitchen; opening another disposes the first.
- Product terms are used in code where they describe the product concept.
- `Contracts` is separate from `Application` so the UI cannot accidentally depend on business or
  infrastructure types.
- The UI project is renamed `CodeKitchen.FE`; the application title and executable remain
  `CodeKitchen`.
- `KitchenUiComposition` is the frontend composition root. It constructs state models and pages and
  owns their lifetime; QuickMarkup components never see an `IServiceProvider`.
- QuickMarkup constructor parameters are the frontend injection point. Constructor args carry stable
  dependencies; reactive refs carry changing data.
- `provide`/`inject` is reserved for stable shell context, not business services.
- Native AOT is a supported publish mode. Libraries are AOT-compatible, the app is AOT-published
  per host, and the UI graph is constructed statically without reflection.
- The bench row owns the order assignment; the order does not store a bench id.
- Bench lifecycle and health are separate axes; a bench can be occupied and dirty/missing at the same
  time.
- Start reuses a healthy available bench even when the owned count is at the maximum. The maximum
  prevents creating new benches, not using existing ones.
- Start/finish commands are non-cancellable and serialized; queries are cancellable.
- Operations are written before git/filesystem mutations and reconciled after a crash.
- v0 creates no chat, dependency, or description tables. `Paused` is reserved only to avoid a
  destructive CHECK migration.

### Behavior

- Normal finish requires a clean bench. "Abandon and discard changes" is a separate destructive
  flow with a fresh check and confirmation, and it is exposed in v0.
- A failed activation releases the bench reservation automatically when the safety check passes, and
  surfaces Retry. Unsafe failures keep the reservation with a health diagnostic.
- The setup dialog suggests `origin/HEAD` when no default ref is saved yet.
- Releasing a bench detaches its HEAD best-effort so the served branch is no longer checked out and
  can later be cleaned up.
- A second instance that resolves the same kitchen activates the owner's window when the platform
  allows it, then exits; otherwise it shows the lock error.
- The frontend is Fluent-first: native controls and theme resources, no custom brushes or hardcoded
  sizes unless a theme resource cannot express the design.
- Agent guardrails live in `AGENTS.md`. `agents-doc/` is added only for area detail that neither
  that file nor this document covers; both point here and to the product direction instead of
  duplicating them.

No open question blocks v0.

---

## 18. Agent guardrails

`AGENTS.md` is the entry point for coding agents. `agents-doc/` is added only for area detail that
neither that file nor this document covers. Both point to `CodeKitchen Product Direction.md` and
this document instead of duplicating them.

Rules adopted from the UnoVibe agent contract, adapted to CodeKitchen:

- Documentation principle: code is the source of truth; document only decisions, constraints,
  banned patterns, and external contracts. Removed behavior is removed everywhere. No revision
  residue.
- Fluent-first UI: native controls and theme resources; no custom colors, brushes, or hardcoded
  sizes unless nothing native expresses the design.
- No fire-and-forget async: no `_ =`, no `async void`; background work is owned and cancellable.
- No blanket refresh-all. Mutations return the affected DTO; events identify the affected entity.
- Single source of truth, state isolation on kitchen change, and `null` means absent.
- Load the QuickMarkup skill before writing or editing QuickMarkup.
- Central package management. Update the Uno SDK version in `global.json`; never bump individual
  Uno packages.
- Markdown lines stay under 150 characters; run `scripts/validate-markdown-lines.sh`.
- Windows portability: four-argument `Thickness`, explicit brushes, and window-bound dialogs through
  a helper.

CodeKitchen-specific guardrails:

- Respect the layer boundaries. No git, SQL, filesystem, or process calls outside the adapter that
  owns them; the frontend talks only to feature APIs.
- Never run destructive git on a user repository outside the defined, confirmed flows. No
  `reset --hard`, `clean`, branch deletion, or worktree removal from a test or ad-hoc command.
- Tests use temporary repositories and a temporary `CODEKITCHEN_HOME`, never the user's kitchen.
- Long external work happens between short units of work, never inside a database transaction.
- Do not stage or commit changes unless the user asks.
- QuickMarkup dependencies flow through `[QuickMarkupConstructor]` parameters or markup tag
  arguments. Do not add a service locator, a god provider, or an `IServiceProvider` in a component.

---

## Appendix A: File structure

```text
CodeKitchen/
  AGENTS.md
  CodeKitchen.slnx
  Directory.Build.props
  Directory.Packages.props
  global.json

  CodeKitchen.Contracts/
    Api/
      IKitchenRuntime.cs
      IKitchenSession.cs
      IKitchenSetupApi.cs
      IOrderBoardApi.cs
      IOrderApi.cs
      IBenchApi.cs
      ILogbookApi.cs
      IGitRefsApi.cs
      IWorkspaceApi.cs
      IOperationApi.cs
      IKitchenEvents.cs
      IKitchenActivationApi.cs
      IAppSettingsApi.cs
    Common/
      Result.cs
      KitchenError.cs
      KitchenErrorCode.cs
    Kitchens/
      KitchenProfile.cs
      KitchenOpenResult.cs
      KitchenActivationRequest.cs
      RecentKitchen.cs
      AppSettings.cs
      SaveKitchenSetupRequest.cs
    Orders/
      OrderStatus.cs
      OrderCard.cs
      OrderDetail.cs
      OrderBoard.cs
      KitchenCapacity.cs
      CreateOrderRequest.cs
      StartOrderRequest.cs
      FinishOrderRequest.cs
    Benches/
      BenchState.cs
      BenchHealth.cs
      BenchInfo.cs
      BenchList.cs
      BenchRemovalReport.cs
    Git/
      RefCatalog.cs
      RemoteRef.cs
    Operations/
      OperationInfo.cs
    Events/
      KitchenEvent.cs

  CodeKitchen.Agents/                 (v1)
    Acp/
    OpenCode/
    DependencyInjection.cs

  CodeKitchen.Application/
    Domain/
      Kitchens/
        Kitchen.cs
        KitchenSetup.cs
      Orders/
        Order.cs
        OrderLifecycle.cs
        OrderBranchName.cs
      Benches/
        Bench.cs
        BenchLifecycle.cs
      Operations/
        OperationRecord.cs
        OperationStart.cs
    Abstractions/
      Persistence/
        IKitchenRegistry.cs
        IAppSettingsStore.cs
        IKitchenRepository.cs
        IOrderRepository.cs
        IBenchRepository.cs
        IOperationRepository.cs
        IUnitOfWork.cs
        IUnitOfWorkFactory.cs
      Git/
        IGitProbe.cs
        IGitBranches.cs
        IGitWorktrees.cs
        GitResult.cs
        WorktreeInfo.cs
        WorktreeStatus.cs
      Platform/
        IProcessRunner.cs
        IFileSystem.cs
        IClock.cs
        IKitchenPathLayout.cs
        IKitchenInstanceCoordinator.cs
        IWorkspaceLauncher.cs
        IOperationLogStore.cs
      Operations/
        IOperationJournal.cs
      Events/
        IKitchenEventPublisher.cs
    UseCases/
      Kitchens/
        OpenKitchenHandler.cs
        OpenKitchenContext.cs
        SaveKitchenSetupHandler.cs
        ReconcileKitchenHandler.cs
      Orders/
        CreateOrderHandler.cs
        StartOrderHandler.cs
        FinishOrderHandler.cs
        OrderBoardQuery.cs
        OrderDetailsQuery.cs
      Benches/
        BenchListQuery.cs
        RemoveBenchHandler.cs
        ReleaseBenchOwnershipHandler.cs
        RemoveUnusedBenchesHandler.cs
      Operations/
        OperationJournal.cs
      Git/
        ListRefsQuery.cs
        BaseRefResolver.cs
    Mapping/
      OrderMapping.cs
      BenchMapping.cs
    KitchenSession.cs
    DependencyInjection.cs

  CodeKitchen.Storage.Sqlite/
    Migrations/
      Global/001_initial.sql
      Kitchen/001_initial.sql
    SqliteConnectionFactory.cs
    SqliteSchemaMigrator.cs
    SqliteKitchenRegistry.cs
    SqliteAppSettingsStore.cs
    SqliteUnitOfWork.cs
    Repositories/
      KitchenRepository.cs
      OrderRepository.cs
      BenchRepository.cs
      OperationRepository.cs
    DependencyInjection.cs

  CodeKitchen.Git/
    GitProcess.cs
    GitResultFactory.cs
    GitProbe.cs
    GitBranches.cs
    GitWorktrees.cs
    Parsing/
      WorktreeListParser.cs
      RefNameParser.cs
    DependencyInjection.cs

  CodeKitchen.Platform/
    ProcessRunner.cs
    ShellRunner.cs
    FileSystem.cs
    SystemClock.cs
    KitchenPathLayout.cs
    KitchenInstanceCoordinator.cs
    WorkspaceLauncher.cs
    OperationLogStore.cs
    DependencyInjection.cs

  CodeKitchen.Hosting/
    CodeKitchenRuntime.cs
    KitchenSessionFactory.cs
    KitchenContext.cs
    AppSettingsApi.cs
    DependencyInjection.cs

  CodeKitchen.FE/
    App.xaml.cs
    MainPage.cs
    Composition/KitchenUiComposition.cs
    Pages/
      Picker/KitchenPickerPage.cs
      Setup/KitchenSetupDialog.cs
      Shell/KitchenShell.cs
      Shell/Sidebar.cs
      Board/OrderBoardPage.cs
      Board/OrderCard.cs
      Board/CreateOrderDialog.cs
      Board/StartOrderDialog.cs
      Order/OrderPage.cs
      Benches/BenchesPage.cs
      Logbook/LogbookPage.cs
      Settings/SettingsPage.cs
    Components/
      OrderStatusIcon.cs
      BenchCommands.cs
      OperationBanner.cs
      ConfirmDialog.cs
      EmptyState.cs
      ErrorView.cs
    State/
      KitchenPickerState.cs
      KitchenSetupState.cs
      KitchenShellState.cs
      OrderBoardState.cs
      OrderDetailsState.cs
      BenchesState.cs
      LogbookState.cs
      OperationFeedState.cs
      SettingsState.cs
      ToastsState.cs
    Services/
      Navigation.cs

  tests/
    CodeKitchen.Application.Tests/
    CodeKitchen.Git.Tests/
    CodeKitchen.Storage.Tests/
    CodeKitchen.Hosting.Tests/
    CodeKitchen.Architecture.Tests/
```
