# Frontend Architecture Implementation Spec

## Status and scope

This specification turns `Frontend Architecture and Design System Plan.md` into an implementation
contract for the v0 frontend redesign.

The redesign may replace page layouts and presentation components. It must preserve product
behavior, feature API contracts, database contents, git safety rules, and the existing dependency
direction. Do not add post-v0 product features as part of this work.

The implementation remains in `CodeKitchen.FE`, uses Uno Platform and C# QuickMarkup, and supports
Native AOT. `KitchenUiComposition` remains the frontend composition root. No backend project or
feature API changes are in scope.

## Architectural decisions

1. The shell owns navigation and awaited route transitions. Pages own screen composition and
   translate user actions into feature-state calls.
2. Feature state models own API-backed screen data and command state. They do not navigate or
   construct controls.
3. Shared design-system components have no feature API, navigation, runtime, or state-model
   dependency.
4. Feature components receive typed display data and raise events for user intent. Pages or their
   state models perform the action.
5. Page activation is explicit. `Loaded` events and one-time `_hasLoaded` flags are not data-loading
   contracts.
6. Theme colors come from Uno/WinUI theme brushes. Repeated dimensions come from named CodeKitchen
   metrics. One-off layout constraints remain local and justified.
7. Native controls are the default for navigation, dialogs, menus, buttons, and form inputs. Custom
   visuals are limited to approved presentation roles.

## Target FE organization

Add focused folders inside `CodeKitchen.FE`; do not split the frontend into another project.

```text
CodeKitchen.FE/
  Composition/
    KitchenUiComposition.cs
  DesignSystem/
    KitchenMetrics.cs
    KitchenTheme.cs
    Components/
      PageHeading.cs
      SectionHeading.cs
      EmptyState.cs
      LoadingState.cs
      InlineError.cs
      IconActionButton.cs
      StatusLabel.cs
  Features/
    Orders/
      Components/
        OrderCardHeader.cs
        PlannedOrderCard.cs
        ActiveOrderCard.cs
        OrderStatusLabel.cs
      Forms/
        CreateOrderForm.cs
        StartOrderForm.cs
    Benches/
      Components/
        BenchRow.cs
        CapacitySummary.cs
      BenchHealthLabel.cs
  Pages/
    Picker/
    Setup/
    Shell/
    Board/
    Order/
    Benches/
    Logbook/
    Settings/
  State/
```

This is a target organization, not a requirement to create empty folders or components in advance.
Add a component when a migration slice uses it. Keep existing state files under `State/` unless
their feature ownership becomes unclear.

Move or replace the current `Pages/EmptyState.cs` as the shared empty-state component. Move the
order status presentation out of `Pages/Board/OrderStatusIcon.cs` into the Orders feature. Keep
page-specific form hosting and dialog creation with the page that launches the dialog.

## Design token specification

### Theme colors

Create `KitchenTheme` as a narrow semantic mapping to the existing Uno/WinUI theme-brush API:

| Semantic role | Source |
| --- | --- |
| Primary text | Fluent primary text theme brush |
| Secondary text | Fluent secondary text theme brush |
| Divider | Fluent divider stroke theme brush |
| Neutral information surface | Fluent card/background theme brush |
| Success | Fluent system success theme brush |
| Caution | Fluent system caution theme brush |
| Attention | Fluent system attention theme brush |
| Critical | Fluent system critical theme brush |

Use `ThemeBrushes` or `ThemeResources.Get<T>` from QuickMarkup.WinUI so values update with the
active theme. Resolve brushes through `KitchenTheme`; pages and components must not index
`Application.Current.Resources` directly.

The semantic mapping must not introduce literal colors or construct custom brushes. Do not make
status color the only way status is communicated; pair it with text and/or a glyph. Confirm
contrast in light, dark, and high-contrast modes.

### Layout metrics

