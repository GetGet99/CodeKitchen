# Frontend Architecture and Design System Plan

## Purpose

Redesign the CodeKitchen frontend as a coherent product UI rather than a set of individually
implemented pages. The redesign may change appearance and component structure, but preserves
product behavior, feature APIs, persistence, and backend ownership rules unless a separate decision
is made.

UnoVibe is a visual reference for the feel of a focused desktop tool: compact, clear, status-aware,
and comfortable for repeated use. It is not an architecture template. CodeKitchen keeps its own
composition root, feature state models, API boundaries, and product terminology.

## Goals

- Establish a small CodeKitchen design system on top of native Fluent controls and theme resources.
- Make common spacing, surfaces, typography roles, status presentation, and action affordances
  consistent.
- Create pure shared components for reusable presentation patterns.
- Break pages into understandable page, feature-component, and shared-component layers.
- Keep QuickMarkup, Native AOT compatibility, accessibility, and Windows portability as constraints.
- Make loading, empty, error, busy, and success states predictable and testable.
- Keep the frontend independent of adapters and business rules.

## Non-goals

- Rewriting the backend or changing feature API contracts as part of the UI redesign.
- Copying UnoVibe's provider structure, global service patterns, or application-specific controls.
- Building a general-purpose component framework or extracting every repeated markup fragment.
- Introducing a third-party design system, styling package, or runtime theme engine without a
  separate need.
- Implementing post-v0 product features such as chat, pause, descriptions, dependencies, or recall.

## Design direction

### Fluent foundation

- Prefer native Uno/WinUI controls and their platform-aware default behavior.
- Keep light, dark, and high-contrast modes working through theme resources.
- Use system semantic brushes for text, surfaces, dividers, success, caution, attention, and errors.
- Do not introduce literal color values or assume a fixed background.
- Keep focus, keyboard navigation, automation names, and automation IDs part of component design.
- Use built-in control states and motion. Any custom visual must have a product reason.

### CodeKitchen layer

Define a restrained visual language for layout choices that Fluent intentionally leaves to the app:

- A semantic spacing scale used by page insets, section gaps, card interiors, and compact actions.
- Consistent content widths and responsive behavior for pages and forms.
- A small set of typography roles for page titles, section titles, primary content, and metadata.
- A small set of surface roles for neutral grouping, emphasis, and status feedback.
- Consistent icon-action size, hit target, tooltip, and accessible-name conventions.
- Consistent status presentation for order state, bench health, capacity, and operation outcomes.

Choose concrete values during the visual-design phase. Store each choice once in app resources or
typed design tokens, whichever QuickMarkup and Uno support most cleanly. Markup should use semantic
tokens rather than inventing a new spacing or size value for each screen. A one-off value is fine
when it expresses a real layout constraint and is not a recurring design choice.

Do not turn every `Padding` or `Thickness` into a component. Extract a component when it owns a
recognizable visual role or behavior that should remain consistent, not just because two numbers
match.

### UnoVibe as reference

Review UnoVibe screenshots and representative controls during visual design. Use them to judge
information density, hierarchy, compact actions, restrained surfaces, and status visibility.
Translate those qualities into CodeKitchen's Fluent-based tokens and controls. Do not inherit its
provider architecture or chat-specific visuals.

## Frontend architecture

Keep the existing FE composition boundary and organize the UI into five responsibilities:

1. **Design tokens and theme resources** define visual values and semantic roles.
2. **Shared presentation components** provide reusable, domain-neutral UI patterns.
3. **Feature components** present CodeKitchen concepts such as an order card or bench row.
4. **Pages** compose feature components and coordinate the user flow for one screen.
5. **Composition and feature state** own page lifetimes, navigation, data loading, and API calls.

### Composition and navigation

- `KitchenUiComposition` remains the frontend composition root and owns per-kitchen state and
  page lifetimes.
