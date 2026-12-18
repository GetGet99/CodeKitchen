# CodeKitchen Gallery — Product Direction

Status: draft. Developer-facing surface, not a user feature.

This document defines what the Gallery is for, who opens it, and what it must
never do. `Gallery High Level Design.md` defines how it is built. The main
`CodeKitchen Product Direction.md` remains authoritative for product behavior;
the Gallery changes no product behavior and adds no user-facing feature.

## 1. Problem

Testing a visual state today usually means constructing the real state behind
it: open a kitchen in a temporary repository, create benches, wait for setup
scripts, start orders, and — for chat — install and configure an agent. Some
states are expensive, slow, or destructive to reach on demand:

- Every `OrderStatus`, `BenchState`, and `BenchHealth` combination.
- A dirty, missing, or broken bench that must never be selected for new work.
- Chat tool activity in each kind and status, pending permission and question
  requests, and capability-gated configuration pickers.
- Loading, empty, error, busy, and disabled presentations.
- Light, dark, and high-contrast rendering of the same component.

As the application grows, nobody will set up a real kitchen for each case.
A component change is then reviewed blind, or verified only by the one state
the developer happened to reach. The Gallery removes the setup cost: one
window that shows every shipped component in every meaningful state, fed by
deterministic sample data, with no kitchen, git repository, or agent running.

It plays the role the WinUI Gallery plays for WinUI controls: a browsable
catalogue of what exists, grouped by area, that can be inspected directly.

## 2. Goals

- Show every design-system component, feature component, and approved native
  control the app uses, in its meaningful states, without opening a kitchen.
- Make the design system reviewable: tokens, spacing, typography roles,
  surfaces, status tones, and icons visible in one place.
- Support visual bug reports and fixes: a state can be reproduced, inspected,
  and screenshotted by opening the Gallery at that section.
- Support component work in isolation: change a component, restart, and see
  all of its states side by side instead of hunting through product flows.
- Verify keyboard access, accessible names, automation IDs, focus visibility,
  and narrow-window layout for components on demand.
- Keep sample data visibly fake so a screenshot can never be mistaken for a
  real kitchen.

## 3. Non-goals

- Not a user feature. No end user is expected to open it, and no product flow
  links to it.
- Not a mock backend. Sample data is plain display data; the Gallery never
  simulates kitchens, orders, benches, git, or agents behind the feature APIs.
- Not a test replacement. State-model, application, storage, and git tests
  stay authoritative. The Gallery proves a component renders; it does not
  prove behavior.
- Not a demo kitchen. There are no fake orders that act real. Nothing in the
  Gallery can persist, mutate a repository, or start a process.
- Not a full WinUI control catalogue. Only controls CodeKitchen actually uses
  or has approved appear. Uno-only or unused controls are out of scope.
- Not a component playground in v1. No per-sample property editors ("knobs")
  that reconfigure a component live; samples are fixed states. Knobs can be
  revisited once the catalogue exists.
- Not shipped documentation or marketing. The window exists for development
  and support reproduction.

## 4. Who opens it

- The developer working on frontend components and pages.
- A reviewer checking a visual change without setting up a kitchen.
- An agent verifying a UI change, using the same launch switch a developer
  would use, instead of fabricating kitchen state.
- Support reproduction: "open the Gallery, Orders section" replaces a long
  setup recipe for a visual defect.

## 5. Activation

The Gallery opens instead of the normal kitchen picker when either switch is
present at launch. There is no navigation item, button, or route for it in
the normal app.

| Switch | Effect |
| --- | --- |
| `--gallery` | Gallery, at the Overview section |
| `--gallery=<section>` | Gallery, at that section |
| `--gallery <section>` | Gallery, at that section |
| `CODEKITCHEN_GALLERY=1` | Gallery, at the Overview section |
| `CODEKITCHEN_GALLERY=<section>` | Gallery, at that section |
| `CODEKITCHEN_GALLERY=0`, `false`, `off`, or empty | Normal launch |

Rules:

- A command-line switch decides the section when it names one; otherwise an
  environment section is used; otherwise Overview opens.
- `--gallery=off` disables the Gallery even when the environment enables it.
  This lets a wrapper script force a normal launch.
- An unknown section name still opens the Gallery, at Overview, with a
  visible warning naming the unknown value. It never crashes the launch.
- When the Gallery is open, no kitchen is opened — even if a folder argument
  or recent kitchen would normally be restored. Closing the window exits.
- Section identifiers are: `overview`, `foundations`, `shared`, `controls`,
  `orders`, `benches`, `chat`, `forms`, `feedback`.

Examples:

```bash
dotnet run --project CodeKitchen.FE/CodeKitchen.FE.csproj -f net11.0-desktop -- --gallery=chat
CODEKITCHEN_GALLERY=benches dotnet run --project CodeKitchen.FE/CodeKitchen.FE.csproj -f net11.0-desktop
```

## 6. Experience

The Gallery follows the WinUI Gallery shape, adapted to CodeKitchen terms:

- A left navigation pane lists the sections. The right pane shows the
  selected section in a scrollable content region using the normal page
  inset, so components render at real sizes against the real theme.
- A persistent header states that this is the Gallery, that sample data is
  fake, and that no kitchen is open. A screenshot must be self-explaining.
- Each section groups related samples under headings. Every sample is
  labelled with the component or state it demonstrates.