Add `KitchenMetrics` as the single source for recurring dimensions. Values below are the initial
design scale in device-independent pixels and may be adjusted during visual review:

| Token | Initial value | Use |
| --- | ---: | --- |
| `InlineGap` | 4 | Icon-to-label or tightly grouped content |
| `IconTextGap` | 8 | Separation between an icon and its text label |
| `CompactGap` | 8 | Compact controls and metadata |
| `CompactIconSize` | 16 | Compact inline action and status icons |
| `ControlGap` | 12 | Related form controls and row content |
| `CardInset` | 16 | Information-group interior |
| `OrderCardGap` | 16 | Separation between order cards |
| `SectionGap` | 24 | Separation between major page sections |
| `PageInset` | 24 | Main page content inset |
| `LargeSectionGap` | 32 | Major content-group separation |
| `IconActionPadding` | 5 | Padding on each side of icon-only actions |
| `PageTitleSize` | 28 | Page title |
| `SectionTitleSize` | 18 | Section title |

Use four-argument `Thickness` values when constructing `Thickness`. Add a token only when it names
a recurring choice. Do not add a token for a single margin or control-specific measurement.

Do not establish a global corner-radius or stroke style for all controls. Keep native controls on
their default Fluent style. The information-surface treatment may use the Fluent card background,
divider stroke, and an 8-pixel corner radius only around non-interactive content.

### Resource implementation

Use the existing `XamlControlsResources` dictionary in `App.xaml`. Do not add a new XAML page or
hand-authored color palette. Start with the typed `KitchenTheme` and `KitchenMetrics` abstractions.
Add an application resource dictionary only if a semantic resource cannot be expressed cleanly
through the supported theme-brush API; verify that it remains theme-aware before adopting it.

## Component contracts

All component contracts are typed. Inputs that must be provided are required; nullable inputs mean
the value is genuinely absent. Avoid optional constructor parameters and boolean flags that combine
unrelated behaviors.

QuickMarkup data inputs are refs/required refs. Callback members are C# events, not reactive refs.
Components use `@Click+=` or equivalent event wiring and never capture feature APIs.

### Shared components

| Component | Contract and responsibility |
| --- | --- |
| `PageHeading` | Required title; nullable description. Applies the page-title role and standard spacing. |
| `SectionHeading` | Required title. Applies section hierarchy without adding a card or divider by default. |
| `EmptyState` | Required title and supporting message. Presentation only; no page-specific action. |
| `LoadingState` | Required accessible label and active state. Uses the native `ProgressRing`. |
| `InlineError` | Required user-facing message; optional detail is absent when null. Does not toast. |
| `IconActionButton` | Required symbol, size, tooltip, accessible name, and automation ID; raises an action event. |
| `StatusLabel` | Required label and semantic tone; includes visible text and an accessible name. |

`PageHeading`, `SectionHeading`, `EmptyState`, and `LoadingState` are created only where at least
one real screen uses the pattern. Do not add a general content-slot or templating framework.

`SymbolGlyph` renders a built-in symbol as a `FontIcon` at its requested font size.
`IconActionButton` uses it within the native `Button` control and applies
`KitchenMetrics.IconActionPadding`. Do not constrain the button's width or height. It must have a
keyboard path, tooltip, accessible name, and stable automation ID. It does not implement launch
behavior itself.

`StatusLabel` is a presentation primitive. Enum-to-label, icon, and tone mapping stays in a
feature-specific adapter such as `OrderStatusLabel` or `BenchHealthLabel`.

### Feature components

#### Orders

- `OrderStatusLabel` maps `OrderStatus` to localized-ready display text, a built-in symbol, and a
  semantic tone. It does not decide whether a transition is allowed.
- `OrderCardHeader` presents order number, status, and optional bench metadata.
- `PlannedOrderCard` presents title and planned-order actions through typed events.
- `ActiveOrderCard` presents title, branch/bench metadata, and active-order actions through typed
  events.
