# CodeKitchen Embedded Terminal — High Level Design

Status: implementation draft for `Embeded Terminal Product Direction.md`.

The product direction owns user-visible behavior and scope. This document maps that behavior onto
the current CodeKitchen architecture. `high level design.md` remains authoritative for order and
bench behavior, layering, persistence, and git safety. The frontend implementation spec remains
authoritative for QuickMarkup, components, activation, and accessibility.

## 1. Goals and scope

Add local interactive terminals to an active order's bench and make them available in the order
workspace alongside its details and ACP chat sessions.

The design must:

- Use UnoTerminal for terminal parsing, rendering, and input. CodeKitchen owns session creation,
  process lifetime, and the local PTY integration.
- Keep terminal input/output behind an asynchronous, transport-neutral session boundary so a future
  remote implementation can replace the local process adapter.
- Keep all terminal process state in memory. App restart does not restore terminal processes,
  scrollback, or terminal tabs.
- Stop and await terminal processes before checking a bench for finish/reuse.
- Preserve the existing order/bench ownership model, ACP APIs, and dependency direction.
- Target OpenCode's full-screen TUI as the acceptance workload, not only line-oriented shells.

This work does not implement git operations, diff/review, push, PR/MR, or OpenCode v2 API
integration. A terminal is a convenience surface, not a replacement for those planned features.

## 2. Current baseline

- `OrderPage` shows order details and session management. `ChatSessionPage` is a separate route.
  `KitchenShell` disposes the active route view on navigation.
- `OrderDetailsState` and `OrderChatState` are created per kitchen by `KitchenUiComposition`.
  Chat metadata is persisted; live ACP runtimes are owned by `ChatCoordinator`.
- `FinishOrderHandler` acquires `IOrderChatLifecycleGuard` before its bench safety check. The guard
  closes idle chat runtimes and refuses to finish while a chat is working or awaiting input.
- `IPersistentProcessRunner` is a redirected stdin/stdout process abstraction used for ACP's
  line-oriented protocol. It is not a PTY and must not be reused for interactive terminal apps.
- UnoTerminal has a separate FE library, a byte/resize `ITerminalTransport` boundary, and a demo
  `Porta.Pty` adapter. Its source is not currently part of the CodeKitchen solution.
- `App` has no asynchronous main-window closing handshake. Its current `Closed` subscription is
  only used by Gallery mode.

The design extends these seams rather than changing ACP process handling or putting OS work in FE.

## 3. Architecture

```text
CodeKitchen.FE
  Order workspace, ephemeral tabs, UnoTerminal control, UI transport adapter
        │ feature API calls and a terminal byte-session connection
        ▼
CodeKitchen.Contracts
  IOrderTerminalApi, terminal session metadata and transport-neutral connection
        │
        ▼
CodeKitchen.Hosting
  Per-kitchen terminal coordinator, live session registry, lifecycle guards
        │
        ├── CodeKitchen.Application
        │     Validate active order/bench; coordinate finish lifecycle
        │
        └── CodeKitchen.Platform
              PTY process host and OS-specific shell selection
```

`CodeKitchen.FE` continues to reference Contracts and Hosting, plus the UnoTerminal FE/control
projects. FE must not reference `CodeKitchen.Platform`, `Porta.Pty`, or process APIs.

Contracts remain free of Uno, XTerm.NET, and OS types. Add a small CodeKitchen terminal connection
contract there; adapt it to UnoTerminal's `ITerminalTransport` in FE. The UI adapter translates
output, input, and resize, and owns/cancels its output subscription. The backend connection owns
the PTY session, not the UI adapter.

The terminal connection contract is live and stream-oriented, not a durable DTO. It carries:

- A terminal session id and current running/exited state.
- An asynchronous byte-output stream.
- A thread-safe, non-blocking byte-input enqueue operation.
- A resize operation using a typed columns/rows value.
- Completion/exit notification and exit details when available.

The input enqueue operation must not block Uno's UI or parser thread. The backend owns a bounded or
otherwise explicitly managed write queue and a single PTY write pump. Output is streamed as bytes,
not decoded as lines or strings.

### 3.1 Project and dependency integration

