# CodeKitchen Chat UI — High Level Design

Status: draft implementation contract for the chat UI pass described in
`Chat UI Product Direction.md`. That document is authoritative for what the
chat experience must feel like and which cases it must cover; this document
is authoritative for how it is built. `CodeKitchen Product Direction.md`
remains authoritative for product behavior, `v0.1 high level design.md` §8–9
for the chat workspace contract, and `Frontend Architecture Implementation
Spec.md` for shared component, token, and accessibility contracts. Where
this document and the direction document disagree about presentation, the
direction document wins.

## 1. Decisions

| Decision | Choice |
| --- | --- |
| Scope | `CodeKitchen.FE` only. No Contracts, Application, Hosting, Agents, or Storage change; no new `IChatApi` method |
| Transcript model | One chronological timeline collection in `ChatTranscript`, replacing the three separate message/permission/question collections |
| Long transcripts | Keep the non-virtualized stack and 256-item cap; the cap sets a visible truncation flag |
| Reading column | New `KitchenMetrics.ChatContentMaxWidth` (720), centered; transcript/composer/header align |
| Status presentation | One pure mapper per enum over `StatusLabel`; delete the duplicated status-text switches |
| Board aggregation | Extended `OrderChatActivity` with §5.9 precedence; `Creating`→`Starting` below `Working`; `Closed` ignored |
| Page chrome | Extracted header/composer/recovery components fed by DTOs, so the Gallery can sample them |
| Session switching/creation | Header switcher + existing prepare/confirm/create flow; one shared form, two page hosts |
| Markdown rendering | `ChatMarkdownText` becomes a block-element container, not one rebuilt `RichTextBlock` |
| Permission prominence | Option kind is lost in `ChatPermissionOption(Id, Label)`; reject/always is an FE heuristic (§11) |
| Drafts | Per-session draft map in `OrderChatState`; the single global `PromptDraft` becomes the selected session's draft |
| Errors | Scoped to the action site: composer, configuration row, the individual request card, or a page-level session error above the transcript |

## 2. Scope and non-goals

In scope is everything in `Chat UI Product Direction.md` §5–§7: live-turn
scrolling and focus, chronological permission/question cards with resolved
records, composer keyboard submission and disabled reasons, the nine-status
presentation system with board precedence, messages/streaming/timestamps,
markdown and tool-content fidelity, structured order-page session rows,
in-page session switching, and the §6 Gallery coverage.

Out of scope is that document's §3 and §11, unchanged: capabilities with no
`IChatApi` method (image/file prompt parts, session rename/fork/delete/close)
stay unshown, transcripts are not persisted, searched, or exported, there is
no prompt queueing or message editing, no external markdown or highlighting
package, and no order/bench lifecycle or shell-navigation redesign beyond
chat status consistency.

## 3. Baseline

The chat surface exists (`Pages/Order/ChatSessionPage.cs`,
`State/OrderChatState.cs` including `ChatTranscript`, `Features/Chat/
Components/*`) and already has several properties this design keeps: failed
sends preserve the draft and remove the optimistic message, selecting a
session binds its cached transcript before opening completes, configuration
options load only when advertised, and tool headers already distinguish
Pending from In progress by text.

The gaps, verified against the direction document:

- **Transcript**: messages, permissions, and questions are separate
  collections, so cards render after all messages instead of chronologically;
  answering deletes the card; timestamps from `ChatEvent.At` are discarded;
  the 256-message cap evicts silently; there is no empty-transcript state.
- **Scrolling**: a plain `ScrollViewer` with no stick-to-bottom, no
  jump-to-latest, no land-at-latest on open, and no scroll-into-view for
  arriving requests. Opening a session lands at the top.
- **Header/composer**: status is plain text from a status switch duplicated
  in `ChatSessionPage` and `OrderPage`; the progress ring reflects session
  opening only, not `Working`; Stop is in the header and excludes
  `NeedsQuestion`; the composer has no Enter-to-send, no disabled reason,
  and one draft shared across sessions; a finished order collapses the
  composer and puts its notice at the bottom of the scroll area.
- **Cards**: bare stacks of equally prominent buttons; question options are
  buttons with a `✓` prefix; submit is always enabled with no validation
  (an empty answer dictionary can be sent); no pending state while answering.