- `KitchenShell` owns navigation, the shared operation feed, window-level dialogs, and toasts.
- Feature state models remain separate from controls and receive feature APIs, not infrastructure.
- Navigation is explicit. A route activation loads or refreshes its page state; a control's
  `Loaded` event is not the data lifecycle contract.
- Reopening an order with a different number must load that order. Returning to a page must not
  depend on a one-time loaded flag or stale page instance.
- State models expose explicit loading, empty, error, busy, and success state. Failures end the
  loading state and provide a retry path where retry is safe.
- Kitchen changes recreate per-kitchen state and page composition so no previous kitchen's data
  appears in the new one.
- Events trigger targeted feature refreshes. Do not add a blanket refresh-all mechanism.

### Pages

A page is a route-level composition and interaction boundary. It:

- Defines the screen layout and composes feature and shared components.
- Connects control events to its feature state model.
- Owns page-level dialogs and navigation requests.
- Presents all relevant load and operation states.
- Does not contain repository, git, filesystem, or process behavior.
- Does not pass feature APIs or state models down through presentation-only component trees.

Pages should remain readable compositions. Split a section when it has meaningful behavior,
layout complexity, reuse, or a distinct accessibility/test boundary. Avoid splitting markup into
many trivial one-use components.

### Feature components

Feature components represent CodeKitchen concepts and compose shared components. Examples include
order-card variants, order metadata, bench rows, capacity summaries, and typed dialog forms.

- They receive the data they render and callbacks for user intent.
- They do not call APIs, navigate directly, resolve services, or own kitchen-wide state.
- They do not mutate DTOs. State changes flow through callbacks to the owning page/state model.
- Keep distinct behaviors visible in the component API. Do not build one highly configurable
  component that hides unrelated order states behind many flags.
- Share a component when the presentation and interaction contract are genuinely the same.

### Shared presentation components

Shared components are pure UI assistance rather than mini-services. Candidate building blocks:

- Page heading and section heading.
- Loading, empty, inline-error, and operation-status presentations.
- Status indicator/badge with accessible status text.
- Icon action button with symbol, tooltip, automation ID, and accessible name.
- A non-interactive surface for grouped information.
- Shared form-section and confirmation-dialog content patterns.

This is a candidate set, not a requirement to create every component immediately. Add components
when a second use establishes the pattern or when a shared element is important enough to set the
design convention early. Avoid generic wrappers that only rename a native control.

### Surface and card rules

- Use native interactive controls for actions and selection.
- A shared surface may group non-interactive information using the approved surface tokens.
- Do not style an interactive control with card background or card stroke.
- For a clickable order entry, keep the navigation hit target and embedded actions unambiguous.
  Use a native button surface or a separate navigation action rather than nesting buttons.
- Planned and active orders may share a frame or metadata component while retaining distinct
  action layouts.
- A list row is preferable to a card grid when the content is primarily tabular or action-oriented.
  Choose layout by task and readability, not by a desire to use the card component everywhere.

### Dialogs and forms

- Use awaited native `ContentDialog` for modal workflows and confirmation.
- Keep dialog content in typed QuickMarkup components with explicit data and callbacks.
- Keep dialog construction and window binding in the page or a narrow dialog helper.
- Close a dialog before starting a long operation; show progress in the operation feed.
- Destructive confirmation uses a cancel-safe default button and states the consequence clearly.
- Reuse form layout and validation presentation, but keep business validation authoritative in the
  application layer.

## QuickMarkup and implementation constraints

- Product UI stays in C# QuickMarkup; do not add XAML product pages.
- Read the QuickMarkup skill before markup changes.
- Use `[QuickMarkupConstructor]` parameters for stable dependencies.
- Use reactive refs or required refs for changing component data; constructor arguments are not
  reactive.
- Feature components pass typed values and callbacks explicitly. No service locator or provider
  object is introduced.
- Use typed QuickMarkup item templates for object-backed controls.
- Keep component construction explicit and compatible with Native AOT. Do not add reflection-based
  discovery, runtime code generation, or dynamic binding paths.