UnoTerminal currently lives outside this repository under `/mnt/Data/Codes/UnoTerminal`; an
absolute `ProjectReference` would make CodeKitchen builds machine-specific. Integrate
`UnoTerminal.Contracts` and `UnoTerminal.FE` as a pinned, repository-relative source dependency
(prefer a submodule under `dependencies/UnoTerminal`). Do not copy the renderer into CodeKitchen or
reference an absolute developer path.

Verify the integrated projects against CodeKitchen's current Uno SDK, `net11.0-desktop` target,
Native AOT publish, and Windows portability requirements. Keep Uno package versions centrally
managed and do not claim WASDK support until that target is built and tested by CodeKitchen.

`CodeKitchen.Platform` adds a PTY adapter backed by Porta.Pty or the compatible PTY implementation
selected during integration. Do not add PTY dependencies to `UnoTerminal.FE` or Contracts.
`CodeKitchen.Platform` already has redirected-process support, but that support is not suitable for
this feature.

## 4. Runtime ownership and session state

The per-kitchen runtime owns an in-memory registry of terminal sessions. Each record is scoped to
one order and includes its id, order number, bench path, process connection, start time, and
running/exited state. It is not stored in SQLite, operation logs, or the filesystem.

Terminal sessions do not create order, bench, branch, or operation-journal records. Terminal
commands are direct user operations, not CodeKitchen-managed git/filesystem operations.

An order can create a terminal only while it is `Active` and has its assigned `Occupied` bench.
The start handler validates the order/bench assignment and path on the backend, then starts the
shell with the canonical bench path as its working directory. The FE never supplies a working
directory.

For an order without an active assigned bench:

- Do not start or restore terminals or chat sessions.
- Do not show a terminal or chat creation action.
- Render the order-details tab only.

Use the existing chat capability and restore rules for ACP entries. Source new chat entries from
the existing configured `AgentProfile` list; do not introduce a second provider/kind registry.
The existing `IChatApi`, chat metadata persistence, and restore flow remain authoritative.

Terminal and chat sessions are independent. Do not add locks intended to prevent one terminal or
agent from interfering with another. Users are responsible for coordinating commands and agents
that share a bench.

## 5. Starting and hosting a terminal

1. The order workspace creates a terminal surface and a FE adapter. Attach the adapter to
   `TerminalControl` before starting the process so it captures the actual initial grid size.
2. The workspace requests a new terminal for the selected order, passing the initial grid size.
3. The backend re-reads the order and bench, requires `Active` plus the matching `Occupied` bench,
   verifies the path exists, and canonicalizes it.
4. The PTY host selects the platform shell and starts it directly in the bench path, with the
   initial columns and rows. Do not interpolate user-provided text into a shell command string.
5. Set `TERM=xterm-256color` and `COLORTERM=truecolor`, preserving the inherited environment except
   for these terminal values. Keep shell selection and environment construction in Platform.
6. Once the PTY session is attached, stream its byte output to UnoTerminal. Route terminal bytes
   back through the PTY write queue. Resize changes go to the PTY, including the initial size.
7. Add the tab only after successful creation. On a failed start, dispose the partial session and
   show the expected error inline; do not leave a tab that appears usable.

Use the UnoTerminal demo's shell selection only as a starting reference. Keep executable,
arguments, working directory, environment, and PTY setup separate values. Use compile-time OS
selection where target behavior differs.

Terminal session states are runtime-only: `Starting`, `Running`, `Exited`, and `Failed` are
sufficient for the first pass. An exited terminal may keep its visible output in the in-memory
terminal surface until its tab is closed, the kitchen closes, or its order is finished. Do not
persist the scrollback.

## 6. Order workspace and tabs

Replace the separate order-details/chat-session destination with an order workspace keyed by order
number. Its pinned order tab presents current order details and actions. Other tabs host terminal
surfaces or existing chat-session content.

The workspace header follows the product direction:

```text
| [Back] | [Order] | [Terminal 1] | [Terminal 2] | [Chat Session 1] | [+ ▼] |
```

- Back returns to the Order Board.
- Selecting Order shows order details.
- Selecting a terminal or chat tab shows that session's content.
- The primary `+` action creates a terminal.
- Its menu offers new terminals, new chats from configured agent profiles, restorable chat sessions
  for this order that are not already open, and in-memory terminal sessions that are not already
  open. Show whether an existing terminal is running or exited.
- Do not show sessions belonging to another order.
- Opening an existing chat uses the current chat API restore behavior. Do not claim that CodeKitchen
  stores or replays chat transcripts.

