# v0 conformance audit — handoff

Snapshot of the CodeKitchen v0 implementation against the design docs. This is a work order, not
durable documentation. Delete it once the listed work is merged.

- Baseline commit: `eb9e560 UI improvements` (working tree clean at audit time).
- Verified passing at baseline: desktop build, all six test projects, and the Native AOT publish.
- Scope: `Contracts`, `Application`, `Storage.Sqlite`, `Git`, `Platform`, `Hosting`, `FE`, `tests`.
- Excluded: frontend-redesign differences (layout, control choice, page composition). UI appearance
  is intentionally different; missing behavior is not.

Read before starting: `AGENTS.md`, `CodeKitchen Product Direction.md`, `high level design.md`
(sections cited below), `Frontend Architecture and Design System Plan.md`,
`agents-doc/ui-design-system.md`.

## Rules for the implementing agent

- v0 only. Do not add v0.1 chat, v0.2 pause/descriptions/dependencies/recall, v0.3 diff/push/PR or
  `mr`, or v0.4+ scheduled cleanup.
- Do not stage or commit unless asked. Keep the working tree changes scoped to this list.
- Tests use temporary git repositories and a temporary `CODEKITCHEN_HOME`. Never touch
  `~/.codekitchen` or a real repository.
- Keep the AOT constraints: no reflection, no `Activator`, typed `ItemTemplate`, source-generated
  JSON. Run the publish command at the end.
- Markdown lines stay under 150 characters. Run `scripts/validate-markdown-lines.sh` after editing
  docs.
- Never "repair" a worktree by resetting, deleting, or force-removing outside the defined flows.
  Diagnostics are surfaced, not silently fixed.

## A. Defects to fix first

### D1 — Custom bench root breaks bench removal (P0)

Spec: §8.5, §13.3, §10.1.

Symptom: in a kitchen with a configured bench root, `RemoveAsync` and `RemoveUnusedAsync` refuse
every bench with `BenchMissing` / "path is outside the bench root". Benches are created under
`<override>/{kitchen-id}/bench-NNN`, but removal checks against the default root.

- `CodeKitchen.Application/UseCases/Benches/RemoveBenchHandler.cs:59` calls
  `pathLayout.BenchRoot(context.KitchenId, null)`; it must pass the setup `BenchRoot`, like
  `StartOrderHandler` does.
- `RemoveUnusedAsync` shares this handler, so bulk cleanup is affected too.

Fix: load setup in the same read transaction and pass `setup.BenchRoot` to `BenchRoot`.

Done when: a Hosting test with a custom bench root removes a bench and `RemoveUnused` succeeds;
removal of a path outside the configured root still fails.

### D2 — Recheck short-circuits occupied benches (P1)

Spec: §8.5 — `RecheckAsync` re-runs existence, registration, branch, and cleanliness probes.

- `CodeKitchen.Application/UseCases/Benches/RecheckBenchHandler.cs:51-57` marks any assigned
  non-Available bench `Ok` without probing status, branch, or in-progress git state. A dirtied
  occupied bench shows `Ok` on the Benches page but `Dirty` after reopen.

Fix: remove the short-circuit; run the same probes as `ReconcileKitchenHandler` (branch matches the
order branch, not checked out elsewhere, no rebase/cherry-pick, clean). Keep `Ok` only when all
pass.

Done when: tests cover occupied+dirty → `Dirty`, occupied+wrong branch → `Broken`,
occupied+rebase → `Broken`.

### D3 — App settings round-trip `null` as `""` (P2)

Spec: §11.8; contract `AppSettings(string? EditorCommand, string? TerminalCommand)`; "null means
absent, do not use `""`".

- `CodeKitchen.Storage.Sqlite/SqliteAppSettingsStore.cs` writes `""` for null, forced by
  `app_settings.value TEXT NOT NULL` in `Migrations/Global/001_initial.sql`.
- Masked today by `?? ""` in `SettingsState.cs:55-56`; fix the storage contract instead of the mask.

