# CodeKitchen Gallery — High Level Design

Status: draft implementation contract for the Gallery described in
`Gallery Product Direction.md`. That document is authoritative for purpose and
activation behavior; this document is authoritative for how the Gallery is
built. It changes no backend contract, persistence, or product page behavior.

## 1. Decisions

| Decision | Choice |
| --- | --- |
| Where it lives | `CodeKitchen.FE` only, in a new `Gallery/` folder. No backend, Contracts, or Hosting change |
| How it is reached | Launch switches parsed before the Uno host starts (`--gallery`, `CODEKITCHEN_GALLERY`) |
| What it renders | The real shared and feature components, fed with fake DTOs constructed in the Gallery |
| Backend use | None. No `IKitchenRuntime` provider is built, no kitchen opens, no feature API is called |
| Fake implementations | None. There are no mock `IChatApi`/session implementations; samples construct DTO records directly |
| Section dispatch | An explicit enum and `switch` creating sections with `new`. No reflection, scanning, or string-based navigation |
| Build inclusion | Compiled in every build, reachable only through the launch switches |
| State | One gallery-local event log and local sample state. Nothing persists |

Compiling the Gallery in every build is deliberate. A `DEBUG`-only Gallery
would make release binaries unverifiable for support reproduction and would
split the code path by configuration. The launch switch is the gate: without
it the Gallery type graph is never constructed, and it holds no data, opens
no files, and starts no processes in that case.

## 2. Launch contract

### 2.1 Parsing

`GalleryLaunchOptions.Parse` is a pure function of the argument list and the
environment value, so it is unit-testable without starting Uno:

```csharp
public enum GallerySectionId
{
    Overview, Foundations, Shared, Controls, Orders, Benches, Chat, Forms, Feedback
}

public sealed record GalleryLaunchOptions(
    bool IsGallery,
    GallerySectionId Section,
    string? UnknownSection)
{
    public static GalleryLaunchOptions Disabled { get; } = new(false, GallerySectionId.Overview, null);
    public static GalleryLaunchOptions Parse(IReadOnlyList<string> args, string? environmentValue) { /* section 2.2 */ }
}
```

Section identifiers map case-insensitively: `overview`, `foundations`,
`shared`, `controls`, `orders`, `benches`, `chat`, `forms`, `feedback`.

### 2.2 Resolution rules

1. Recognized command-line forms: `--gallery`, `--gallery=<value>`, and
   `--gallery <value>`. The space form consumes the next argument only when
   it exists and does not start with `-`.
2. Environment values that enable: `1`, `true`, `yes`, `on`, or a section
   identifier. Values that disable: empty, `0`, `false`, `no`, `off`
   (after trimming, case-insensitive).
3. `--gallery=off` (and the other disabling values in the space form)
   disables the Gallery even when the environment enables it.
4. Otherwise the Gallery is enabled when a command-line flag is present or
   the environment enables it.
5. Section resolution: the command-line section if one was named, else the
   environment section if one was named, else `Overview`.
6. An unrecognized section token enables the Gallery at `Overview` and is
   preserved in `UnknownSection` for the shell to display. Parsing never
   throws on user input.
7. Unrelated arguments are ignored. A folder argument does not open a
   kitchen while the Gallery is enabled.

### 2.3 Wiring

Options flow from `Program.Main` into `App` through the Uno host factory —
the only construction site — captured immutably, never through a static
mutable store:

```csharp
// Platforms/Desktop/Program.cs
var launch = GalleryLaunchOptions.Parse(args,
    Environment.GetEnvironmentVariable("CODEKITCHEN_GALLERY"));
var host = UnoPlatformHostBuilder.Create()
    .App(() => new App(launch))
    /* ... unchanged ... */
    .Build();
```

`App` keeps its construction explicit: the factory passes the parsed options,
and a parameterless path, if generated Uno activation needs one, delegates to
`GalleryLaunchOptions.Disabled`. In `OnLaunched`, the Gallery branch runs
before any hosting provider is built:

```csharp
if (_launch.IsGallery)
{
    _gallery = new GalleryComposition(_launch, new WindowDialogService(window));
    window.Child = _gallery.CreateShell();
    return;
}
```

The normal path (`ServiceCollection`, `IKitchenRuntime`, picker) is
unchanged and is not executed in Gallery mode. Consequently
`CODEKITCHEN_HOME`, the kitchen registry, and the single-instance lock are
never touched by a Gallery launch. Window close disposes the Gallery
composition, mirroring how `KitchenUiComposition` is disposed today.