Tabs are FE state, not saved data. The workspace starts with only the Order tab after app startup.
During the lifetime of an open kitchen, preserve terminal controls and their emulator buffers while
their processes remain alive, even when the workspace is hidden or another route is active. The
shell/composition owns these UI surfaces; state models must not own `UIElement` instances. This is
needed because disposing a terminal control would discard its emulator screen while its process
continues running.

Closing a terminal tab stops and awaits its process before removing the tab and emulator surface. If
stopping fails, keep the tab and surface open and show the error so the user can retry. On success,
the runtime session remains marked Exited and can be opened from the menu while its order is active;
opening it does not start another process. Order finish and kitchen shutdown also stop and await
terminal processes.

An entry from the Order Board that opens a chat session must navigate to the order workspace and
select that chat tab. Keep one awaited shell route activation; session state models do not navigate.
Reuse the existing chat page content and state where practical, but do not keep two competing
order/chat navigation models.

Every action has an AutomationId, keyboard path, visible focus, and accessible name. Keep native
Fluent tab/menu controls. The terminal surface itself must be focusable and have an accessible name.
Full terminal-cell screen-reader semantics are not supplied by the current UnoTerminal product and
are not a reason to add an unrelated accessibility framework in this pass.

## 7. Finish, bench reuse, and process shutdown

Serve, abandon, and abandon-with-discard release a bench. Before a user confirms any such action for
an assigned bench, show a confirmation stating that integrated terminal processes for the order
will be stopped. Always show it for an assigned bench rather than adding a process-count query just
to conditionally suppress the dialog. Keep the destructive action in the primary button, Cancel in
the secondary button, and make Cancel the default. Apply this to every UI entry point that can
finish an active order, not only the order page.

The finish path must stop and await terminal processes before `BenchSafetyChecker` runs. Keep
terminal creation and finish mutually exclusive with a per-order runtime gate so a terminal cannot
start after the stop pass and before the order is released.

Required ordering for an active order:

1. Acquire the existing git mutation gate and perform only the cheap order-state/assignment
   validation needed to reject an invalid finish request.
2. Acquire the chat finish guard. Preserve its existing rule that active or pending chat work blocks
   finishing and its existing runtime shutdown behavior.
3. Begin and commit the finish operation record before terminal process shutdown.
4. Acquire the terminal finish guard. It blocks new terminal starts, terminates every terminal
   session for the order, and awaits confirmed process exit. Hold the guard through bench release.
5. If any terminal process cannot be confirmed stopped, fail the finish operation and leave the
   order/bench assigned. Do not run the bench safety check, detach HEAD, or release the bench.
6. Run the existing clean/branch/in-progress-git checks only after process exit. If a check fails,
   leave the order active and the bench assigned; the terminal may already be stopped.
7. Continue the existing finish transaction and best-effort detach behavior. Release the terminal
   guard only after the order transition has committed or failed.

Do not hold a database transaction while stopping processes. The guard must cover terminal start
and finish for the same order, and process termination must not be user-cancellable once it starts.
Return a normal `Result` failure with a useful retry hint if process exit cannot be confirmed.

The PTY adapter must terminate the shell's process session/tree, not merely dispose the UI control,
and must await exit before reporting success. Verify the selected PTY library's actual semantics on
each supported OS. Do not silently release a bench when process shutdown fails.

### 7.1 Kitchen and application close

Closing a kitchen or the application stops every live terminal process in that kitchen. If any
terminal process is running, ask for confirmation before starting shutdown; state that the processes
will be killed and their terminal state will not be restored. If the user cancels, leave the kitchen
and all sessions running.

Window closing needs an asynchronous close coordinator at the app/window boundary. Do not wait in
the native close event or dispose the runtime from `Window.Closed` after the decision is too late.
On confirmation, await terminal and chat runtime disposal, the FE composition, and the kitchen
runtime before allowing the window to close. On shutdown failure, keep the app open and show the
failure rather than claiming the bench is safe.

Normal app shutdown kills terminal processes and discards terminal buffers and tab state. On the
next launch no terminal is restored or attached. Chat metadata follows its existing persistence and
restore rules.