Fix options: nullable column, or a `present` flag; add a migration and keep the existing DB readable.
Update the store, `AppSettingsApi`, and the FE load/save path to stop substituting `""`.

Done when: a Storage test round-trips null and empty distinctly, and the FE sends null for a blank
field.

### D4 — Branch slug drops whole tokens containing non-ASCII (P2)

Spec: §6.7 step 3 — keep ASCII letters/digits, drop punctuation and every non-ASCII **character**.

- `CodeKitchen.Application/Domain/Orders/OrderBranchName.cs:34-37` skips the entire whitespace
  token when any character is non-ASCII, so `Fix café bug` becomes `codekitchen/00N-fix-bug`
  instead of `codekitchen/00N-fix-caf-bug`.

Fix: filter per character, keep the ASCII remainder of the token, then apply the existing
collapse/trim/lowercase/truncate steps.

Done when: tests cover mixed tokens (`café` → `caf`), fully non-ASCII titles (slug empty), and
lookalike characters.

### D5 — Operation log path is written twice in one transaction (P3)

- `CodeKitchen.Application/Operations/OperationJournal.cs:23-30` inserts with `log_path = ''`,
  then updates the row with the real path before commit.

Fix: compute the path before insert and pass it to `OperationRecord.New`. Keep the update only if
the insert API requires a two-step path for another reason; otherwise remove it.

## B. Missing v0 functionality

### B1 — Force bench removal (P1)

Spec: §8.5 ("Force removal requires an explicit confirmation and is only for owned bench paths"),
§13.4, §11.5.

Current state: `IBenchApi` exposes only `RemoveAsync(benchNumber)` and `RemoveUnusedAsync()`
(`CodeKitchen.Contracts/Api/IBenchApi.cs:12,16`); the handler hardcodes `force: false`
(`RemoveBenchHandler.cs:98`). There is no way to remove a dirty bench, and no confirmation surface.

Required:

- Contract: add a force-removal call that carries explicit confirmation, e.g.
  `RemoveAsync(BenchRemovalRequest)` with `Force`. Keep the non-force behavior for the normal path.
- Handler: force removal only when the bench row is assigned to no order, the canonical path is
  under the configured bench root, and the path is a registered worktree. Use
  `git worktree remove --force`; then delete the DB row. Journal the command and outcome.
- A dirty bench must still be offered the safe alternatives (serve, abandon, release ownership).
- FE: destructive confirmation dialog via the window-bound helper, `DefaultButton=Close`, typed
  form component, automation IDs, focus state. Show the bench path and the git command risk.
- Failure policy: never fall back to deleting the directory when `git worktree remove` fails.

Done when: Hosting tests cover force removal of a dirty owned bench, refusal for occupied benches,
refusal outside the bench root, refusal for unregistered paths, and no directory deletion on git
failure. FE tests cover confirmation cancel and confirm.

### B2 — Editor command setting is ignored (P1)

Spec: §1 (editor/terminal/file-manager launching), §11.8 (settings edits editor command), §11.5.

- `CodeKitchen.Platform/WorkspaceLauncher.cs:27-33` always launches `code` for
  `WorkspaceTarget.Editor` and never reads `AppSettings.EditorCommand`.
- `SettingsState.cs:111` persists the value and `Pages/Settings/SettingsPage.cs:32` exposes the
  field, so the setting currently does nothing.
- `tests/CodeKitchen.Hosting.Tests/WorkspaceLauncherTests.cs` covers terminal only.

Fix: mirror `OpenTerminalAsync` — load settings, use a non-blank configured command with the bench
path as working directory, otherwise use the default `code` with a clear "install VS Code or set an
editor command" error. Preserve the existing error mapping in `Start`.

Done when: tests cover configured editor command, default fallback, launch failure hint, and a
settings-read failure.

### B3 — Activation handoff is produced but never consumed (P1)

Spec: §12.1 — the owner publishes `KitchenActivationRequest`; "the shell's pump raises and focuses
the window, best effort"; the second instance exits successfully; the handoff is not an error.

Current state:

- `IKitchenSession.Activation` is wired (`KitchenSessionFactory.cs:44,59-62`), but nothing in
  `CodeKitchen.FE` subscribes to it.