The window-bound `WindowDialogService` is still constructed because dialog
samples must use the same awaited `ContentDialog` path as product pages.
That is the only product service the Gallery reuses.

## 3. Composition and file layout

All Gallery code lives under `CodeKitchen.FE/Gallery/` so it cannot be
mistaken for a product page or a kitchen route:

```text
CodeKitchen.FE/
  Gallery/
    GalleryLaunchOptions.cs     pure parser + section enum
    GalleryComposition.cs       owns the event log and the shell; factory switch
    GalleryShell.cs             NavigationView pane + banner + content host
    GallerySampleData.cs        deterministic fake DTOs
    GalleryEventLog.cs          capped, in-memory intent log ([QuickRefs] state)
    Sections/
      OverviewSection.cs
      FoundationsSection.cs
      SharedComponentsSection.cs
      ControlsSection.cs
      OrdersSection.cs
      BenchesSection.cs
      ChatSection.cs
      FormsSection.cs
      FeedbackSection.cs
```

`GalleryComposition` is the frontend composition root for this mode, in the
same sense `KitchenUiComposition` is for a kitchen: it creates the shell,
owns its lifetime, and is disposed with the window. It receives only the
launch options and the dialog service — no runtime, session, or API.

`GalleryShell` mirrors `KitchenShell`'s proven shape rather than inventing a
second one:

- A native `NavigationView` whose items come from an explicit
  `GallerySectionId`-to-title/icon mapping method.
- A header banner above the content host stating that sample data is fake
  and no kitchen is open, plus the `UnknownSection` warning when present.
- A scrollable content region with `KitchenMetrics.PageInsets`.
- Route changes dispose the previous section (`DisposeEffects()`) before
  creating the next with an explicit `new` selected by `switch`, then select
  the matching navigation item without re-entering the selection handler.
- Selection starts at the launch section. There is no data loading to await;
  sections are synchronous sample compositions.

Sections are ordinary QuickMarkup components. Their only constructor
dependency is the shared `GalleryEventLog` (stable for the window lifetime),
plus `WindowDialogService` for the Forms section. Constructor arguments are
stable dependencies; anything that changes goes through refs, per the
frontend rules.

## 4. Prerequisite component extractions

Two presentations are currently inline markup inside product surfaces. The
Gallery must not copy them — a copy would diverge from the product on the
next edit. Each is extracted first, the product surface is rewired to use it,
and the Gallery then reuses the same component. This is subtract-before-add:
the extraction lands as its own slice with the app verified after each move.

1. **Chat timeline pieces** from `Pages/Order/ChatSessionPage.cs`: extract
   `ChatMessageBubble` (speaker, markdown text, user/agent alignment),
   `ChatTurnDivider` (status text), `ChatPermissionCard`, and
   `ChatQuestionCard` into `Features/Chat/Components/`. Cards raise typed
   events (option chosen, answers submitted, option toggled) exactly as the
   other feature components do; the page keeps owning state calls. The
   extracted components must accept the capability gate as their inputs so
   the page and the Gallery make the same show/hide decision.
2. **Shell feedback banners** from `Pages/Shell/KitchenShell.cs`: extract
   the running-operation banner, the operation-error banner (with log
   toggle), and the toast banner into domain-neutral components under
   `DesignSystem/Components/` (for example `OperationFeedBanner` and
   `ToastBanner`), bound to plain inputs rather than `OperationFeedState`
   or `ToastsState` — those states depend on API-backed services the Gallery
   must not construct. `KitchenShell` passes its state values in; the
   Gallery passes sample values in.

No other product change is in scope. If a future component cannot be shown
without an API behind it, that is a signal to extract its presentation, not
to fake the API.

## 5. Sample data

`GallerySampleData` is a static factory of deterministic DTOs in the Gallery
folder. It constructs the same immutable records the product renders —
`OrderCard`, `BenchInfo`, `BenchRef`, `KitchenCapacity`, `ChatToolActivity`,
`ChatConfigurationOption`, `ChatPermissionRequest`, `ChatQuestionRequest`,
and so on — with fixed timestamps (`DateTimeOffset` constants), fake titles
prefixed as samples, and fake paths under a `gallery` folder name. It never
reads the clock, environment, file system, or a real repository.

Coverage is by matrix, not by anecdote:

- Orders: each `OrderStatus`; `PlannedOrderCard` with `CanStart` true and
  false; `ActiveOrderCard` with a healthy bench, a dirty bench, a null bench,
  and a diagnostic.