An abrupt OS kill cannot display a confirmation. Verify that closing the PTY master or the selected
PTY provider's parent-death behavior does not leave a shell process tree writing to the bench. Do
not add persisted process ids or automatic process reattachment. If descendants can survive an
abrupt app exit, resolve that platform limitation before claiming the lifecycle requirement is met.

## 8. Ownership and security boundary

CodeKitchen starts the shell with the same OS user permissions as the application. It does not
sandbox, inspect, approve, or restrict commands entered by a user or agent. Commands may alter the
bench or any other resource that the user can access. This is an explicit product boundary, not a
claim that such commands are safe.

CodeKitchen owns the terminal process lifetime and the invariant that its own finish/reuse flow
waits for those processes before inspecting or releasing a bench. It does not own, journal, or
interpret commands or their output as CodeKitchen operations. Do not route terminal commands
through `IProcessRunner`, the operation journal, git adapters, or ACP chat providers.

Use the active bench path only as the initial working directory. Do not execute a preparation
script, git operation, or command on behalf of the user when creating a terminal. Clipboard and
terminal escape-sequence behavior follows UnoTerminal's documented policy; do not silently widen
its clipboard permissions.

The terminal byte-session connection is the future replacement seam. A remote implementation must
enforce permissions and policy on its server side. The local CodeKitchen client does not promise to
guard remote user or agent activity.

## 9. Failure and concurrency behavior

- Missing shell or PTY startup failure returns an expected error and creates no usable tab.
- Unexpected process/output failures are logged at the hosting/platform boundary and reflected in
  the terminal tab; do not swallow pump exceptions.
- Natural shell exit leaves an exited terminal surface with its in-memory output until cleanup.
- A failed tab-close stop leaves the terminal tab open and reports the failure.
- Shutdown failure keeps the session registered for retry and blocks bench release.
- A deleted/missing bench or an order no longer active is rejected by the backend even if FE still
  shows a stale tab.
- Terminal input is queued without blocking. Bound queues or define backpressure so a stalled PTY
  cannot grow unbounded memory.
- Each terminal has its own PTY, input/output pump, resize state, and emulator surface. Do not share
  a stream or terminal parser between terminal or ACP sessions.
- Cancellation can stop a pending query or an unstarted request. Once a process has started,
  session shutdown and finish coordination are awaited to completion.

Expected failures use `Result` and a `KitchenError`. Add terminal-specific error codes only where
they improve recovery or presentation; do not expose raw exception text as the only user message.

## 10. Testing and verification

Use temporary repositories, temporary `CODEKITCHEN_HOME`, and fake terminal-process ports for
application/hosting tests. Never run tests against the developer's repository or home directory.

### Application and hosting tests

- Terminal creation requires an active order and its assigned occupied bench.
- The requested directory is the canonical assigned bench path; no FE-supplied path is trusted.
- Initial PTY size, resize, input bytes, output bytes, natural exit, and shutdown are forwarded.
- Terminal start and finish for one order serialize; unrelated orders do not block each other.
- Finish stops all sessions and awaits exit before the bench safety checker is called.
- A failed or timed-out process stop prevents safety checks, git detach, order finish, and bench
  release.
- A later safety-check failure keeps the order active and bench assigned even though terminal
  sessions have already been stopped.
- Shutdown for one order does not kill another order's PTY.
- No terminal metadata, process id, input, output, or history is written to SQLite or operation logs.

### Platform tests

- Test shell selection, argument handling, initial size, environment, output, input, resize, and
  exit handling through a fake PTY where possible.
- Add a real PTY smoke test that starts a harmless command in a temporary directory, verifies
  output and resize, then awaits process exit. Never issue destructive commands.
- Verify process-tree teardown and parent-death behavior separately on supported OS targets.

### Frontend tests and Gallery

- No bench means no terminal/chat creation affordance; a stale UI cannot bypass the backend check.
- The workspace contains the Order tab, selects terminal/chat tabs, and routes Back to the board.
- Closing a terminal tab awaits process exit; a failed stop leaves the tab open and reports an error.
- New chat choices come from configured profiles; existing chat choices are limited to the current
  order and restorable sessions.
- Existing live terminal sessions can be reopened without starting a duplicate process.
- Terminal tabs and buffers are not restored after application restart.
- Every Serve, Abandon, and Discard-and-Abandon entry point shows the terminal shutdown
  confirmation for an assigned bench and defaults to Cancel.
