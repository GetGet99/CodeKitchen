# UI design system

Use this guide when changing product UI. The frontend stays in C# QuickMarkup and uses native
Uno/WinUI controls.

## Tokens

- Resolve semantic brushes through `KitchenTheme.Global`; do not read application resources or
  construct brushes in pages and components.
- Use `KitchenMetrics` for recurring spacing, typography, and layout dimensions. Keep one-off
  constraints local rather than adding tokens for every value.
- Keep Fluent control styles intact. Information surfaces are for non-interactive content only.

## Components

- `DesignSystem/Components` contains domain-neutral patterns such as headings, loading, empty,
  error, icon-action, and status presentation.
- `Features` contains typed CodeKitchen concepts. Components receive data and events; they do not
  call APIs, navigate, mutate DTOs, or resolve services.
- `Pages` compose those components, own dialogs, and translate user actions into state calls.
- Give each action a keyboard path, accessible name, visible focus, and stable automation ID.
  Icon-only actions also need a tooltip.

## State and navigation

- Each window's `KitchenUiComposition` creates state for its current kitchen and the shell.
  `KitchenShell` creates and disposes the current route view while retaining state across navigation.
- Route transitions are awaited and activate the selected page. Do not use `Loaded` or one-time load
  flags to fetch page data.
- State models own DTOs, loading/error state, and API-backed commands. They never create controls or
  navigate.
- Preserve the last successful DTO on a failed refresh. Clear it when the selected entity key changes.
- Expected API errors are shown inline with available detail and hint. Retry repeats the page load.
- Pages raise transient success toasts after successful actions. Long-running mutations use
  `OperationFeedState`, which remains active when the route changes.

## Gallery

- The Gallery (`CodeKitchen.FE/Gallery/`) is a launch-switch-only catalogue (`--gallery`,
  `--gallery=<section>`, `CODEKITCHEN_GALLERY`). It builds no hosting provider, opens no kitchen,
  and calls no feature API; samples are DTO records fed to the real shared and feature components,
  and events terminate in the gallery-local event log.
- Adding a shared or feature component, a `KitchenMetrics` token, a `KitchenTheme` role, or a new
  enum value that changes presentation requires a Gallery sample in the same change.
- A component branch that cannot be reached from the Gallery needs a stated reason in the pull
  request, not silent omission.
- Sample data stays deterministic and fake: fixed timestamps, titles labelled as samples, and
  paths under a `gallery` folder. Never reference a real path, `DateTimeOffset.Now`, or a
  developer-machine value.
- Gallery sections never depend on Contracts APIs beyond DTO types, on Hosting, or on any adapter.

## Dialogs and forms

- Use awaited, window-bound `ContentDialog`s for forms and confirmations. Keep form content in typed
  QuickMarkup components.
- Reset drafts when opening a form and keep the draft when validation fails.
- Destructive confirmations put Cancel in the left `SecondaryButtonText` slot and the action in the
  right `PrimaryButtonText` slot. Set `DefaultButton=Secondary` so Enter cancels.