- Samples are interactive. Clicking a button, menu item, or picker performs
  local gallery feedback (see below) rather than being a dead control.
  Controls shown disabled are disabled because the state being demonstrated
  is the disabled state.
- A theme choice (system, light, dark) lets the reviewer check rendering
  without changing the operating system. High contrast follows the operating
  system setting; verifying it still requires the OS theme.
- An event log records user intent raised by samples — for example
  "ServeRequested #012" — so component wiring can be checked without a
  backend. The log is local to the window; entries are capped and never
  persisted.

The window is a normal resizable desktop window. Narrow widths must keep
samples usable; wrapping and truncation are part of what is being verified.

## 7. Catalogue scope

Coverage rule: every enum value, every component branch, and every
disabled/busy/empty/error presentation the app ships has a sample. A
component without a sample is unfinished work, tracked the same way a missing
automation ID is.

- **Overview** — what the Gallery is, how to open a section by switch, and
  the fake-data rules.
- **Foundations** — `KitchenTheme` semantic brushes; every `KitchenMetrics`
  token and its value.
- **Shared** — `PageHeading`, `SectionHeading`, `EmptyState`, `LoadingState`,
  `InlineError`, `IconActionButton`, `SymbolGlyph`, and `StatusLabel` in
  every tone.
- **Controls** — native controls the app uses: buttons, split button,
  flyouts/menus, text and number input, check box, combo box, progress
  ring/bar, expander, and the navigation surface.
- **Orders** — `OrderStatusLabel` (all statuses), `OrderChatStatusLabel`
  (all activities, with and without an unavailable session),
  `OrderCardHeader`, `PlannedOrderCard` (startable and blocked),
  `ActiveOrderCard` (healthy, dirty, diagnostic), and command menus.
- **Benches** — `BenchHealthLabel` (all health values), `CapacitySummary`
  (below warning, at warning, at maximum), `BenchRow` across states and
  health, the order link, and bench actions.
- **Chat** — tool activity cards and headers for every kind and status,
  collapsed and expanded; configuration picker (idle, busy, changed);
  message and turn presentation; permission and question requests; and
  markdown rendering.
- **Forms** — `CreateOrderForm` (with and without validation message),
  `StartOrderForm`, `BenchRemovalForm`, and the dialogs that host them.
- **Feedback** — operation running and error presentations with log detail,
  toasts, inline errors, and loading states.

Dialogs are demonstrated by buttons that open the real dialog type with fake
content; confirming logs the intent and closes. The Gallery never shows a
dialog screenshot substitute because platform dismissal and focus behavior
are part of what is being verified.

## 8. Sample data rules

- Sample data is deterministic: fixed titles, fixed timestamps, fixed paths.
  Restarting the Gallery shows identical samples.
- Titles and text are labelled as samples where ambiguity is possible
  ("Gallery order — active, healthy bench"), and paths are obviously fake
  (for example under a `gallery` folder that the app never creates).
- Sample data never contains real repository names, real paths from the
  developer's machine, credentials, or real transcripts.
- Samples are display data only. A sample path or identifier is never passed
  to a workspace launcher, git, a process, or the file system.
- Timestamps render as fixed sample times; nothing in the Gallery reads the
  clock to fabricate plausible live data.

## 9. Interaction rules

- No sample calls a feature API, opens a kitchen, or navigates to a product
  page. Component events terminate in the Gallery's event log or in local
  gallery-only state (an expander expanding, a picker selecting locally).
- A mutation-looking control (Serve, Abandon, Delete, Start) logs its intent
  and changes nothing. It must never toast success as if a backend ran.
- The Gallery holds no durable state: no settings, recents, drafts, or logs
  survive the window. Closing the window discards everything.
- The Gallery is reachable only through the launch switches of section 5.
  Discovering it without knowing the switches is not a goal.

## 10. Acceptance criteria

- Launching with `--gallery` or `CODEKITCHEN_GALLERY` shows the Gallery and
  opens no kitchen, database, git repository, or agent.
- Every section in section 7 is reachable from the pane and by launch switch.
- Each shipped component appears with its meaningful states, including every
  `OrderStatus`, `BenchState`/`BenchHealth` pair the UI distinguishes, every
  chat tool kind and status, and every `StatusTone`.
- Tokens in Foundations match `KitchenTheme` and `KitchenMetrics` exactly;
  adding a token without a Foundations row is a review defect.
- Samples render in light, dark, and (via the OS) high-contrast themes with
  text alongside color for every status.
- Primary actions in samples are keyboard reachable, have accessible names,
  and expose stable automation IDs, so UI tooling can drive the Gallery.
- A full pass over every section at wide and narrow widths shows no clipped
  or overlapping sample.

## 11. Phasing

- v1: launch switches, shell, and the full section 7 catalogue with sample
  data and the event log.
- Later, only if the catalogue proves hard to use: section search/filter,
  deep links from documentation, per-sample property editors, and an
  automated screenshot pass. None of these change the rules above.

## 12. Out of scope

- Any backend, storage, git, platform, or agent work.
- Mock implementations of feature APIs used by product pages.
- Changes to product pages beyond extracting shared components so the
  Gallery and the product render the same presentation.
- Shipping, signing, or documenting the Gallery for end users.
- Visual-regression infrastructure; screenshots are a manual review aid.
