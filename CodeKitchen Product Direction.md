# CodeKitchen Product Direction

A place where we can cook code...

It's what the internet called "software factory." But we are not really making a factory. We make it easy to manage project.

But I'll design the product in my own terms rather than jumping into the hook line.

I'll make comparsion against other project that I have: UnoVibe. WWWe previously have UnoVibe project that is basically OpenCode chat wrapper `/mnt/Data/Codes/UnoVibe/wt-develop/`.


## Problem: Agents work take time

An agent working on a project sequentially is very slow and inefficient. Manual effort from human even work faster on some tasks.

In computing terms, that's singled threaded. Therefore, it makes sense to go multi-threading, which would speed up things way faster.

Many coding agents solve this by creating a new worktree for each chat whenever requested by user. For each worktree, it has to be created and files copied by git and then takes a while to install dependencies (npm install, for instance) before work can begin. As there are too many worktrees, there are also disk consumption. Usually, there's no such way to tell them "task is completed" (ie. PR is merged, no longer needed. Code merged to main), and it's hard to have a heuristic cleaning these up.

Other problems with these chat platforms are that they are not really easy to use:
- The interface usually is all-in-one. You expect to work in all projects within a single window, which leads to less real estate per project.
- It is very hard to mark as done. Archiving works but UI does not really make it easy to do it, probably linked to limited real estate. And they usually only show 5 chats per project.
- I have not verify this fact, but they optimized for chats rather than workspaces.
- They assume you want to merge to main branch after you are done with the worktree. Not something you are always allowed to do in corporate setting. (you can't push local main branch up due to protected branches)

Another way that they solve the problem is remote workspace, but I won't mention much here. Remote workspace costs remote compute and is not avaliable to everyone to afford and from what I heard, UX is also not the best thing.

### My current (manual) solution

I manage worktrees by myself. Code editors like Cursor allows me to spawn chats within the workspace level. 

```
➜  UnoVibe ls
wt-1  wt-2  wt-3  wt-4  wt-develop
```

This works very well at first. As I parallelize more, I just create more worktrees. However, it stopped scaling due to cognitive workload.

For each worktree created, I need to remember:
- What this worktree is currently for?
- Is this worktree free to use? What worktree I can use for new task?
- Out of 10 worktrees (for example), which is free?

One way to mitigate is maintaining separate notes, which takes away a lot of time maintaining it, and stopping to maintain makes it dissaster again.

## CodeKitchen Product general idea

Since I want to be a bit more playful, I'll use the kitchen term as the product, user facing terms, and I'd like this to be used in code also where relevant.

1 window manages 1 git repository. We call an opened git repository a "kitchen."

In the kitchen, it show orders. In technical terms, an order is a task. A task metaphorically resembles a work scope of about 1-3 story point Jira ticket. (Note: we do not plan to integrate with Jira for this product. This is just a metaphore)

1 order is worked on 1 git branch with working directory on a worktree.
- Git branch is created and inherited from user selected branch - with "default branch" (that is set during setup) as the default option or user selects base branch explicitly.
- A worktree managed by CodeKitchen is a "bench". Bench is created on demand if one is not avaliable. Setup script runs before bench is ready for use (both new and reused bench).

An order has an identifier (number), name (single line string, user provided name), and later will have details (multi line string, out of scope of v0)

An order have these states
- Group 1: Waiting
  - Planned (represents work that will be done later)
- Group 2: Cooking
  - Active (has an active bench)
  - Paused (Item is temporary inactive)
- Group 3: Finished
  - Served (represents completed state)
  - Abandoned (represents deleted state)

New order may be planned or requesting bench immedietely. Cooking order have a branch and a bench. Finished order may have a leftover branch (unless user manually delete them via their own git operations) and no longer owns the bench and other order when it needs to be activated may pick it up.

An order can have multiple chat sessions, for instance if user needs to reset context or start from beginning to save context.

After order is done, user can open PR (GitHub), MR (GitLab), or merge directly to a preferred default branch (provided no merge conflicts), which then user can mark the order to any of finished state, freeing the bench and some other task can reuse this bench.

An order can be paused. Paused item still occupy the bench and cannot be released; pausing is intended for work waiting on something external, such as review, so the bench is ready when work resumes.

### Terminology

A quite important section considering we are using kitchen terms.

- Kitchen - A workspace managing git branches of a single git repo, in a single application window
- Order - A task to be completed
- Bench - refers to a worktree managed by CodeKitchen
- Worktree - refers to any worktrees in a git repository (including ones not managed by CodeKitchen)
- Git Branch - refers to any git branches in a git repository (including ones not managed by CodeKitchen)
- Chat Session - A chat session
- Logbook - Finished order list
- "managed by CodeKitchen" / "owned by CodeKitchen" - Ownership is considered to be owned by CodeKitchen and CodeKitchen may act on it. Both "managed" and "owned" in that context may be used interchangably

### UI/UX

Initial landing page: pick a folder, for example, `/mnt/Data/Codes/CodeKitchen`, initial setup goes to initial setup dialog, navigate to the kitchen manager

#### Setup dialog

Setup asks for
- Default branch (can be remote branch too)
- Worktree preparation script
- TODO: once i have more ideas

Setup MUST validate existence of the default branch. A remote default follows the same rule as Order Start: fetch is best-effort, and setup fails only when the remote-tracking ref is absent locally.

#### Kitchen manager

Navigation is placed on the left. Page on the right
```
Order Board # All waiting and cooking orders, create new order in this page
---
# active orders
#012 Authentication
- Chat Session 1
- Chat Session 2
- Chat Session 3
- ...
#015 Navigation
- ...
#016 Dark mode
- ...
---
Logbook # Finished orders
---
Benches # Manage benches
Settings
```

Sidebar does not include paused orders and finished orders.

#### Order Board

Order board represents a "Home" that user will usually return to so that they can manage.

```
[Order] [Order] [Order]
[Order] [Order] [Order]
[Order] [Order]
[Button: new order button] # always align left
```
Planned Order
```
┌──────────────────────────────────────────────┐
│ #012 ○ Planned                        │
│ Implement user authentication           │
│                                         │
│                                              │
│ We would like to support authentication with password... │
│                                              │
│                      [(Play button) Start][v] │
└──────────────────────────────────────────────┘
```
Active Order
```
┌──────────────────────────────────────────────┐
│ [spinner] #012 ● Active • Bench 01          │
│ [       ] # Implement user authentication    │
│                                              │
│ ⎇ codekitchen/012-implement-user-authentication │
│                                              │
│ We would like to support authentication with password... │
│                                              │
│ Sessions                                     │
│  [checkmark] Initial implementation          │
│  [spinner] Fix token refresh                 │
│  [spinner] Investigate session expiry        │
│                                              │
│ [Bench Commands]         [Review changes][v] │
└──────────────────────────────────────────────┘
```
Paused Order
```
┌──────────────────────────────────────────────┐
│ [ pause ] #012 ○ Paused • Bench 01          │
│ [ icon  ] # Implement user authentication    │
│                                              │
│ ⎇ codekitchen/012-implement-user-authentication │
│                                              │
│ We would like to support authentication with password... │
│                                              │
│ Sessions                                     │
│  [checkmark] Initial implementation          │
│  [pause] Fix token refresh                   │
│  [pause] Investigate session expiry          │
│                                              │
│ [Bench Commands]      [(Play button) Resume] │
└──────────────────────────────────────────────┘
```

- The order title should be big, branch and top metadata can be small/subtitle
- Status after the order number is the order status
- Big status on the left is the status of the sessions. See UnoVibe home page card - for example it has a big spinner there when session is working in home page.
  Icons (tie break by whatevwer is first)
  - `?`: at least a session has a question
  - key icon: at least a session has a permission request
  - ProgressRing spinning: at least one session is working
  - check mark: Nothing running (after at least a session is completed)
  - chat: Nothing running
- Bench Commands, last 3 similar to UnoVibe FolderActions:
  - View order in more detail
  - Open in Terminal
  - Open in Editor
  - Open in File Manager
- Start button split button dropdown is "Start from different base branch"
- Review changes is the default option. Other options on the split button are
  - [trash] Abandon

##### Order Creation

Order creation asks for the title, optional description, and a checkbox "Give this order a bench now."

System also asks for optional field: orders dependencies (order(s) that must be done before this item). Dependencies are scheduling-only: they block Start but do not choose the base branch, which is always selected explicitly at Start. Keeping dependencies out of branch selection means starting, pausing, or finishing one order never changes another order's base; inherited bases are described in Far future vision.

This creates a planned order. If the checkbox is ticked, it does "Order Start" immedietely after creation.

##### Order Start

If waiting order depends on no cooking or waiting order, system default to base on default branch if user click the button, and asks with a dialog for base branch if user click.

System does not allow starting a waiting order if does not match condition above.

System refuses to start if the kitchen is at the maximum bench count. A planned order can still be created at the limit; only Start is refused.

Note: UI/UX on planned item and order creation should reflect this logic above too (ie. should it be split button, should button be disabled)

Validate that branch exists if it is local branch. If base branch is a remote branch, `git fetch <remote> <branch>` runs first. If failed due to network unavaliable, it continues anyway if `<remote>/<branch>` exists locally, but fails if it does not.

#### Order page

```
#012 ● Active • Bench 01

# Implement user authentication

Description
> We would like to support authentication with password.
> 
> Need to make it secure and make sure to refresh token.
> Timeout is after 6 hours.

Implementing Branch: codekitchen/012-implement-user-authentication

Sessions
┌──────────────────────────────────────────────┐
│ ● Initial implementation                 │
└──────────────────────────────────────────────┘
┌──────────────────────────────────────────────┐
│ [spinner] Fix token refresh              │
└──────────────────────────────────────────────┘
┌──────────────────────────────────────────────┐
│ [spinner] Investigate session expiry     │
└──────────────────────────────────────────────┘
```
Session state is similar to the previous one:
- `?`: at least a session has a question
- key icon: at least a session has a permission request
- ProgressRing spinning: at least one session is cooking
- check mark: Nothing running (after at least a session is completed)
- chat: Nothing running

Cards hitbox is basically entire card, navigate to the chat session

#### Benches page

```
┌──────────────────────────────────────────────┐
│ Kitchen Benches                               │
├──────────────────────────────────────────────┤
│ Bench 01    Occupied    Order #012           ⋮ │
│ Bench 02    Occupied    Order #015           ⋮ │
│ Bench 03    Available                        ⋮ │
│ Bench 04    Available                        ⋮ │
│ [Remove all unused benches]                    │
└──────────────────────────────────────────────┘
```

`⋮` Manage benches action,

for avaliable bench
- Delete
- Release Ownership (CodeKitchen no longer manage this worktree)

for occupied bench
- Navigate to order

#### Logbook

Logbook shows the list of finished orders.

```
┌────────────────────────────────────────┐
│ Logbook [Clean up unused branches] │
├────────────────────────────────────────┤
│ #001    Served                   ⋮ │
│ #002    Served                   ⋮ │
│ #003    Abandoned                ⋮ │
│ #004    Abandoned                ⋮ │
└────────────────────────────────────────┘
```

`⋮` Manage order

- Recall - recall the order back to work
  - Confirmation dialog asking to bring back to active or planned state
- Delete - deletes the item permanently
  - Branch is no longer owned by CodeKitchen (more in ownership section below)
  - Optionally a confirmation dialog stating this cannot be undone and asking whether to also delete the branch.
- Unlink branch
  - confirmation dialog stating that this item will no longer be able to be recalled 
- Delete branch
  - confirmation dialog stating that this item will no longer be able to be recalled and local branch data will be permanantly lost

#### Chat Page

TODO Design: similar to UnoVibe FE.

### Order's branch

Branch is created from order with its id and the kebab-case version of the english characters on the title. If the generated branch name already exists (due to failure and retry or some other edge case that somehow that branch exists), tiebreak by adding dash and some numbers or characters is fine.

With other language characters or other special characters, ignore those characters. If all characters are ignored, it will just be the id. Spaces become `-`. Trim start and end

Example:
- #12 Implement User Authentication -> `codekitchen/012-implement-user-authentication`
- #13 Don't do this!? -> `codekitchen/013-dont-do-this`
- #14 հеⅼⅼо ԝо𝗋ⅼԁ -> `codekitchen/014` # character lookalike are not treated as regular english characters
- #15 สวัสดี -> `codekitchen/015` # foreign language are not regular english characters

Order branch cannot be deleted or unlinked while the order is cooking (Active or Paused).

Order branch does not have tracking (upstream) set, like a branch created from VSCode. CodeKitchen creates it with `git checkout --no-track -b <branch> <base>`, so `git push` cannot inherit the base branch's upstream and accidentally target the base.

If `mr` CLI is installed, CodeKitchen must set the base via `mr base set <ref> --no-fetch` after its own fetch, not by writing `mr-base` itself.

#### mr and mr-diff CLI integration

*not the regular mr CLI, the my-cli one*

Learn more: `/mnt/Data/Codes/utilities/`

If they are installed, `mr base` is set to correct base branch after branch is created. This allows `mr-diff` reports to be correct. `mr`/`mr-diff` are optional: when they are missing, merge-to-base is disabled and the rest of CodeKitchen works, preserving the self-contained-except-`git` requirement.

### Git, Branches, Benches, and Worktrees Ownership

#### Ownership

Git branches created for orders are managed by CodeKitchen. Even if order is already finished.
Benches are owned by CodeKitchen. Even if it is avaliable and no order is taking it.

User SHOULD NOT delete or checkout git branches managed by CodeKitchen without going through CodeKitchen UI.
User SHOULD NOT delete benches (worktree owned by CodeKitchen) in file system without going through CodeKitchen UI.
User SHOULD NOT operate avaliable or unused bench when it is not assigned to an order.

CodeKitchen MUST NOT take ownership of existing worktrees, branches outside CodeKitchen without user consent.
CodeKitchen MUST NOT operate on any branches, worktrees, folders except merging changes to the set branch user agreed on.

#### SHOULD NOT violation recovery

User delete branch used for a cooking order externally: CodeKitchen display a recovery UI for the order. User may recreate or abandon order on user's request.

User delete branch used for a finished order externally, the order can no longer be restored to planned or active state.

User delete bench used for a cooking order externally: CodeKitchen display a recovery UI for the order. User may recreate or abandon order on user's request.

User delete avaliable bench: CodeKitchen unregisters the bench from the system and do not use that bench further.

User operated and created working tree changes on an avaliable bench: CodeKitchen marks the bench as dirty and do not use the bench until it is free.

On a different worktree or benches, switching to any of non-finished orders' git branch is considered an error or undefined behavior.

Any other case not listed here exhibit an error or undefined behavior.

Error or undefined behavior is if it can be detected within reason without creating too much complication, prefer to error. Otherwise, it can be undefined behavior.

### Order transition

#### All checks must succed before transitioning

State Transition MUST NOT happen until all checks are verified and ownership is set.

#### Transition from any non-cooking states to any of cooking states

Ensuring that bench is actually avaliable and exists on disk and order's bench is successfully taken ownership and branch is setup before transitioning to active state, for instance. More details on ownership in other section above

#### Transition from cooking states to any of finished states

On the same bench, before transitioning to any of finished states, bench must contain the assigned git branch (rejects different checkout branch, working tree in middle of rebase or cherry-pick, for instance) and contains no uncommited work (`git status --porcelain --untracked-files=normal` empty).

Served and abandoned order assumes that branches and changes are releasable and is no longer in use. User should only serve or abandon if and only if their work is complete/abandoned and they no longer need the content in that branch. For example, changes are merged on GitLab/GitHub, or locally.

##### Transition from abandon state

Transition from abandoned state asks confirmation from user to discard working tree changes and any states on the worktree.

Reset working tree changes. Then, (unlikely but if there is really the case) if worktree is very broken that giving new branch in the future will not be possible, ask for additional confirmation to discard bench.

#### Transition from finished states to any non-finished states

Ensure that assigned branch still exists

#### other

do what makes sense if I didn't cover anything

### Worktree and storage location

By default, local configuration and database will be stored in `~/.codekitchen` folder and benches (the managed worktrees) will be created under `~/.codekitchen/benches`. Bench location can be overridden by user setting or configuration.

```
~/.codekitchen
- kitchens.db # provides the id
- kitchens/
  - [kitchen-id]/
    - kitchen.db
- benches/
  - [kitchen-id]/
    - bench1/
    - bench2/
    - bench3/
```

### Data and identity

Kitchens have separate database store and ids are scoped to each kitechen. Two different kitchens can have same order id and same bench id.

Order and bench ids are monotonically numbering. Do not reuse ids from finished orders or released worktrees. They come from a monotonic sequence (SQLite `AUTOINCREMENT` or an explicit counter), not from the current maximum row, which can be reused after deletion.

Each order records the base ref selected when it starts (`base_ref`) in the kitchen database. This is the source of truth for branch ancestry, cleanup protection, and later retargeting. The `mr-base` file is only a mirror for the `mr` CLI and may be missing (`mr` not installed) or stale (bench reused).

### AI agents compatibility

Chats should be implemented by ensuring it is suitable for many providers.
- ACP
- OpenCode v2 API

### Bench creation

Default warning bench count per kitchen: 15 benches.
Default maximum bench count per kitchen: 20 benches.

Each kitchen can configure a different default depending on their needs.

Benches are created on demand if a new order does not have a bench to work on unless it hits the limit. Warning is shown as an indicator on the "Benches" tab.

The limits are deliberately high. Work waiting for review, such as an open MR, stays Paused and keeps its bench, and better worktree management is expected to increase the number of benches in use rather than decrease it. The board keeps that manageable; the cap is a disk safety valve, not a productivity target. The warning is advisory; the maximum refuses to start another order. The limits count benches owned by CodeKitchen, not the user's other worktrees.

#### Bench initialization and reuse

The user provided script runs after a bench is initialized or reused. It must be idempotent and must work on both a new worktree and a reused one. Reused benches are expected to be fast, so prefer incremental installs (`npm install`) over clean installs (`npm ci`).

Bench hygiene belongs to the script. CodeKitchen cannot tell which ignored files are order-specific and which are reusable caches, so it never removes ignored files. A script that wants a clean slate can run `git clean -fdx`. These recommendations belong in the setup dialog.

A bench released by serve or abandon is expected to be clean, but that is a point-in-time check. If it is found dirty when it is next used, CodeKitchen marks it dirty and refuses to use it until the cause is resolved; it never resets based on the earlier check alone.

### Git operations page for order: view diff, stage, commit, push, and publish

A diff view to show user what files have been changed. User can stage and unstage sections, files. and make commits and push.

User can also publish MRs and PRs. Publishing does not transition the order; it stays cooking until the user marks it served or abandoned.

User in this page can merge to base branch and serve.
- Requires my `mr` and `mr-diff` CLI (check for `mr-diff` CLI existence to confirm it's my `mr` CLI and not the popular one)
- CodeKitchen delegates the merge to `mr` instead of reimplementing rebase and squash, so the behavior matches the CLI the user already uses. It runs `mr merge` from the order's bench with `--squash` and an explicit `-m` message. The explicit message is required because `mr` prompts for a squash message when stdin is a terminal, which CodeKitchen cannot host; pinning `--squash` keeps the result independent of the user's `merge.strategy`.
- `--no-fetch` is passed after CodeKitchen performs its own fetch when the base is remote. This keeps the offline behavior of Order Start.
- `--no-push` is passed so `mr`'s `merge.push=auto` does not push a protected remote base; pushing is an explicit user choice.
- CodeKitchen runs its own clean check (including untracked files) first. The base branch must have a local branch checked out in a clean, idle worktree (for a remote base such as `origin/main`, that is the local `main`). If not, disable the action and explain what is missing.
- The order's bench must be idle. CodeKitchen refuses to start a merge while a chat session is working, because the session can write during the rebase.
- The order stays cooking until the merge succeeds. A failed merge never marks it served; the user resolves the conflict while the order is still active.
- If there are errors (likely conflict), stop and show the command's output verbatim; never auto-reset either worktree. A rebase conflict is resolved in the order's bench; a squash conflict is resolved in the base worktree, using the recovery commands `mr` prints.
- Known edge case: the squash can conflict in the base worktree even after the rebase in the order's bench succeeded; treat both as the same "stop and show recovery steps" flow.
- On success, `mr merge` resets the order branch to the base; the original commits are squashed into the base, so the served branch has no unique commits. The branch stays owned by CodeKitchen and is not deleted by the merge; removal is an explicit Logbook action.

Whenever there are no changes locally, there is also a "Mark as served" option - usually used when PRs or MRs are merged. Optionally, a "[trash] Abandon order" is also here.

Design: TBD, out of scope through v0.2. v0.3 adds git operations and diff view; until then, users
can review code, push, and open PR/MR manually in their editor or terminal.

### Scheduled cleanup prompt

Every 7 days, the system will ask for cleaning up if the bench count or stale branch count is deemed too high. User can snooze the prompt or start cleaning up process.

Cleanup process will advise
- Prune unused bench down to the count warning
- Delete stale branches: branches of finished orders that are not checked out in any worktree, are not the recorded `base_ref` of any unfinished order, and are not referenced by any worktree's `mr base`

Staleness uses the order's finished state rather than checking whether the branch was merged: CodeKitchen trusts serve and abandon (see Out of scope). Cleanup is advisory; CodeKitchen deletes a branch only on explicit confirmation.

### Only one instance of CodeKitchen open

Resolve the opened folder with `git rev-parse --git-common-dir` (realpath), so a subfolder, a symlink, or an existing worktree maps to the same kitchen. Then enforce one active instance per kitchen (lock file or focus-existing-window). Otherwise two windows each "own" the same benches, both write the DB, and the ownership model is fiction. Cheap now, painful later.

### Far future vision

User-provided OpenAI-compatible API key and CodeKitchen owned agent loop.

If waiting order depends on exactly 1 order, and that order is in cooking state, system show confirm dialog stating that it will use the base branch of the cooking order and show its name.
- Idea: use my `mr` CLI semantics for `mr merge`, `mr rebase --onto <new base branch>`, etc.
- Blocked by the fact that having to rebase MR after the cooking order is merged or served. And needing to know new base branch. Confusing UX
- Workaround: create with explicit base branch and manage themselves.

Remote Kitchen - operations are done on the server side.

Note that the spec today focuses more on local and will have a lot of that wording. This does not need to be designed for today apart from ensuring that implementation can be swapped easily (interface and implementation, async, clear separation of concerns).

### Out of scope

These are intentionally out of scope.

- Releasing or deleting a bench that has a working order assigned to from CodeKitchen UI - Working order is still working and we cannot throw that away. Especially if it has uncommitted changes. User should decide to abandon or serve the order first, then a bench can be deleted.
- Paused order not getting cleaned up automatically - same as above reasoning. If it has work pending, we should not delete it.
- Paused order causing bench starvation - Paused orders are still in order board so it will remain visible until it's completed, therefore it is not hard to miss paused orders that are taking up benches.
- Restricting to only one session running per order - one session could be doing the writes and others are readonly and it would work fine in most case. We assume that user understands implication of running two sessions in the same benches - they shouldn't if it's a write, as I imagine it's a problem with Cursor agent window too, not just CodeKitchen quirks.
- Served and abandoned order assumes that branches and changes are releasable and is no longer in use. CodeKitchen will not check if the branches are merged or not yet. - If user mark something as done or cancelled, we listen to them is the easiest solution. Start checking are hard to implement and also block the user and makes they feel like they aren't trusted by the status that they provide. Serving and Abandoning are their signals to say that they are done with the work.

## Architechture

A few most important things

1. While this is a single C# app. Separate responsbility clearly like how web apps are built: FE <-> BE <-> IO / Storage / External System
  - FE: only store necessary in memory states
  - BE: Business logic and connection only. Does not store any states in memory (states go to DB). Caches may be acceptable when required. BE should be stateless per request.
  - DB / IO / Storage / External system
  - Preferably, create 1 C# library project for BE, 1 C# project per other connectors (Storage API / Git APIs) or use library (SQLite or something)
2. Interfaces and implementation: See far future and AI agents compatibility section. Maybe one day we will have multiple implementations
3. Everything async: Remote stuff means network means slow means should be async rather than blocking UI
4. Tests: BE / IO / Storage / External system should have tests. Mock as necessary. Integration tests are good for communication with database and ensure queries are correct.
5. Note that the app must be self contained and we don't ask user to install any additional software except `git`. In the way that if I go and `git clone` and `dotnet run` on the other machine with .NET 11 SDK and `git` installed, it should work without additional software installation.

### State and recovery

BE is stateless per request; durable state lives in SQLite. Two things need to be persisted beyond the entities themselves:

- Bench state: available, preparing, ready, occupied, dirty.
- An operation record for anything long-running (bench activation, setup script, merge): written before work starts, with its log tail and outcome.

On kitchen open, operations still marked running are reported as interrupted and reconciled against `git worktree list --porcelain` and branch existence. Activation is idempotent and resumable: a failure leaves the order Planned and the bench repairable, never a half-active order. Git mutations run as serialized, non-cancellable operations; cancellation is not exposed for them.

Checks are point-in-time, not continuous invariants: a failed check is a normal error, and any destructive reset re-checks immediately before acting and asks for confirmation. This is what keeps the database and the filesystem from drifting.

My own preference that I'll force onto this project:
- use Uno Platform
- use QuickMarkup (see UnoVibe for how they are used). It gives Vue/Reactive style working directly in C#

You may pick:
- Database library. I suggest SQLite since it's probably easy given self contained requirement.

## v0: Task and worktree manager

Start with being order and bench manager.

v0 is local-only: CodeKitchen manages orders and benches, while commit, push, PR/MR, and review happen in the user's editor or terminal.

Out of scope of v0:
- "Far future vision" does not apply (except architechture should be properly designed with interface and stuff I recommend earlier)
- AI and Chat features
- Pausing
- Restoring finished orders
- No order description
- Order dependencies (must be done before)
- SHOULD NOT violation recovery - all cases can be "Error or undefined behavior"
- GitLab/GitHub integration - do not open PR/MR
- Git diff view and management and pushing code
- Scheduled cleanup prompt
- `mr`/`mr-diff` integration

```
Order Board # All waiting and cooking orders, create new order in this page
---
# active orders
#012 Authentication
#015 Navigation
#016 Dark mode
---
Logbook # Finished orders
---
Benches # Manage benches
```

```
┌──────────────────────────────────────────────┐
│ #012 ● Active • Bench 01                   │
│ Implement user authentication                │
│                                              │
│ ⎇ codekitchen/012-implement-user-authentication │
│                                              │
│ [Bench Commands]         [Mark as served][v] │
└──────────────────────────────────────────────┘
```

Before git review changes are implemented: the button dropdown option only have "[trash] Abandon" option.

```
#012 ● Active • Bench 01

# Implement user authentication

Implementing Branch: codekitchen/012-implement-user-authentication
```

```
┌──────────────────────────────────────────────┐
│ Kitchen Benches                               │
├──────────────────────────────────────────────┤
│ Bench 01    Occupied    Order #012           ⋮ │
│ Bench 02    Occupied    Order #015           ⋮ │
│ Bench 03    Available                        ⋮ │
│ Bench 04    Available                        ⋮ │
│ [Remove all unused benches]                    │
└──────────────────────────────────────────────┘
```

## v0.1

This stage implements Chat interfaces and Chat Session features.

Chat sessions and chat UI for each order

v0.1 scope: ACP only but make sure to design interface that make it possible to provide OpenCode implementation.

## v0.2

Filling in missing features
- Order descriptions
- Order dependencies
- Pause/resume order
- Recall and Logbook management

## v0.3

[To be planned in more detail]

This stage implements Git operation and diff view.

## v0.4+

The reset of the spec is TBD