- Chat status: each `OrderChatActivity`, each with `HasUnavailableSession`
  false and the unavailable variant shown separately.
- Benches: each `BenchState` crossed with the health values that change
  presentation (`Ok`, `Dirty`, `Missing`, `Broken`), assigned and unassigned;
  capacity below warning, at warning, and at maximum.
- Chat tool activity: each `ChatToolKind` at least once, each
  `ChatToolStatus`, with summary/content (expanded), without details (plain
  row), and with title-fallback cases (title only, name only, neither).
- Shared: each `StatusTone`; `InlineError` with and without detail;
  `LoadingState` active and inactive.

`ChatTranscript` (in `State/`) is reused as-is for the chat timeline sample:
the Gallery feeds it `ChatMessageChunk`/`ChatToolActivity` events and renders
through the extracted components. Its bounds (message count and length caps)
apply unchanged, which also exercises them.

## 6. Interaction model

Component events terminate in the Gallery. Each section wires the events its
components raise to `GalleryEventLog.Add(...)` with a stable, greppable
format such as `Orders.ServeRequested #012`, so a reviewer (or UI tooling
reading automation IDs) can confirm the wiring fired. The log:

- is an in-memory list capped at 100 entries, newest first;
- renders in a footer panel of the shell, visible from every section;
- persists nothing and is discarded on window close.

Local consequences are allowed only inside the Gallery: expanders expand,
pickers hold a local selection, forms hold local drafts, dialogs open and
close. Mutation-named actions (Serve, Abandon, Delete, Start, permission
answers) log intent and change no sample state, so re-clicking behaves
identically. Disabled samples are disabled by their DTO/state inputs, never
by omitting the event handler.

Every interactive sample carries the automation ID and accessible name the
product uses where one exists, suffixed or left identical only when the ID
cannot collide with a product surface on screen — the Gallery is a separate
window, so product IDs are reused verbatim. This lets the same UI tooling
scripts drive Gallery samples that drive product pages.

## 7. Section-by-section construction

Each section is a list of labelled samples: a `SectionHeading` per group and
a short caption naming the component and state. Samples use
`KitchenMetrics` spacing and `KitchenTheme` brushes exactly as product pages
do; the Gallery invents no visual values of its own.

- **Overview** — purpose, launch switches, sample-data rules, and the
  unknown-section warning when applicable. Static text through shared
  components.
- **Foundations** — one swatch row per `KitchenTheme` brush (brush chip plus
  its role name beside it, never text on the chip; a missing brush in the
  current theme renders as an explicit "no brush" note rather than
  throwing), and a metrics table listing every `KitchenMetrics` constant by
  referencing the constant itself. The table is hand-listed: adding a token
  requires adding its row, enforced by review rule (section 9), because
  reflection over the constants is banned by Native AOT rules.
- **Shared** — `PageHeading` (with and without description), `SectionHeading`,
  `EmptyState`, `LoadingState` (active/inactive), `InlineError` (with/without
  detail), `IconActionButton` (invocations logged), `SymbolGlyph` (the
  symbols the app uses), `StatusLabel` in every tone.
- **Controls** — the native controls present in product markup, each in its
  product configuration: `Button`, `SplitButton` with `MenuFlyout`,
  `TextBox`, `NumberBox`, `CheckBox`, `ComboBox` (typed item template),
  `ProgressRing`, `ProgressBar`, `Expander`, `NavigationViewItem` states.
  Only controls already used by the app appear.
- **Orders** — the section 5 order matrix, with every card event logged.
- **Benches** — the section 5 bench matrix and capacity variants, with every
  `BenchRow` event logged.
- **Chat** — tool activity matrix, `ChatConfigurationPicker` in idle/busy/
  changed states (Apply logs the setting), `ChatMarkdownText` over a sample
  exercising headings, emphasis, code, quote, lists, divider, and a safe
  link, plus the extracted message/turn/permission/question components fed
  from `ChatTranscript`. Capability-gated samples are shown both ways by
  constructing summaries with the capability on and off.
- **Forms** — `CreateOrderForm` (valid and validation-message states),
  `StartOrderForm` over fake base-ref options, `BenchRemovalForm`, and
  buttons opening the real dialog hosts for create/start/remove and a
  destructive confirmation built the product way (Cancel in the secondary
  slot, destructive action in primary, `DefaultButton=Secondary`). Dialog
  completion logs intent; nothing else happens.