- **Content**: markdown rebuilds the whole `RichTextBlock` per chunk, wraps
  code lines, never shows the code language, renders dividers as characters,
  and the parser has no tables, task lists, strikethrough, or nested inline
  styles. Failed tools stay collapsed; tool content wraps as prose; turn
  dividers do not differ by outcome.
- **Aggregation**: `OrderChatStatus.FromSessions` jumps from `Working` to
  `Completed`/`SessionsIdle`, so `Creating`, `Failed`, `Interrupted`, and
  `Unavailable` sessions read as idle or completed on the board.
- **Gallery**: tool samples pair each kind with one cycling status, session
  samples are always `Idle`, questions are never shown selected or resolved,
  and no sample renders header, composer, or any recovery panel.

## 4. Architecture and ownership

Dependency direction and composition ownership are unchanged:
`KitchenUiComposition` creates the one `OrderChatState` per kitchen and the
shell; `KitchenShell` owns route activation; components receive typed data
and raise events; state models own commands and error state. Two wiring
changes are required:

1. `KitchenShell` constructs `ChatSessionPage` without a
   `WindowDialogService`. The chat page gains that constructor parameter
   (the same instance passed to `OrderPage`) so it can host the awaited
   new-session dialog, and it raises success toasts through `ToastsState`
   at the page boundary, mirroring `OrderPage`.
2. The shell's dedicated non-scrolling chat host is kept: the page's own
   `ScrollViewer` remains the only transcript scroller.

File layout (new files marked `+`):

```text
CodeKitchen.FE/
  DesignSystem/KitchenMetrics.cs                  + ChatContentMaxWidth
  Features/Chat/
    ChatStatusPresentation.cs              + pure status/composer-reason mappers
    Components/
      ChatSessionStatusLabel.cs            + wrapper over StatusLabel
      ChatSessionHeader.cs                 + header, switcher, restore caution
      ChatComposer.cs                      + composer incl. Stop and error site
      ChatRecoveryPanel.cs                 + Interrupted/Unavailable panel
      ChatSessionRow.cs                    + structured order-page row
      NewChatSessionForm.cs                + shared creation form content
      ChatMessageBubble.cs                      timestamps, pending/streaming
      ChatMarkdownText.cs                       block-container rendering
      ChatMarkdownParser.cs                     tables, tasks, nesting, strike
      ChatToolActivityCard.cs                   failed-expanded, technical details
      ChatToolActivityHeader.cs                 compact status and kind presentation
      ChatTurnDivider.cs                        tone/icon/time per outcome
      ChatPermissionCard.cs                     card surface, resolved state
      ChatQuestionCard.cs                       radio/checkbox, submit gating
      ChatConfigurationPicker.cs                auto-apply, inline busy/error
  Features/Orders/Components/OrderChatStatusLabel.cs  aggregate mapper update
  Pages/Order/ChatSessionPage.cs                  chrome layout, scroll controller
  Pages/Order/OrderPage.cs                        structured rows, form reuse
  State/OrderChatState.cs                         timeline, drafts, scoped errors
  State/OrderChatStatus.cs                        extended aggregate + precedence
  Gallery/GallerySampleData.cs, Sections/ChatSection.cs, Sections/OrdersSection.cs,
    Sections/FoundationsSection.cs                §13 coverage
```

Components never call APIs, navigate, or resolve services. The page owns
activation, dialogs, focus, and scrolling; the state model owns
session/transcript/draft/error state and commands.

## 5. Transcript model

### 5.1 One chronological timeline

`ChatTranscript` replaces `Messages`/`Permissions`/`Questions` with a single
ordered `Items` collection of typed timeline items, all carrying the event's
`At` timestamp. Updates replace the item at its existing index (stable `Id`
key), so message chunks, tool updates, and request resolutions never reorder
the timeline:

```csharp
public abstract record ChatTimelineItem(string Id, DateTimeOffset At);

public sealed record ChatTextItem(string Id, DateTimeOffset At, ChatMessageRole Role,
    string SpeakerName, string Text, bool IsPending, bool IsComplete) : ChatTimelineItem(Id, At);

public sealed record ChatToolItem(string Id, DateTimeOffset At, ChatToolActivity Activity)
    : ChatTimelineItem(Id, At);

public sealed record ChatTurnItem(string Id, DateTimeOffset At, ChatTurnStatus Status,
    string? Message) : ChatTimelineItem(Id, At);

public sealed record ChatPermissionItem(string Id, DateTimeOffset At, string Title,
    string? Description, IReadOnlyList<ChatPermissionOption> Options,
    ChatRequestState State, string? ResolvedOptionLabel, string? ErrorText)
    : ChatTimelineItem(Id, At);

public sealed record ChatQuestionItem(string Id, DateTimeOffset At, string Title,
    IReadOnlyList<ChatQuestionField> Fields,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Selections,
    ChatRequestState State,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? ResolvedAnswers, string? ErrorText)
    : ChatTimelineItem(Id, At);
```

