# Chat UI Product Direction

Status: draft. Handoff spec for the agent implementing the next chat UI pass.

This document defines what the chat experience must feel like and which cases it
must cover. It does not define new backend behavior. `CodeKitchen Product
Direction.md` remains authoritative for product behavior, `v0.1 high level
design.md` §8–9 for the chat workspace contract, and
`Frontend Architecture Implementation Spec.md` §"Chat session" for the
frontend component contract. Where this document and those documents disagree
about chat presentation, this document wins; where they disagree about product
behavior (orders, benches, sessions, capabilities), they win.

## 1. Problem

Chat is the surface where the user watches an agent work, answers the agent,
and decides whether to trust what it did. Today the surface is functional but
hard to follow in a live turn:

- New content arrives without the view following it, and permission/question
  requests appear detached at the bottom of the scroll area, away from the
  tool call that triggered them. Errors from a send, permission, or
  configuration action render at the top of the transcript, away from the
  control that failed.
- The composer cannot be submitted from the keyboard, gives no reason when it
  is disabled, and puts "Stop turn" in the header instead of next to the
  control the user is looking at.
- Session state is plain text. The same session can read as idle or completed
  on the order board while the chat page calls it failed or interrupted, and
  states such as unavailable, interrupted, and starting have no dedicated
  presentation or recovery action.
- Agent output is flattened: timestamps, send/streaming state, and turn
  outcomes are invisible; failed tool calls stay collapsed like successful
  ones; code, diffs, logs, and tables wrap into prose.
- Several cases have no presentation at all: an empty transcript, a
  read-only finished order (its notice sits at the bottom of the scroll
  area), a truncated transcript, and question answers submitted with nothing
  selected.

The Gallery does not catch these gaps: its tool samples pair each kind with
exactly one status, its question sample never shows a selection, its
configuration sample never shows a changed value, and no sample renders the
chat page chrome (header, composer, banners) in any state.

## 2. Goals

- A live turn can be followed without touching the scrollbar, and the view
  never moves while the user is reading older content.
- Permission and question requests are answerable in place, in chronological
  position, with controls whose semantics (single choice, multiple choice,
  destructive choice) are visible and cannot be submitted half-answered.
- Session state means the same thing on the board, the order page, and the
  chat page, and every state has a next action.
- Agent output — prose, markdown, code, diffs, logs, tool activity — reads
  faithfully, in light, dark, and high contrast, at wide and narrow widths.
- Every case in §6 is reproducible in the Gallery without a kitchen, an
  agent, or a repository, so a reviewer can see the state before shipping it.

## 3. Non-goals

- No new backend, API, or protocol surface. In particular, capabilities that
  exist in `ChatCapabilities` but have no `IChatApi` method today (image and
  file prompt parts, session rename/fork/delete/close) stay unshown. This
  pass is presentation and frontend state only.
- No transcript persistence, search, or history export. CodeKitchen does not
  store transcripts; "resolved" cards and truncation notices are in-memory
  presentation of the current session only.
- No prompt queueing, message editing, undo/redo, fork-from-message, slash
  commands, shell mode, or suggestion box. UnoVibe is a visual reference for
  the qualities in §5 (per `v0.1 high level design.md` §8.1), not a feature
  list to copy.
- No external markdown or syntax-highlighting package. Rendering stays in
  `Features/Chat` and must remain AOT-compatible.
- No order, bench, or shell-navigation redesign beyond making chat status
  consistent where chat status is shown (§5.9).

## 4. Principles

1. **The live turn is the primary object.** The view follows new content
   until the user deliberately scrolls away; it never fights the user.
2. **Pending agent input outranks the transcript.** A permission or question
   request is the next thing the user must do, so it must be findable without
   hunting, without stealing keyboard focus.
3. **State is text, icon, and tone together** — never colour alone — and one
   shared presentation per status, reused on the board, the order page, and
   the chat page.
4. **Errors appear where the action happened** and say what to do next.
5. **Output fidelity over decoration.** Code and diffs are never re-wrapped
   into prose; a failure looks more urgent than a success, not identical.
6. **Nothing silent.** Pending sends, disabled reasons, truncation, and
   restore limits are visible states, not absent ones.
7. **Fluent and native.** Native controls, `KitchenTheme` brushes,
   `KitchenMetrics` tokens; every action has a keyboard path, an accessible
   name, a visible focus state, and a stable automation ID.

## 5. Experience requirements

### 5.1 Layout and scrolling

- The transcript uses one centered reading column at every window width.
  User and agent messages both live inside that column; on a wide window
  there is no dead zone between left-aligned agent bubbles and right-aligned
  user bubbles. The composer aligns to the same column. Introduce a chat
  content-width token in `KitchenMetrics` if `ContentMaxWidth` is not the
  right value, and sample it in Gallery Foundations.