- The two card variants may share `OrderCardHeader` and common metrics. They do not become one
  component controlled by many `IsPlanned`, `CanServe`, or similar flags.
- Embedded actions must not be nested inside an interactive card button. The navigation hit target
  and action buttons remain separate, keyboard reachable, and visually clear.
- Each repeated card is keyed by order number when rendered from a reactive collection.

#### Benches

- `BenchHealthLabel` maps `BenchHealth` to visible text, symbol, and semantic tone.
- `BenchRow` presents bench number, state, health, assigned order, and diagnostics. It raises events
  for navigation, recheck, workspace launch, remove, and release ownership; it does not call the API.
- `CapacitySummary` presents owned, available, warning, and maximum counts without deciding whether
  an order can start.
- Destructive actions remain in native menus or awaited confirmation dialogs, not hidden in a
  generic row component.

#### Forms

- `CreateOrderForm` exposes title and create-with-bench draft values and validation presentation.
- `StartOrderForm` exposes the selected base ref and typed ref options.
- Forms raise change/submit events or expose typed reactive draft values. They do not create or show
  `ContentDialog`, call feature APIs, or decide application-level validity.
- Dialog owners reset drafts each time the dialog opens. Failed validation preserves the draft.

### Component extraction criteria

Extract a component when it does at least one of the following:

- Defines a shared design-system role used on multiple screens.
- Has meaningful interaction or accessibility behavior worth testing independently.
- Owns a substantial layout that can be named in product terms.
- Is a domain concept reused in more than one context with the same presentation contract.

Do not extract a fragment solely to shorten a page or to hide a few repeated `Padding` values.
Use `KitchenMetrics` for repeated measurements and keep simple one-use layout inline.

## Page specifications

### Picker

- Use a centered page heading, a primary repository-selection action, and a recent-repository list.
- Recent entries use the native button surface and show repository name and path with truncation.
- Show opening progress, load progress, and errors as separate states.
- Opening failures remain retryable without reconstructing the entire application.

### Kitchen shell

- Use a native Fluent navigation control for Order Board, Logbook, Benches, and Settings, plus the
  kitchen identity, New Window action, and Close Kitchen action.
- Keep page content in a scrollable content region with `KitchenMetrics.PageInset`.
- Keep the operation feed in a stable shell location so it remains visible during navigation.
- Keep toast presentation and window-bound dialog ownership at the shell/composition boundary.
- Verify the navigation pane and content layout at wide, compact, and narrow desktop window sizes.

### Setup and Settings

- Use a common form width, page heading, section grouping, and consistent label/help/error spacing.
- Group kitchen profile fields separately from app-level editor and terminal settings.
- Use native `NumberBox`, `TextBox`, and branch selection controls.
- Keep input drafts local to the form/page; state models validate limits and return API errors.
- Setup-required navigation remains a page/shell decision, not a state-model side effect.

### Order Board

- Show active orders first, planned orders second, then the New Order action aligned to the start
  edge, consistent with product direction.
- Use a responsive wrapping card layout. Card width follows available content width; do not set a
  fixed page-wide card count.
- Active and planned cards share status/header conventions but keep their actions distinct.
- Keep status, title, bench/branch metadata, and actions visually ordered and scannable.
- Start, serve, abandon, workspace launch, and open-details actions are distinct keyboard targets.
- The New Order action and split-button actions keep stable automation IDs.

### Order details

- Show order number/status/bench as a compact summary, followed by title, branch/base metadata, and
  available actions.
- Keep session management and the order's session list here; opening a session navigates to its own
  chat-session route.
- Load using the currently selected order number each time the route activates.
- If the selected order changes while the page is alive, cancel or supersede the previous query and
  display only the selected order's result.
- On a missing order, show an error/empty state and a route back to the board; never present old
  order data as current.

### Chat session

- Address the route by both order number and session id. Load the order and session on every route
  activation; show an inline unavailable state if either no longer exists.