- **Feedback** — the extracted operation banners in running, error-with-log,
  and error-collapsed states; `ToastBanner` driven by a real `ToastsState`
  (pure frontend state, no API behind it, so it is safe to construct);
  `InlineError` and `LoadingState` error-path samples.

## 8. Theming and accessibility

- A segmented choice in the header sets `Application.Current.RequestedTheme`
  to Default, Light, or Dark for the Gallery window. Because Gallery mode
  never builds the product composition, changing the app theme there can
  affect nothing else in the process.
- High contrast is not forced by the Gallery; it follows the OS theme, and
  Foundations swatches must tolerate brushes that resolve differently or not
  at all in high contrast.
- Follow the frontend accessibility contract unchanged: keyboard paths,
  visible focus, accessible names, tooltips on icon-only actions, status by
  text and icon in addition to color, no nested interactive controls.
- The shell follows the `KitchenShell` pattern for navigation selection
  feedback suppression so programmatic selection does not re-enter the
  handler.

## 9. Maintenance rules

These are review requirements, to be recorded in
`agents-doc/ui-design-system.md` when the Gallery lands:

- Adding a shared or feature component, a `KitchenMetrics` token, a
  `KitchenTheme` role, or a new enum value that changes presentation
  requires a Gallery sample in the same change.
- A component branch that cannot be reached from the Gallery needs a stated
  reason in the pull request, not silent omission.
- Sample data stays deterministic and fake. No sample may reference a real
  path, timestamp-now, or developer-machine value.
- Gallery sections never gain a dependency on Contracts APIs beyond DTO
  types, on Hosting, or on any adapter. The FE project reference graph is
  unchanged, so this is also an architecture-test concern if a test is added.

## 10. Testing and verification

- **Parser tests** (`tests/CodeKitchen.FE.Tests`): every form in section 2.2 —
  bare flag, `=section`, space section, environment enable/disable values,
  command-line precedence, `--gallery=off` overriding the environment,
  unknown section preserved without throwing, unrelated arguments ignored.
- **Sample-data tests**: the factories return every enum value they claim to
  cover, timestamps are the fixed constants, and paths contain the fake
  `gallery` marker. These guard the coverage matrix of section 5.
- **No-backend guarantee**: an architecture test or, at minimum, a code-review
  check that `Gallery/` references no `IKitchenRuntime`, `IKitchenSession`, or
  feature API type beyond DTOs. The composition constructor signature makes
  accidental wiring a compile-time problem.
- **Live verification** with the Uno app tooling: launch with
  `--gallery`, open every section, exercise primary actions by automation ID,
  confirm the event log records intent, open each dialog sample, switch
  themes, and resize to narrow widths. QuickMarkup changes require the app
  restart workflow; hot reload is not evidence.
- **Regression gates**: full test suite, desktop build, and the Native AOT
  publish command from `AGENTS.md`, watching for warnings from CodeKitchen
  assemblies. The Gallery adds no reflection, so AOT behavior should be
  unchanged.
- **Isolation check**: run the Gallery with a `CODEKITCHEN_HOME` pointing at a
  sentinel directory and confirm nothing is created there; then launch the
  normal app and confirm the picker still appears.

## 11. Implementation sequence

1. Add `GalleryLaunchOptions` with parser tests. No UI yet.
2. Extract the chat timeline components and shell feedback banners; rewire
   `ChatSessionPage` and `KitchenShell`; verify the product app unchanged.
3. Add `GalleryComposition`, `GalleryShell`, `GalleryEventLog`, and the App/
   Program wiring behind the launch switch. Overview section only.
4. Add `GallerySampleData` and the remaining sections in order: Foundations,
   Shared, Controls, Orders, Benches, Chat, Forms, Feedback. Each section is
   landed only when its samples are interactive and logged.
5. Live-verify every section (wide/narrow, light/dark, keyboard, dialogs),
   run the full gates, and record the section 9 maintenance rules in
   `agents-doc/ui-design-system.md` plus a pointer from the frontend
   implementation spec.

Each step keeps the app runnable and the normal launch unchanged. Do not
stage or commit unless requested.

## 12. Explicitly out of scope

- Mock feature APIs, a fake kitchen session, or any Hosting/Application/
  Storage/Git/Platform/Agents change.
- A Gallery navigation item or route in the normal app.
- Search/filter, per-sample property editors, screenshot automation, and
  visual-regression infrastructure.
- Persisting launch options, section choice, or the event log.
- Any change to product behavior, DTOs, or accessibility contracts.