- The transcript sticks to the bottom while the user is at (or near) the
  bottom, when they send a message, and when a permission or question request
  arrives. Scrolling up unsticks it; new content below the fold surfaces a
  "Jump to latest" action instead of moving the view.
- Opening a session lands at the latest content.
- Arriving pending requests scroll into view but do not take keyboard focus.
  Answering a request returns focus to a predictable place (the composer
  when it becomes usable).
- Long transcripts stay usable: either virtualize the list or keep the
  current cap, and whichever is chosen, reaching the cap shows a visible
  "earlier messages are no longer shown" notice — never silent removal.
- Narrow windows wrap permission/question options, configuration pickers,
  and bubbles without horizontal overflow or clipped controls, and the
  composer stays on screen.

### 5.2 Header and session context

- One compact header: back to order, order number, session title, agent
  profile name, and session status rendered with the shared status
  presentation (icon + text + tone) for all nine `ChatSessionStatus`
  values. "Working" shows progress; the header progress ring and the status
  must not contradict each other.
- The user can switch between this order's sessions, and start a new one,
  without returning to the order page. Creating a session keeps the existing
  restore-warning confirmation flow.
- The restore limitation ("not history-restorable") is a compact caution
  presentation, not a paragraph: it states whether the agent can resume its
  context and that earlier messages cannot be replayed, and it does not push
  the transcript down on every visit.
- Generic configuration pickers render only when the session advertises the
  capability and supplies options. Changing a selection must not reflow the
  transcript; the picker's busy state is scoped to the picker being applied
  (or the group behaviour is explained in place); the current value is
  discernible without opening the picker.

### 5.3 Composer

- Persistent at the bottom, aligned to the reading column, with a clear
  placeholder naming the order's agent work, not a generic label.
- Enter sends; Shift+Enter inserts a new line. The shortcut is discoverable
  in the placeholder or a caption. Mouse send remains.
- The composer is enabled only when a prompt can actually be admitted, and
  every disabled state shows its reason next to the composer: working,
  permission needed, question needed, session starting, session
  unavailable/interrupted/closed, order finished (read-only).
- "Stop turn" sits with the composer while a turn is cancellable, labelled
  in words (icon-only needs tooltip + accessible name per house rules). If
  stopping is unavailable while a question is pending, that is stated rather
  than the button simply vanishing.
- A failed send keeps the draft, shows the error adjacent to the composer,
  and does not leave a phantom sent message. Drafts are per session: switching
  sessions never carries one session's draft into another.
- Read-only sessions (finished order, closed session) show their notice in
  the header/composer area, not at the bottom of the scroll content.

### 5.4 Messages and streaming

- User messages right-aligned with accent treatment, agent messages left on
  the information surface, per the implementation spec. Both show speaker
  and time; agent messages show the agent profile name where it differs from
  a bare "Agent".
- An optimistic user message is visibly pending until the agent echoes it; a
  streaming agent message is visibly in progress. If no chunk has arrived
  yet in a working turn, an in-progress indicator shows instead of a blank
  area below "turn started".
- Re-rendering a streaming message must not flicker, reset scroll, or destroy
  the user's text selection more than necessary.
- An empty transcript shows the shared empty state ("No messages yet" plus
  what to do next) rather than a blank scroll area.

### 5.5 Markdown and code

Render faithfully, at minimum: heading levels scaled by level; paragraphs;
strong/emphasis including nested inline combinations; inline code distinct
from prose; fenced code blocks with their language label, monospace,
no mid-line wrapping (horizontal scrolling instead), and text selection;
nested ordered/unordered and task lists; blockquotes; thematic breaks as
rules, not characters; tables as tables or as clearly structured rows (never
space-joined prose); links for safe schemes (http/https/mailto) with the
existing safe-URI behaviour for other targets; strikethrough. Image syntax
degrades to meaningful alt text or a link, never a broken-image glyph.
Partial markdown during streaming must not flash raw delimiters at the user
any more than the incoming chunks force.

### 5.6 Tool activity

- Collapsed by default, except a failed tool call, which presents expanded
  (or equivalently prominent) with critical tone, icon, and the word
  "Failed" — a failure must not require a click to discover.
- Summary and content are visually distinct regions; content is monospace,
  scrolls horizontally instead of wrapping, and remains selectable (with a
  copy action if the control set allows one without new dependencies).
- The header row stays scannable: status icon/ring, kind icon whose glyph
  actually suggests the kind (fix misleading pairings such as folder-for-move
  and eye-for-search), one primary title line falling back title → tool name
  → kind label, secondary tool name only when it adds information, kind and
  status as text, and the activity time. Pending vs. in-progress must differ
  in text, not only in progress-ring colour.

### 5.7 Turn dividers