- Keep the transcript on a full-width page with a persistent full-width composer. Align user
  messages right with accent treatment and agent messages left on the information surface.
- Present turn stages as compact dividers and tool activity as collapsible items, distinct from
  message bubbles. Keep the collapsed tool header compact: status icon and tone, kind icon, title
  with a kind-specific fallback, and time. Convey status text to assistive technology and in the
  expanded technical-details section, including activities without summary or output. Keep output
  selectable and horizontally scrollable without a separate copy action. Use neutral and caution
  progress rings for pending and running tool calls, and left-align expanded details across the
  available width.
- Render generic configuration selectors only when the active agent advertises the capability and
  supplies supported options. Apply a selection immediately; while applying, show progress at the
  active picker, disable the others, and explain the group lock. Keep failures inline with a retry
  action and leave the attempted value selected.

### Benches

- Use a compact, aligned list/table-like row layout rather than order-card treatment.
- Show number, state, health, assigned order, and actions with consistent columns or adaptive
  wrapping.
- Show capacity once in a page-level summary. Health and diagnostics remain visible on each row.
- Place Remove Unused Benches as a page-level action with progress and a per-bench result summary.

### Logbook

- Use a compact list of finished-order rows with order number, title, disposition, and finish time.
- Keep order navigation as a clear action. Do not add recall, delete, or branch-management controls
  in this redesign.
- Empty and load-error states use shared components.

## Navigation and page activation

### Route transition

Replace direct navigation from state models with a shell-owned awaited route transition:

1. A page action requests navigation through the shell callback.
2. The shell updates `KitchenShellState` and selects the route view.
3. The shell calls that page's `ActivateAsync(CancellationToken)` and awaits completion.
4. A new route activation cancels the previous query activation when cancellation is supported.
5. Errors from activation are represented in that page's state and are not lost in an unobserved task.

Pages may remain mounted to preserve scroll position, but must be explicitly activated every time
they become current. If implementation shows that mounted pages complicate lifecycle or memory
ownership, create the page view on route entry while retaining feature state models in the
composition root. Do not retain inactive pages by default without a demonstrated need.

`OrderPage.ActivateAsync` reads the current selected order number and loads that order. It does not
cache a one-time loaded flag. Feature state models report `SetupRequired` as a result; the active
page requests setup navigation through the shell.

### Loading and failure behavior

- Each load starts by clearing the previous error and setting `IsLoading`.
- Every exit path clears `IsLoading`, including API failure, cancellation, and exceptions.
- Cancellation from superseded navigation is not shown as a user-facing error.
- API result errors show the message and available hint/detail; retry calls the same page load.
- A failed load does not erase the last successful DTO unless the selected entity changed. On an
  entity-key change, clear the old DTO before loading the new key.
- Mutation busy state is separate from page load state. Long mutations use `OperationFeedState`.
- No page-level `_hasLoaded` is used to suppress future activations.

### State and navigation boundaries

- Remove `KitchenShellState` dependencies from feature state models that exist only to navigate.
- Feature state models do not call `Navigate`, `OpenOrder`, `BackToBoard`, or dialog APIs.
- Pages invoke feature state commands and decide navigation after observing their result.
- State models may continue to own feature DTOs, draft values that must survive navigation, and
  result/error state. They do not own visual component instances.
- `ToastsState` remains UI-only. Toasts are raised at the page/shell boundary after a successful
  user action, not as a replacement for inline failure state.

## Event and operation handling

- Keep long-running mutations in `OperationFeedState` so navigation does not abandon observation.
- Keep event subscriptions owned by `KitchenUiComposition` or a narrowly scoped feature
  coordinator, with explicit cancellation and awaiting on kitchen close.
- Event handlers refresh only affected state: order changes refresh board and relevant details;
  bench changes refresh benches and board capacity; finish changes refresh logbook.
- A page activation and an event refresh must not race to overwrite a newer entity selection.
  Use cancellation or a monotonically increasing request generation in the state model.