with `ChatRequestState { Pending, Submitting, Resolved, CapabilityOff }`.
The page renders each item by type; this removes today's
`Speaker == "Status"` sentinel and the separate card loops.

Behavior carried over from the current pump, unchanged: chunk concatenation
by message id, optimistic-user reconciliation by prefix match, tool
upsert-merge preferring newer non-empty fields, and question
toggle/replace selection logic (now feeding real radio/checkbox controls in
§11). Speaker names come from state, not literals: user items are `"You"`,
agent items use the selected summary's `AgentProfileName` (set on the
transcript when a session is bound, so streamed items need no lookup).

### 5.2 Resolved requests are records

Answering never removes an item. `RespondToPermissionAsync` /
`RespondToQuestionAsync` set `State = Submitting` on the item while the call
is in flight (controls disabled), then `Resolved` with the chosen option
label or answers snapshot on success, or back to `Pending` with `ErrorText`
on failure. Items live as long as the in-memory transcript; leaving the
kitchen discards them, as the direction document specifies.

### 5.3 Caps and truncation

The 256-item cap and 32 KiB per-message cap stay. Eviction now sets
`ChatTranscript.IsTruncated = true`; the page renders a notice as the first
element above the timeline ("Earlier messages are no longer shown") whenever
the flag is set. Clearing happens only on order change, with all other
per-order state.

### 5.4 Drafts per session

`OrderChatState` keeps `Dictionary<string, string> _draftsBySession` keyed by
session id. `PromptDraft` remains the bound property: `SelectSessionAsync`
stores the outgoing draft under the previous session id and loads the
incoming session's draft (empty when absent) before binding the transcript.
Order change clears the map. A failed send still keeps the draft and removes
the optimistic item, so no phantom message survives.

### 5.5 Scoped errors

The single `ActionError` rendered at the top of the scroll area is retired:

| Error | Home after this change |
| --- | --- |
| Load/open session, event-pump failure | `ErrorMessage`, page-level above the transcript, with Retry re-running selection/open |
| Send, cancel turn | `ComposerError`, adjacent under the composer |
| Configuration apply | `ConfigurationError`, under the configuration row |
| Permission/question answer | `ErrorText` on that timeline item, inside its card |

`LoadOrderAsync` failure handling, last-good-DTO retention, and the rule
that switching sessions clears stale content immediately are unchanged.

## 6. Shared status presentation

### 6.1 Session status (nine values)

`ChatStatusPresentation` is a pure static mapper from `ChatSessionStatus` to
`(Label, Symbol, StatusTone, ShowProgress)`, in the pattern the frontend
spec prescribes for feature adapters over `StatusLabel`. `ChatSessionStatusLabel`
renders it: a `ProgressRing` plus text when `ShowProgress`, otherwise the
design-system `StatusLabel`.

| Status | Label | Glyph | Tone | Progress |
| --- | --- | --- | --- | --- |
| Creating | Starting | — | Attention | yes |
| Idle | Idle | Message | Neutral | no |
| Working | Working | — | Attention | yes |
| NeedsPermission | Waiting for permission | Permissions | Attention | no |
| NeedsQuestion | Waiting for your answer | Help | Attention | no |
| Failed | Failed | Cancel | Critical | no |
| Interrupted | Interrupted | Sync | Caution | no |
| Unavailable | Unavailable | Important | Caution | no |
| Closed | Closed | Lock* | Neutral | no |

\* Every glyph must exist in Uno's built-in `Symbol` enum; the desktop build
is the check, with `Message` as the fallback for `Closed`.

Board, order page, and chat page all consume this mapper. The
`SessionStatusText` switches in `ChatSessionPage` and `OrderPage` are
deleted in the same change that introduces it.

### 6.2 Aggregate status and precedence

`OrderChatActivity` gains `Starting`, `Failed`, `Interrupted`, and
`Unavailable`. `OrderChatStatus.FromSessions` applies the direction
document's precedence, highest first:

1. `NeedsQuestion` → 2. `NeedsPermission` → 3. `Working` → 4. `Starting`
   (any `Creating`) → 5. `Failed` → 6. `Interrupted` → 7. `Unavailable` →
   8. `Completed` (any session with `LastTurnCompleted`) → 9. `SessionsIdle`.

Empty session list stays `NoSessions`; load failure stays `Unknown` with its
explanation. `Closed` sessions contribute to no activity: an order whose
sessions are all closed reads by the same rules as idle/completed, which is
deliberate — closed is terminal, not an attention state. Creating ranks
below Working so a live turn outranks a transient startup.

The secondary unrestorable indicator is preserved: a session that is
`Unavailable`, or has neither history replay nor resume, sets
`HasUnavailableSession` with the existing singular/plural explanation, and
`OrderChatStatusLabel` renders it alongside any primary activity except
`Unavailable`, where the primary label already states it. `OrderChatStatusLabel`
maps each activity to text/tone/icon through the same presentation pattern,
with `ProgressRing` for `Working` and `Starting`.

## 7. Page chrome: header, composer, recovery

`ChatSessionPage` becomes a thin composition of extracted chrome over a
fixed error/panel area above the scroll region. Nothing user-facing remains
inside the scroll content except the timeline, its truncation notice, and
the empty state.

### 7.1 Header

`ChatSessionHeader` receives order number/title, session title, agent
profile name, the `ChatSessionStatusLabel` inputs, the session switcher
items (id + title per session of this order) with the selected id, and
raises `BackRequested`, `SessionSwitchRequested`, and `NewSessionRequested`.
The switcher is a typed-item `ComboBox`; switching calls the existing
`SelectSessionAsync` through the page. New-session creation reuses the
order page's prepare → restore-warning confirmation → create flow: the
confirmation form content moves to `NewChatSessionForm` (profile selection
plus capability-derived restore copy), hosted by an awaited dialog in
whichever page opened it; profile/state commands stay in `OrderChatState`.

The restore limitation renders inside the header as a compact caution row
(`StatusLabel`, Caution, `Important`): with resume, "Agent can resume its
context; earlier messages cannot be replayed"; without, "This session cannot
be restored after its connection closes". It renders nothing when history
replay is available, and never as a paragraph in the scroll stack.

Configuration pickers keep their row under the header, rendered only when
the capability is advertised and options exist. Selecting a value applies it
immediately. State exposes the active option id and failed option id; the
active picker shows progress, all pickers are disabled during the single
in-flight update, and a short notice explains the group lock. A failure stays
at the affected picker with an inline error and Retry; the attempted value
remains selected. The closed combo shows the current applied value when idle.

### 7.2 Composer