Turn stage dividers are quiet but not uniform: started, completed,
cancelled, and failed differ by tone/icon/text, each carries its time, and a
failed or cancelled turn reads as an outcome, not as neutral prose. A
"started" divider that adds nothing beyond the working indicator may be
subdued accordingly — the implementer chooses the least noisy form that
still marks turn boundaries.

### 5.8 Permission and question cards

- Both cards sit in chronological position in the transcript (where the
  request arrived), on a card surface with an attention tone, icon, title,
  and wrapped description. Capability-off presentation explains that this
  client cannot answer, in the same card form.
- Permission options wrap to multiple lines when needed and keep the agent's
  order. Reject is visually subordinate to allow choices (never the accent
  action); "allow always" is never more prominent than "allow once" unless
  the agent's option kind says otherwise.
- Question fields use real single-choice (radio) and multiple-choice
  (checkbox/toggle) controls with an obvious selected state beyond text.
  Submit is disabled until every field has at least one selection (the DTO
  has no optional-field flag, so all fields are required), and the reason a
  partial submission is blocked is visible. Option labels wrap.
- Answering does not erase history: the card transitions to a resolved
  presentation showing what was chosen, in place. Cards are removed only
  when the session itself is left.
- Every option is keyboard reachable with an accessible name tied to its
  request; automation IDs follow the existing `ChatPermission_*` /
  `ChatQuestion_*` patterns.

### 5.9 Session status, entry points, and recovery

One shared status presentation (text/icon/tone — extend `StatusLabel` usage
or a chat-specific wrapper over it) is the single source for status wording;
today's duplicated status-text switch in the order page and chat page must
collapse into it.

| Status | Chat page | Composer |
| --- | --- | --- |
| Creating | "Starting" + progress; empty/loading transcript area | Disabled, reason shown |
| Idle | Neutral status | Enabled |
| Working | Progress indication; latest tool/message visible | Disabled with reason; Stop available |
| NeedsPermission | Attention tone; request in view per §5.8 | Disabled, reason points at the request |
| NeedsQuestion | Attention tone; request in view per §5.8 | Disabled, reason points at the request |
| Failed | Caution/critical tone with the failure visible | Enabled (sending retries the turn); failure stays visible above the composer |
| Interrupted | Caution panel: connection lost, turn did not complete; Reconnect/Retry and New chat actions | Disabled, reason shown |
| Unavailable | Caution panel: preserved metadata, exact limitation, Retry and New chat actions | Disabled, reason shown |
| Closed | Read-only presentation with notice in header area | Absent or disabled with reason |

- The order page session list uses structured rows, not one long button
  string: session title, agent profile name, shared status presentation,
  last-activity time, and a restore-limitation badge when applicable. The
  whole row opens the session. New-session creation and profile selection
  stay here and in the chat header (§5.2) — one creation flow, not two.
- Board and order-page aggregation must not report idle/completed while any
  session is newer in a worse state. Precedence, highest first:
  NeedsQuestion → NeedsPermission → Working → Failed → Interrupted →
  Unavailable → Completed (a session whose last turn completed) → Idle.
  The existing secondary "cannot be restored" indicator is preserved
  alongside whichever primary state wins.
- Load failures keep the last good transcript for the same session and offer
  Retry that repeats activation; switching sessions still clears stale
  content immediately. Action errors (send, permission, question,
  configuration) render at the action site with the available hint/detail.

## 6. Required case coverage

Every row below needs a Gallery sample in the same change that ships the
presentation (house rule in `agents-doc/ui-design-system.md`), plus state
tests where behaviour is involved:

- **Tool activity:** every kind crossed with every status (or a justified
  representative subset argued in the PR, per Gallery rules), collapsed and
  expanded, failed-with-content, long-line content, and each title/name
  fallback.
- **Messages:** user, agent, pending user, streaming agent, empty
  transcript, truncated transcript, and markdown samples for §5.5 (table,
  task list, nested emphasis, long code block, unsafe link, image syntax).
- **Turns:** started, completed, cancelled, failed dividers.
- **Permission/question:** zero or one option edge cases where the agent
  sends them, many-option wrapping, long titles/descriptions, single- and
  multiple-choice fields in unselected and selected states, submit-blocked
  state, capability-off, and resolved presentations.
- **Page chrome:** all nine session statuses in the header, composer enabled
  and each disabled reason, stop-turn present/absent, restore-limitation
  caution, read-only finished order, configuration picker idle/busy/changed.
- **Entry points:** order-page session rows in representative states and the
  board aggregation precedence outcomes from §5.9.
- **Widths and themes:** the samples above at wide and narrow widths; status
  and bubble treatments checked in light, dark, and high contrast (OS-level).

## 7. Acceptance criteria