- `CodeKitchen.FE/State/KitchenPickerState.cs:68-70` maps `ActivatedExistingInstance` to
  `"This kitchen is already open in another CodeKitchen window."`, presenting a successful handoff
  as a failure.

Required:

- In `KitchenUiComposition`, start a session-lifetime pump over `session.Activation.ReadAsync`, and
  on each request raise and focus the main window, best effort. Do not let focus failure change the
  outcome.
- Treat `ActivatedExistingInstance` as success in the picker: exit the second instance with success
  (or show a non-error notice if the app stays open), and never surface it as `OpenError`.
- Keep the single-instance guarantee in the file lock; the pump is best effort.

Done when: a Hosting test proves the owner receives a request; an FE state test proves
`ActivatedExistingInstance` is not an error; manual check that a second launch focuses the owner.

### B4 — Reconciliation does not verify active orders have a bench (P2)

Spec: §8.7 step 4 — for each active/paused order, verify an assigned bench, the bench has the
order branch, and the branch is not checked out elsewhere; inconsistencies become diagnostics and
block transitions.

- `ReconcileKitchenHandler.cs:47-50` iterates benches only. An Active/Paused order with
  `assigned_order_id = NULL` is never examined.
- `OrderDetail`/`OrderCard` have no order-level diagnostic field, so there is no transport for the
  result.

Required: add an order-level diagnostic to the contract (nullable, absent by default), compute it in
reconciliation, surface it on the board card and order detail page, and keep transitions blocked
(the existing preflights already fail; the diagnostic explains why). Do not auto-fix.

Done when: a reconciliation test covers active-without-bench and bench-without-branch; FE shows the
diagnostic without navigating.

### B5 — Reconciliation runs only on open (P2)

Spec: §8.7 — "Reconciliation runs on open and before every mutating operation."

Current state: mutation handlers run their own preflights, which covers the documented failure
modes, but cross-row drift is not reconciled and the specified mechanism is absent.

Decision needed: implement reconciliation before mutations, or amend the design to state that
per-handler preflights are the v0 mechanism. Default to implementing it.

Implementation note: call reconciliation at the Hosting API boundary before invoking a mutating
handler, never inside an open transaction, and keep it outside the serialized git gate. It must
remain non-destructive.

Done when: a Hosting test dirties a bench out-of-band, invokes a mutation, and observes the
reconciled health/diagnostic rather than only a preflight error.

### B6 — Remote base refs skip the fetch (P2)

Spec: §9.4 step 4 — always `git fetch <remote> <branch>`; continue only if it fails and
`refs/remotes/<remote>/<branch>` exists.

- `CodeKitchen.Application/UseCases/Git/BaseRefResolver.cs:24-27` returns success as soon as the
  remote-tracking ref exists, so a stale `origin/main` is used silently.

Fix: fetch first, then check the ref; on fetch failure use the existing ref when present, otherwise
return `BaseRefNotFound` with stderr detail. Do not add a timeout that abandons a running fetch.

Done when: tests cover fetch called even when the ref exists, fetch failure with existing ref
succeeds, and fetch failure without the ref fails.

## C. Minor deviations

### C1 — Duplicate `GitProcess` registration

`CodeKitchen.Hosting/KitchenSessionFactory.cs:34,37` registers `AddCodeKitchenGit()` and a second
`new GitProcess(new ProcessRunner())` bound to the repository root. Collapse to one instance (or a
factory that sets the working directory) so the serialized git gate and runner are shared.

### C2 — Lease reports kitchen id 0

`CodeKitchen.Platform/KitchenInstanceCoordinator.cs:105` sets `KitchenId { get; } = 0` even though
the constructor receives the real id. Diagnostic-only, but wrong when logged.

## D. Test gaps against §14

Add these while implementing the items above; they also pin down safety rules that currently rely on
integration coverage.