`ChatComposer` is persistent at the bottom, aligned to the chat column,
with inputs: two-way draft ref, placeholder, disabled-reason text (null
means enabled), `IsSending`, send availability, Stop availability and its
unavailable reason, and the composer error text. It raises `SendRequested`
and `StopRequested`, handles Enter submits internally (Shift+Enter keeps
the default newline; the key handler marks Enter handled only without
Shift), and exposes `FocusInput()` for the page's focus return. Placeholder
names the agent and the order's work, e.g. "Ask {profile} about this order…",
with the shortcut stated in a caption under the box ("Enter sends,
Shift+Enter for a new line", shown while enabled).

Disabled reasons are derived in state as a `ChatComposerDisabledReason`
enum so they are unit-testable without UI types; the page maps enum to copy:

| State | Composer | Reason shown |
| --- | --- | --- |
| `Creating` | disabled | "Starting session…" |
| `Idle` | enabled | — |
| `Working` | disabled, Stop available | "Agent is working" |
| `NeedsPermission` | disabled | "Waiting for your permission answer" |
| `NeedsQuestion` | disabled | "Waiting for your answer" |
| `Failed` | enabled | caption: "Last turn failed — sending retries the turn" |
| `Interrupted` | disabled | "Connection lost. Reconnect to continue." |
| `Unavailable` | disabled | "Session unavailable." |
| `Closed` | disabled | "This session is closed." |
| Order finished (read-only) | disabled | "This order is finished and read-only." |
| Send in flight | disabled | "Sending…" |

For a finished order the composer is shown disabled rather than collapsed,
and the read-only notice lives here and in the header area, not at the
bottom of the scroll content. With no session selected the composer is
absent and the transcript area shows the empty state instead.

Stop turn moves beside the composer, labelled in words. It is available
when the turn-cancellation capability is advertised and the session is
`Working` or `NeedsPermission` (today's `CanCancelTurn`). While a question
is pending it renders disabled with its reason ("Answer the question to
stop the turn"), which corrects today's silent disappearance; whether the
backend admits cancellation in that state is a §16 check, but the
presentation rule does not depend on it. Without the capability, no Stop
control is shown at all, per the v0.1 capability rule.

### 7.3 Recovery and failure panels

`ChatRecoveryPanel` renders between header and transcript for `Interrupted`
(copy: connection lost, the turn did not complete) and `Unavailable`
(preserved metadata plus the exact limitation), each with Retry (re-runs
open/selection for the same session) and New chat (the §7.1 dialog) actions.
`Creating` shows `LoadingState` in the transcript area. `Failed` keeps the
composer enabled as the retry path; the failure itself stays visible as the
failed turn divider in the timeline (§10) plus an `InlineError` directly
above the composer — not scrolled away and not a toast.

## 8. Scrolling and focus

The page owns a named transcript `ScrollViewer` (`ChatTranscriptScroll`) and
a stick-to-bottom flag, kept in page-local reactive state (never in the
state model). The rules implement direction §5.1 exactly:

| Event | Behavior |
| --- | --- |
| Session activation completes | Land at latest content (stick on) |
| User sends a message; permission/question arrives | Stick on and scroll to bottom; never move keyboard focus |
| Content grows while stuck | Follow the bottom after layout |
| User scrolls away from the bottom (>48px) | Unstick; arriving content does not move the view |
| Content arrives while unstuck | Show "Jump to latest" (`ChatJumpToLatest` button above the composer) |
| Jump to latest clicked | Stick on, scroll to bottom, button hides |
| Permission/question answered | Return focus to the composer when it is or becomes usable |

Near-bottom is measured from `VerticalOffset`/`ExtentHeight`/`ViewportHeight`;
programmatic `ChangeView` calls are flagged so they do not unstick. Because
the timeline is a `StackPanel`, following the bottom is done after render
via the dispatcher when the transcript version changes while stuck — the
acceptance test is behavioral (no scrollbar interaction needed to follow a
live turn; scrolling up is never overridden), not structural.

Focus invariants: arriving requests scroll into view but never take focus;
answering returns focus through `ChatComposer.FocusInput()`; activation
does not steal focus from the switcher/back actions the user invoked.

## 9. Messages, streaming, and markdown

### 9.1 Bubbles

`ChatMessageBubble` gains required `TimeText`, `IsPending`, and
`IsStreaming` inputs. User messages keep accent treatment, right-aligned;
agent messages sit on the information surface, left-aligned — both inside
the centered chat column, so wide windows have no dead zone. Speaker shows
the name from §5.1 (profile name for agent). A pending optimistic user
message carries a "Sending" caption and subdued emphasis until the agent
echo reconciles it; a streaming agent message is the incomplete item itself.
When a turn is `Working` and no chunk has arrived since `Started`, the page
renders a subdued in-progress row under the last divider instead of blank
space ("Agent is working…"). Times are formatted in the page from the
item's `At` in the same short local format the order page already uses.

### 9.2 Markdown renderer re-architecture

`ChatMarkdownText` changes from one `RichTextBlock` rebuilt per chunk to a
container of block elements, because tables and horizontally scrolling code
cannot live inside a `RichTextBlock`:

| Block | Rendering |
| --- | --- |
| Paragraph, quote | Selectable `RichTextBlock` (quote with a leading accent border) |
| Heading | `RichTextBlock`, size scaled by level (H1 `PageTitleSize`, H2 `SectionTitleSize`, H3+ body semibold) |
| Fenced code | Border + language label, horizontal `ScrollViewer` over monospace no-wrap selectable text |
| List | Stacked rows; task items get a checked/unchecked box glyph before the text |
| Table | `Grid` with one column per header cell and one row per record; header row emphasized |
| Divider | A `Border` rule, never characters |

Streaming re-render must not flicker or destroy selection: the renderer
reuses block elements for the unchanged prefix (comparing block kind and
text) and rebuilds only the changed suffix; falling back to a full rebuild
is acceptable only if the manual streaming check in §15 still passes.
Unterminated constructs extend to end of input instead of flashing markers:
an unclosed fence is a code block, and an unclosed inline delimiter renders
its inner text without the delimiter at the tail. Selection in message
bodies is best-effort preserved by the prefix reuse.

### 9.3 Parser extensions

`ChatMarkdownParser` gains, in dependency order: heading level retained on
the block; code language already captured is now surfaced; recursive/stack
inline parsing so strong/emphasis/strikethrough nest (`**_x_**` works, and
code spans are never re-parsed inside); strikethrough run style; table
blocks (header row plus alignment separator, cells split and trimmed, rows
padded/truncated to header width); task-list detection on list items;
image syntax degrading to its alt text as an emphasis run. Safe links
(`http`/`https`/`mailto`) keep the existing `Hyperlink` behavior and
automation IDs; other targets keep the existing `text (target)` rendering.
No new package and no reflection: the parser stays hand-written in
`Features/Chat`, which keeps Native AOT unaffected.

## 10. Tool activity and turn dividers

`ChatToolActivityCard` receives the activity plus formatted time. Failed
tools expand on arrival: the card initializes its `Expander` expanded when
the incoming status is `Failed` and expands on the transition into `Failed`
(a user-collapsed failed card is not re-expanded by later updates). Every
activity has a disclosure for technical details, even when it has no summary
or output. The collapsed header contains the status icon/ring and tone, kind
glyph, primary title (Title → kind-specific label), and activity time. Status
is conveyed by icon and color; its text remains in the accessible name and
expanded "Technical details" section. Exact tool name, kind, and call ID also
appear in that section. Summary and content are visually
distinct regions separated by a divider; content is monospace, no-wrap,
horizontally scrolling, and selectable without a separate copy action.
Misleading glyphs are corrected (`Move` uses `Forward`, `Search` uses `Find`,
and `Execute` uses `Terminal`). Failed cards carry critical tone and the word
"Failed" in the collapsed header, so failure never requires a click to
discover.

`ChatTurnDivider` gains required `Status` (`ChatTurnStatus`), `TimeText`,
and nullable `Message`. Completed is Success with `CheckMark`, Failed is
Critical with `Cancel`, Cancelled is Caution with `Cancel`; Started is
subdued neutral with no glyph beyond its text, beneath the working
indicator, so turn boundaries read without four identical lines of prose.

## 11. Permission and question cards

Both cards render from their timeline items in chronological position on an
information-surface `Border` with an attention-tone icon (`Permissions` /
`Help`), wrapping title and description. Capability-off (`CanRespond`
false) renders the same card form with the explanation that this client
cannot answer and no controls. Zero-option permission requests render the
card with a "No options provided" note and no buttons.

### 11.1 Permission prominence — a DTO constraint

`ChatPermissionOption` is `(Id, Label)` only: the ACP adapter drops the
protocol's option kind (`allow_once`/`allow_always`/`reject_once`/
`reject_always`) before the FE sees it, and this pass may not change
Contracts. Prominence is therefore an FE heuristic over option `Id` then
`Label`, case-insensitive: an option matching a reject token (`reject`,
`deny`, `decline`, `cancel`) is subordinate (default button style, never
accent); an option matching `always` is never accent unless it is the only
option; the first remaining allow-like option gets the accent style. Agent
order is preserved and options wrap (`WrapPanel`) on narrow widths. The
heuristic and its brittleness are flagged in the PR per the direction
document's §10; the durable fix (carrying kind in the DTO) is a separate
Contracts decision, noted in §16.

### 11.2 Questions: real choice semantics

Single-choice fields (§11.2) render native `RadioButton`s grouped per field;
multiple-choice fields render native `CheckBox`es. Selection state comes
from the timeline item's `Selections` (state-owned, §5.1) and is visible
beyond text by construction. Submit is disabled until every field has at
least one selection, with the blocking reason as a caption in the card
("Answer every question to continue"); `RespondToQuestionAsync` revalidates
and refuses an incomplete submission into the card's `ErrorText` regardless.
All fields are required because the DTO has no optional flag — the recorded
default in direction §10.

Resolved cards (§5.2) replace controls with the chosen labels: permission
shows the chosen option; questions list each field prompt with its chosen
answer(s). Automation IDs keep the existing `ChatPermission_*` /
`ChatQuestion_*` patterns; new per-option controls use
`ChatQuestion_{FieldId}_{OptionIndex}`.

## 12. Entry points

The order page session list becomes structured rows: `ChatSessionRow` is a
whole-row native `Button` (no nested interactives) showing title, agent
profile name, `ChatSessionStatusLabel`, last-activity time, and — when
history replay is unavailable — a caution badge. The badge's accessible name
carries the full sentence from §7.1 (resume-aware); its visible text stays
"Not history-restorable". Rows remain sorted by `UpdatedAt` descending.
New-session creation and profile selection stay on the order page and now
also in the chat header through the one shared form (§7.1) — one flow, two
hosts. The board card consumes the extended aggregate (§6.2) through the
updated `OrderChatStatusLabel`; no other board behavior changes.

## 13. Gallery and tests

Every presentation change lands with its Gallery sample in the same change,
per `agents-doc/ui-design-system.md`. The Gallery samples the extracted
components directly (§4) with deterministic fake DTOs; page-level behavior
(scrolling, focus, dialogs) is covered by state tests and the §15 manual
pass, since the Gallery cannot host the page.

### 13.1 Gallery coverage additions

- **Foundations**: `ChatContentMaxWidth` row; `ChatSessionStatusLabel` in
  all nine statuses is sampled under Chat.
- **Chat — status chrome**: header component for all nine statuses crossed
  with restore-caution variants (replay / resume-only / neither); composer
  enabled, each disabled reason from §7.2, Stop present / absent /
  unavailable-during-question; recovery panels for Interrupted and
  Unavailable; Failed with its above-composer error.
- **Chat — cards**: permission with many wrapping options, long
  title/description, zero-option edge, reject/always prominence, resolved,
  capability-off; questions single- and multiple-choice unselected and
  selected, submit-blocked with reason, resolved, capability-off.
- **Chat — content**: user/agent/pending/streaming messages; empty
  transcript (`EmptyState`); truncated-transcript notice; turn dividers ×4;
  markdown suite (table, task list, nested emphasis, long code line with
  language label, unsafe link, image syntax, strikethrough); tool matrix —
  the full 10-kind × 4-status cross rendered grouped by status, plus
  failed-with-content expanded, long-line content, and each title/name
  fallback. The crossed data is asserted by `GalleryTests`, replacing
  today's cycling-status pairing.
- **Chat — configuration**: `ChatConfigurationPicker` idle, applying, and
  failed-with-retry states.
- **Orders**: `ChatSessionRow` in representative states (Idle, Working,
  NeedsPermission, Failed, Unavailable, closed, unrestorable badge);
  `ActiveOrderCard` across the extended activities instead of today's single
  fixed `SessionsIdle` sample.

### 13.2 Tests (`tests/CodeKitchen.FE.Tests`)

State/model level, following the existing `FakeChatApi` pattern:

- `OrderChatStatus` precedence: each status beats every lower status;
  `Creating` below `Working`; closed sessions contribute nothing;
  unrestorable secondary flag and explanations.
- Timeline chronology: interleaved message/tool/permission/question/turn
  events keep arrival order; answering leaves a resolved item with the
  chosen value; tool and message upserts replace in place without
  reordering.
- Truncation flag set exactly at the cap; timestamps retained on items.
- Per-session drafts: switching sessions neither leaks nor loses a draft;
  failed send keeps the draft and leaves no optimistic item.
- Question validation: incomplete submission refused with card error and no
  API call; complete submission sends exactly the selected answers.
- Composer reason derivation for every row of the §7.2 table; `CanCancelTurn`
  across statuses including the question-pending presentation state.
- Session switch clears stale transcript immediately; open failure for the
  same session keeps its last transcript and Retry re-opens.
- `GalleryTests` matrix assertions extended: nine session-status samples,
  10×4 tool cross completeness, deterministic timestamps/paths.

No architecture-test change is needed: the FE reference graph is unchanged
and no component gains an API dependency.

## 14. Implementation sequence

Each slice builds cleanly, lands its Gallery samples, and is restart-verified
before the next. Slice order differs from the direction document's §8 only
where a pure model change unblocks later work.

1. **Status system** (direction phase 3 core): `ChatStatusPresentation`,
   `ChatSessionStatusLabel`, aggregate precedence + activities, board label
   update, delete both duplicated switches, structured `ChatSessionRow`.
   Pure logic, fully unit-testable, no layout risk.
2. **Transcript model** (phase 2 core): unified timeline, timestamps,
   resolved retention, truncation flag, per-session drafts, scoped errors.
   Cards become chronological and stop disappearing; presentation still
   uses today's card bodies.
3. **Page chrome** (phase 1 remainder + phase 3 surface): extract header,
   composer, recovery panel; disabled reasons; Stop at the composer;
   header switcher and new-session hosting; composer error site; read-only
   notice relocation. Includes the `WindowDialogService` shell wiring.
4. **Live following** (phase 1 remainder): named scroll viewer, stick/jump
   controller, land-at-latest, focus return, errors out of the scroll area,
   empty state.
5. **Cards** (phase 2 remainder): card surfaces, radio/checkbox semantics,
   submit gating and validation, resolved presentation, capability-off form,
   permission prominence heuristic.
6. **Reading experience** (phase 4): centered column token, bubble
   timestamps/pending/streaming states, in-progress row, turn divider
   tones, tool fidelity (failed-expanded, content selection, technical details, glyphs,
   time), markdown container re-architecture and parser extensions.
7. **Gallery and verification** (phase 5): any remaining §6 samples,
   crossed-matrix assertions, the §15 manual pass, AOT publish.

## 15. Verification gates

Automated, per slice and at the end:

```bash
dotnet test CodeKitchen.slnx -f net11.0
dotnet build CodeKitchen.FE/CodeKitchen.FE.csproj -f net11.0-desktop
dotnet publish CodeKitchen.FE/CodeKitchen.FE.csproj -c Release \
  -f net11.0-desktop -r linux-x64 \
  -p:PublishAot=true -p:TrimmerSingleWarn=false
scripts/validate-markdown-lines.sh "Chat UI High Level Design.md"
```

Warnings from CodeKitchen assemblies in the publish are defects. Manual
pass (app restarted after QuickMarkup changes, never hot-reloaded as
evidence): launch `--gallery=chat` and `--gallery=orders` and walk every
§13.1 sample; then a live turn against a configured local agent — streaming
follow without scrollbar use, scroll up mid-turn and confirm the view holds
and Jump to latest appears, permission and question answered by keyboard
only with focus returning to the composer, Enter vs Shift+Enter, Stop from
the composer, a failed send preserving the draft, session switching without
draft leakage; narrow-window resize with no horizontal overflow or clipped
controls; light, dark, and high-contrast checks of status and bubble
treatments; long-line code and tool content scrolling horizontally with
text selection intact.

## 16. Risks and open decisions

- **Permission option kind is unavailable FE-side** (§11.1). The heuristic
  covers ACP-conventional ids (`allow_once`, `reject_always`, … survive as
  `Id`), but an agent with free-form labels can defeat it. Flagged for the
  owner; carrying kind in `ChatPermissionOption` is a Contracts change
  outside this pass.
- **Cancellation while a question is pending**: presentation shows a
  disabled Stop with reason (§7.2). If the application layer in fact admits
  `CancelTurnAsync` during `NeedsQuestion`, enabling it is a one-line
  `CanCancelTurn` change plus Gallery sample flip — confirm during slice 3
  and record the outcome; no backend change is assumed.
- **Markdown container re-architecture** (§9.2) is the largest rendering
  risk: block-element reuse across streaming chunks must keep selection and
  scroll stable. If prefix reuse proves impractical, the fallback is
  frame-coalesced rebuilds, accepted only if the §15 streaming check passes
  without visible flicker.
- **Enter-to-send in a multiline `TextBox`**: verify against IME composition
  during slice 3; if `KeyDown` misfires under composition, gate on the
  composition state rather than dropping the shortcut.
- **Virtualization is deferred**: the 256-item cap bounds rendering, and
  the truncation notice makes the bound honest. Revisit only if real
  transcripts prove the cap too small; `ItemsRepeater` would also force a
  scrolling-controller redesign, which is why it is not bundled here.
- **`Creating` aggregate rank and `Closed` non-contribution** (§6.2) are
  judgment calls the direction document leaves open; both are isolated in
  `FromSessions` and covered by precedence tests if the owner prefers
  different ranks.

## 17. Explicitly out of scope

- Any Contracts/Application/Hosting/Agents/Storage change, including
  carrying permission-option kind, new `IChatApi` methods, or transcript
  persistence.
- Attachment affordances, session rename/fork/delete/close UI, prompt
  queueing, message editing, search, export, slash commands, shell mode,
  and syntax highlighting beyond monospace presentation and language labels.
- Order/bench lifecycle behavior, chat lifecycle guards, operation feed,
  and shell navigation beyond hosting the new-session dialog in the chat
  page.
- Virtualized transcript rendering and visual-regression infrastructure;
  Gallery screenshots remain a manual review aid.
