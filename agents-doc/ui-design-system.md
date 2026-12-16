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

- `KitchenUiComposition` creates per-kitchen state and the shell. `KitchenShell` creates and disposes
  the current route view while retaining the state models across navigation.
- Route transitions are awaited and activate the selected page. Do not use `Loaded` or one-time load
  flags to fetch page data.
- State models own DTOs, loading/error state, and API-backed commands. They never create controls or
  navigate.
- Preserve the last successful DTO on a failed refresh. Clear it when the selected entity key changes.
- Expected API errors are shown inline with available detail and hint. Retry repeats the page load.
- Pages raise transient success toasts after successful actions. Long-running mutations use
  `OperationFeedState`, which remains active when the route changes.

## Dialogs and forms

- Use awaited, window-bound `ContentDialog`s for forms and confirmations. Keep form content in typed
  QuickMarkup components.
- Reset drafts when opening a form and keep the draft when validation fails.
- Destructive confirmations put Cancel in the left `SecondaryButtonText` slot and the action in the
  right `PrimaryButtonText` slot. Set `DefaultButton=Secondary` so Enter cancels.