- Keep window-bound dialogs and pickers associated with their owning window.

## Proposed component ownership

| Responsibility | Owns |
| --- | --- |
| Design resources | Semantic color, spacing, typography, and surface tokens |
| Shared components | Reusable visual roles with no feature API dependencies |
| Feature components | Reusable CodeKitchen concepts with props and callbacks |
| Page | Screen composition, page actions, dialogs, and navigation requests |
| Feature state model | DTOs, loading/error state, and API-backed commands |
| `KitchenUiComposition` | Per-kitchen state, page construction, and disposal |
| `KitchenShell` | Navigation chrome and window/session-level presentation |

## Migration plan

### Phase 1: agree on visual and lifecycle contracts

- Review representative UnoVibe screens and select the qualities to carry over.
- Sketch the kitchen shell, order board, order details, benches, logbook, and settings.
- Choose a semantic spacing scale, content-width rules, typography roles, status palette, and
  surface roles.
- Decide the shell navigation control and compact-window behavior using a real desktop window.
- Define explicit page activation and retry behavior, including changing the selected order.
- Keep product behavior and feature API contracts unchanged.

**Exit:** a small set of screen sketches and token/component decisions that can guide implementation.

### Phase 2: implement design tokens and shared primitives

- Add semantic visual tokens using theme-aware resources for color and typed values for dimensions
  where appropriate.
- Add only the shared components needed by the first redesigned screens.
- Build a temporary component gallery or verification page to inspect light, dark, and high-contrast
  appearances and accessibility names.
- Verify that design tokens behave correctly across Uno desktop and Windows targets.

**Exit:** common visual choices are represented once and can be reviewed independently of feature
pages.

### Phase 3: redesign the shell and page-state lifecycle

- Redesign the picker, kitchen navigation, page frame, and shared operation/error presentation.
- Make route activation explicit and pass selected entity keys reactively or through page activation.
- Ensure load errors stop progress indicators and provide a useful retry path.
- Preserve targeted event refreshes and kitchen-scoped state ownership.

**Exit:** navigation, activation, loading, and error behavior work across repeated visits.

### Phase 4: redesign feature pages in vertical slices

1. Order board, create/start dialogs, and order-card variants.
2. Order details and bench commands.
3. Benches and capacity/health presentation.
4. Logbook and settings/setup forms.

For each slice, build the page from shared and feature components, review the actual app visually,
and add automation coverage for the main actions and states before moving on.

**Exit:** all v0 pages follow the same design system without changing backend behavior.

### Phase 5: document and enforce the design system

- Add concise, mandatory UI rules to `AGENTS.md`.
- Add `agents-doc/ui-design-system.md` for token usage, component boundaries, and visual review
  guidance that is too detailed for `AGENTS.md`.
- Update the frontend section of `high level design.md` to match the implemented architecture.
- Remove stale UI structure guidance when it conflicts with the implemented design.
- Run markdown line validation and the existing test/build/AOT checks.

**Exit:** the code, design-system guidance, and architecture documentation describe the same system.

## Acceptance criteria

- Repeated layout and visual choices use named tokens or shared components rather than arbitrary
  values spread across page markup.
- Shared presentation components have no feature API, navigation, or service-locator dependencies.
- Feature components render typed data and report user intent through callbacks.
- Pages cover loading, empty, error, retry, and busy states without stale content or stuck progress.
- Opening different orders repeatedly always displays the selected order.
- Main flows work with keyboard and expose stable automation IDs and accessible names.
- Light, dark, and high-contrast modes remain legible; colors come from theme-aware resources.
- No interactive control is given a custom card background/stroke contrary to Fluent guidance.
- Existing feature APIs, safety rules, and persistence remain unchanged through the visual migration.
- The desktop build, test suite, Windows-compatible build path, and Native AOT publish remain valid.