- Unexpected event-loop failures must be reported through the existing logging/error path. Do not
  silently catch and discard exceptions.

## Accessibility and automation

- Every action has a meaningful accessible name, keyboard access, visible focus, and a stable
  automation ID.
- Icon-only actions require both a tooltip and an accessible name; the tooltip alone is insufficient.
- Status is communicated with text and/or icon as well as color.
- Do not add automation IDs to decorative elements unless tests need to locate a stable screen
  anchor.
- Do not nest interactive controls.
- Dialogs use the owning window's dialog helper. Destructive confirmations put Cancel in the left
  secondary slot, the action in the right primary slot, and default to Cancel so Enter cancels.

## Testing and verification

### State tests

Extend `tests/CodeKitchen.FE.Tests` to cover:

- Every page state clears `IsLoading` on success, API failure, cancellation, and thrown exception.
- Retrying a failed load performs another API request and can render success.
- Loading a second order replaces the first order, including when the second load fails.
- Superseded order loads cannot overwrite the currently selected order.
- State models report setup-required outcomes without navigating.
- Long-operation state survives route changes and stops cleanly on kitchen close.

Test observable state outcomes, not QuickMarkup source strings.

### Live UI verification

Use the Uno app tooling with a temporary repository and `CODEKITCHEN_HOME`:

- Navigate between every v0 page repeatedly and verify page activation and scroll behavior.
- Open one order, return to the board, and open another; verify the selected order is shown.
- Exercise loading, empty, API-error, retry, busy, and success states.
- Exercise create/start/serve/abandon, bench actions, and settings without changing their product
  semantics.
- Locate controls by automation ID/name. Capture screenshots for visual review only after the
  screen is discovered through the UI tree.
- Check light, dark, and high-contrast modes, focus visibility, keyboard traversal, and narrow
  desktop widths.

QuickMarkup changes require the app restart workflow in `AGENTS.md`; do not rely on hot reload for
the final visual verification.

### Build and regression gates

- Run `dotnet test CodeKitchen.slnx -f net11.0`.
- Build `CodeKitchen.FE` for `net11.0-desktop`.
- Publish the supported Native AOT target and investigate warnings from CodeKitchen assemblies.
- Preserve architecture tests and add no FE project references to adapters or persistence.
- Do not stage or commit changes unless explicitly requested.

## Documentation updates

After the first vertical slice establishes the actual patterns:

- Add short mandatory design-system rules to `AGENTS.md`.
- Add `agents-doc/ui-design-system.md` for component usage and token details that agents need only
  when changing UI.
- Update `high level design.md` frontend sections to describe implemented boundaries and lifecycle.
- Keep `Frontend Architecture and Design System Plan.md` as the higher-level rationale and sequence.
- Remove conflicting implementation examples and stale UI-specific rules from the high-level design.
- Keep markdown lines below 150 characters and run `scripts/validate-markdown-lines.sh`.

## Gallery maintenance

The Gallery in `CodeKitchen.FE/Gallery/` is the browsable catalogue of these contracts: launch it
with `--gallery=<section>` to review every component state against deterministic fake DTOs, with
no kitchen open and no backend call. Adding a component, token, theme role, or presentation-changing
enum value requires a Gallery sample in the same change; see the Gallery section of
`agents-doc/ui-design-system.md` and `Gallery High Level Design.md`.

## Definition of done

- All v0 pages use the approved visual tokens and Fluent control behavior.
- Reusable shared and feature components have explicit typed inputs and action events.
- Repeated order, bench, and page states are implemented consistently.
- Navigation and data loading are explicit, awaited, retryable, and keyed to the current route/entity.
- FE state models do not perform navigation or create UI controls.
- Theme, keyboard, accessibility, and automation checks pass.
- Existing backend behavior, contracts, persistence, safety rules, tests, and Native AOT support
  remain intact.