- [ ] Following a live turn needs no scrollbar interaction; scrolling up is
      never overridden, and "Jump to latest" appears when content lands below.
- [ ] A permission/question request is visible in chronological position
      when it arrives, answerable by keyboard, and leaves a resolved record.
- [ ] A question cannot be submitted with an unanswered field; a permission
      rejection is never the visually primary action.
- [ ] Enter sends and Shift+Enter breaks the line from the composer; the
      composer always explains a disabled state; Stop sits with the composer.
- [ ] All nine session statuses render through one shared presentation on
      board, order page, and chat page, with the §5.9 precedence, and no
      duplicated status-text switch remains.
- [ ] Interrupted/unavailable sessions offer Retry and New chat; failed
      sessions keep their failure visible while allowing a retry send.
- [ ] Code blocks and tool content scroll horizontally, keep their language
      label, and remain selectable; failed tools are prominent without a click.
- [ ] Markdown samples in §6 render as structured content, not space-joined
      prose or literal delimiters.
- [ ] Errors render at the action site; a failed send preserves the draft;
      drafts do not leak across sessions.
- [ ] Empty and truncated transcripts say so visibly.
- [ ] Gallery covers §6, including a crossed tool matrix and page-chrome
      states; `GalleryTests` asserts the crossings it claims.
- [ ] Desktop build succeeds; the app is restarted (not hot-reloaded) to
      verify QuickMarkup changes; keyboard walk, narrow width, and
      light/dark/high-contrast checks pass.

## 8. Suggested phasing

1. **Live-turn basics:** stick-to-bottom and jump-to-latest, error placement,
   composer keyboard submission, disabled reasons, Stop at the composer,
   per-session drafts.
2. **Pending input:** chronological permission/question cards, real
   single/multiple-choice semantics, submit validation, resolved states,
   focus and scroll behaviour.
3. **Status system:** shared status presentation, board precedence, the
   §5.9 per-status panels and recovery actions, structured order-page rows,
   in-page session switching.
4. **Reading experience:** centered column, timestamps and pending/streaming
   indicators, turn-divider tones, tool-content fidelity, markdown coverage
   in §5.5, truncation notice.
5. **Gallery and verification:** §6 samples, crossed-matrix tests, and the
   §7 manual pass.

Each phase lands with its Gallery samples and tests, builds cleanly, and
does not depend on a later phase to be reviewable.

## 9. Constraints for the implementing agent

- Frontend only: `CodeKitchen.FE` (`Features/Chat`, `Pages/Order`, `State`,
  `Gallery`, and shared `DesignSystem` components/tokens). No changes to
  Contracts, Application, Hosting, Agents, or Storage; no new `IChatApi`
  methods; no SQL outside `CodeKitchen.Storage.Sqlite` (none is needed).
- Follow `AGENTS.md`: components receive data and raise events (no API calls,
  navigation, or service resolution in components); state models own commands
  and errors; `KitchenUiComposition`/`KitchenShell` ownership is unchanged;
  construct graphs with `new`/factories (AOT), no reflection.
- Load `.agents/skills/quickmarkup/SKILL.md` before editing QuickMarkup, and
  verify with the desktop build plus an app restart — hot reload is not
  evidence for QuickMarkup.
- Any new `KitchenMetrics` token, `KitchenTheme` role, or enum-driven
  presentation gets its Gallery sample in the same change
  (`agents-doc/ui-design-system.md`).
- Preserve existing automation IDs where the control survives; new actions
  get stable IDs in the existing `Chat*` naming pattern.
- Do not copy UnoVibe providers, state wiring, or protocol-specific controls;
  translate only the visual qualities named in `v0.1 high level design.md`
  §8.1 and this document.

## 10. Decisions taken by default

The implementing agent should proceed on these defaults and flag them in the
PR rather than blocking on them:

- Prompt queueing while working: out of scope (§3). The composer explains
  itself instead.
- Resolved permission/question cards remain for the life of the in-memory
  session; they are not persisted and do not survive leaving the kitchen.
- Image markdown renders as alt text/link fallback; no remote image loading.
- Pending requests scroll into view but never move keyboard focus.
- All question fields are required, because the DTO cannot express optional
  fields; if the owner wants optional fields, that is a Contracts change and
  a separate decision.
- Sending from a `Failed` session is the retry path and is labelled as such
  in the composer reason area, not hidden.

## 11. Out of scope

- Attachment prompt parts, session rename/fork/delete/close UI, and any
  capability whose API does not exist yet.
- Transcript persistence, search, export, editing, or per-message actions.
- Syntax highlighting beyond monospace presentation and language labels.
- Changes to order/bench lifecycle safety, chat lifecycle guards, or the
  operation feed.
- Visual regression infrastructure; Gallery screenshots remain a manual
  review aid.