- Window-close cancellation preserves the kitchen session. Confirmed close awaits process exit.
- Add deterministic fake terminal samples to Gallery without starting a real process or referencing
  a developer path. Cover running, exited, error, and narrow-layout states.
- Verify keyboard focus/typing, clipboard behavior, resize, light/dark/high-contrast presentation,
  and terminal use in OpenCode TUI on each supported desktop platform.

### Build gates

Run the existing solution tests and FE desktop build, then the existing Native AOT publish. Add the
new UnoTerminal and PTY projects to the build/test gates after source integration. CodeKitchen-owned
AOT warnings are defects. Run `scripts/validate-markdown-lines.sh` on this document and every other
edited Markdown file.

## 11. Implementation sequence

1. **Make UnoTerminal a reproducible dependency.** Pin its source and align project targets and Uno
   SDK/package management. Build the control in CodeKitchen before feature changes.
2. **Collapse the existing order/chat routes.** Move the existing details and chat content into one
   order workspace; route board chat entries to the selected session tab. Remove the obsolete
   separate chat route and duplicate session-management UI once all entry points use the workspace.
   Keep the current chat APIs and persistence.
3. **Prove the local PTY adapter.** Add the Platform port and adapter, including byte streaming,
   initial size, resize, process-tree termination, and focused tests.
4. **Add terminal feature contracts and runtime ownership.** Add the order-scoped API, transient
   session connection, backend validation, per-kitchen coordinator, and no-persistence tests.
5. **Coordinate order finish.** Add the terminal lifecycle guard and finish-operation ordering;
   cover stop-before-safety-check, failures, and start/finish races.
6. **Add terminal tabs and shutdown paths.** Adapt UnoTerminal in FE, preserve live terminal
   surfaces across navigation, add confirmations for order finish and kitchen/window close, and
   await runtime disposal before the window closes.
7. **Complete Gallery and live verification.** Test OpenCode TUI, all supported platforms,
   accessibility basics, theme behavior, Native AOT, and Markdown line validation.

Each QuickMarkup slice requires an app restart for reliable verification. Do not treat Hot Reload as
a successful FE build or visual acceptance.

## 12. Risks and decisions to verify

- **UnoTerminal source distribution:** source is currently outside this repository. The feature must
  choose and pin a repository-relative source dependency before a clean checkout can build.
- **Target compatibility:** UnoTerminal currently documents `net10.0-desktop`; CodeKitchen targets
  `net11.0-desktop`. Verify the project reference and Uno SDK compatibility rather than assuming it.
- **PTY process trees:** confirm the selected provider kills descendants and reports exit reliably
  on Linux, macOS, and Windows targets that CodeKitchen claims to support.
- **Abrupt app exit:** graceful close is coordinated by CodeKitchen, but a crash cannot show a
  confirmation. Verify the PTY master/parent-exit semantics and record any remaining limitation.
- **Terminal accessibility:** the current UnoTerminal contract focuses on keyboard reachability and
  does not promise screen-reader access to the terminal grid. Keep controls labeled and focusable;
  do not imply full screen-reader parity.
- **Window close deferral:** verify the supported Uno desktop window API can cancel/defer close
  while an awaited dialog and asynchronous teardown complete.
- **Rendering workload:** OpenCode TUI acceptance requires the UnoTerminal input-complete stage,
  including mouse reporting, required key chords, bracketed paste, and correct resize. Do not treat
  a shell prompt rendering successfully as terminal acceptance.

## 13. Definition of done

- An active order can create multiple independent PTY-backed terminal sessions at its bench.
- A non-active or unassigned order cannot create or restore terminals or chats through UI or API.
- The order workspace presents details, terminals, and existing ACP sessions as tabs, with Back to
  the board and the specified `+` behavior.
- Live terminal processes and emulator buffers survive in-app navigation but do not survive app
  shutdown or restart.
- Serve, Abandon, and Discard-and-Abandon warn the user and await terminal process exit before any
  bench safety check or release.
- App/kitchen close confirms before killing live terminal processes and awaits disposal.
- A failed process stop never frees or reuses the assigned bench.
- No terminal command/output/history is persisted, treated as a CodeKitchen operation, or presented
  as a security-sandboxed action.
- Existing order/bench, ACP, Native AOT, architecture, and frontend tests continue to pass.
- OpenCode TUI is verified on each supported desktop target, and build/docs verification passes.