- §14.1 Application orchestration (no such tests today; `CodeKitchen.Application.Tests` is domain
  only): start/finish/remove/release with fake repositories and fake git; failure paths for dirty
  bench, missing branch, wrong checked-out branch, rebase in progress, setup-script failure, DB
  commit failure; journal/event ordering; reconciliation decisions.
- §14.2 Git: fetch-failure behavior.
- §14.3 Storage: WAL enabled, busy timeout, concurrent read while one writer commits.
- §14.4 Hosting: `KitchenLocked` fallback when the activation endpoint is unreachable; linked
  worktree maps to the same kitchen identity; failed open releases the lease and leaves no
  half-built session.

## E. Verified conforming — do not rework

- Dependency direction, single composition root, no static stores, `Application` free of SQL/git/fs.
- Persistence: `AUTOINCREMENT`, unique `assigned_order_id`, check constraints, UTC ms, short
  transactions, embedded ordered migrations, WAL/FK/busy timeout, operation row before external work.
- Start: fresh checks, recovery JSON, safety-gated release on failure, no `-B`/reset, `--no-track`,
  branch reuse on retry.
- Finish/abandon: clean-only serve/abandon, separate confirmed `AbandonAndDiscardAsync`, no
  destructive git outside those flows.
- Single instance: exclusive lock, `activate` handshake, `ActivatedExistingInstance` result, lease
  release on close.
- Limits: warning/max enforcement, occupied/dirty exclusion, per-bench removal report.
- FE lifecycle: awaited navigation, no `_hasLoaded`, per-page loading/error/retry, request-generation
  guard in order details, targeted event refreshes, operation feed and toasts, per-kitchen state.
- Native AOT: source-generated JSON, typed templates, clean publish for CodeKitchen code.

## F. Suggested order of work

1. D1 (blocking bug), then D2.
2. B6, D4, D3 — small, independent, test-first.
3. B2, B3 — platform and composition.
4. B1 — contract + handler + FE dialog, largest surface.
5. B4, B5 — contract and reconciliation behavior; agree on the B5 decision before coding.
6. D5, C1, C2 — cleanup.
7. Section D tests, then full verification.

## G. Review order for the resulting change

Backend first, then frontend; configuration and contracts before entry points before handlers.

1. `Migrations/Global/*` + `SqliteAppSettingsStore.cs` — D3.
2. `Contracts/Api/IBenchApi.cs`, `Contracts/Benches/*`, `Contracts/Orders/*` — B1, B4.
3. `Application/Domain/Orders/OrderBranchName.cs` — D4.
4. `Application/UseCases/Git/BaseRefResolver.cs` — B6.
5. `Application/UseCases/Benches/RemoveBenchHandler.cs` — D1, B1.
6. `Application/UseCases/Benches/RecheckBenchHandler.cs` — D2.
7. `Application/UseCases/Kitchens/ReconcileKitchenHandler.cs` — B4, B5.
8. `Application/Operations/OperationJournal.cs` — D5.
9. `Platform/WorkspaceLauncher.cs` — B2.
10. `Platform/KitchenInstanceCoordinator.cs` — C2.
11. `Hosting/KitchenSessionFactory.cs` + API boundary for B5 — C1, B5.
12. `FE/Composition/KitchenUiComposition.cs` — B3 pump.
13. `FE/State/KitchenPickerState.cs` — B3 messaging.
14. `FE/Features/Benches/*`, `FE/Pages/Benches/*` — B1 dialog.
15. `FE/Features/Orders/*`, `FE/Pages/Orders/*` — B4 diagnostic.
16. `tests/*` — section D, in the order Application → Storage → Git → Hosting → FE.

## H. Verification commands

```bash
dotnet build CodeKitchen.FE/CodeKitchen.FE.csproj -f net11.0-desktop
dotnet test CodeKitchen.slnx -f net11.0
dotnet publish CodeKitchen.FE/CodeKitchen.FE.csproj -c Release -f net11.0-desktop -r linux-x64 \
  -p:PublishAot=true -p:TrimmerSingleWarn=false
scripts/validate-markdown-lines.sh
```

Expected: no warnings from CodeKitchen code; only Uno Win32/macOS/WebView warnings in the AOT
publish.
