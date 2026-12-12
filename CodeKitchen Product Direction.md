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

1 order is worked on 1 git branch with working directory on a worktree. A worktree managed by CodeKitchen is a "bench". Bench is created on demand if one is not avaliable. Setup script runs before bench is ready for use (both new and reused bench).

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

An order can be paused. Paused item still occupy the bench and cannot be released.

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
- Default branch
- Worktree preparation script
- TODO: once i have more ideas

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
#### Order Board
```
[Order] [Order] [Order]
[Order] [Order] [Order]
[Order] [Order]
[Button: new order button] # always align left
```
Order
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
│  ● Initial implementation                    │
│  [spinner] Fix token refresh                 │
│  [spinner] Investigate session expiry        │
│                                              │
│ [Bench Commands]                  [Serve][v] │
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
- Serve is the default option (meaning: mark as done). Other options on the split button are
  - Merge to `<branch name>` and Serve
  - GitHub: Open PR
  - GitLab: Open MR
  - [trash] Abandon

Unlike "Serve"/"Merge to `<branch name>`","[trash] Abandon," Open PR and Open MR do not transition state.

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
- ProgressRing spinning: at least one session is working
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

#### Chat Page

TODO Design: similar to UnoVibe FE.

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

On the same bench, before transitioning to any of finished states, bench must contain the assigned git branch (rejects different checkout branch, working tree in middle of rebase or cherry-pick, for instance) and contains no uncommited work.

##### Transition from abandon state

Transition from abandoned state may ask for confirmation from user to discard working tree changes and any states on the worktree.

Reset working tree changes. Then, (unlikely but if there is really the case) if worktree is very broken that giving new branch in the future will not be possible, ask for additional confirmation to discard bench.

#### Transition from finished states to any non-finished states

Ensure that assigned branch still exists

#### other

do what makes sense if I didn't cover anything

### Worktree and storage location

By default, local configuration and database will be stored in `~/.codekitchen` folder and worktrees will be created under `~/.codekitchen/worktrees`. Worktree location can be overridden by user setting or configuration.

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

Order and bench ids are monotonically numbering. Do not reuse ids from finished orders or released worktrees.

### AI agents compatibility

Chats should be implemented by ensuring it is suitable for many providers.
- ACP
- OpenCode v2 API
- User-provided OpenAI-compatible API key

### Far future vision

Remote Kitchen - operations are done on the server side.

## Architechture

A few most important things

1. While this is a single C# app. Separate responsbility clearly like how web apps are built: FE <-> BE <-> IO / Storage / External System
  - FE: only store necessary in memory states
  - BE: Business logic and connection only. Does not store any states. Caches may be acceptable when required
  - IO / Storage / External system
  - Preferably, create 1 C# library project for BE, 1 C# project per other connectors (Storage API / Git APIs) or use library (SQLite or something)
2. Interfaces and implementation: See far future and AI agents compatibility section. Maybe one day we will have multiple implementations
3. Everything async: Remote stuff means network means slow means should be async rather than blocking UI
4. Tests: BE / IO / Storage / External system should have tests. Mock as necessary. Integration tests are good for communication with database and ensure queries are correct.
5. Note that the app must be self contained and we don't ask user to install any additional software except `git`. In the way that if I go and `git clone` and `dotnet run` on the other machine with .NET 11 SDK and `git` installed, it should work without additional software installation.

My own preference that I'll force onto this project:
- use Uno Platform
- use QuickMarkup (see UnoVibe for how they are used). It gives Vue/Reactive style working directly in C#

You may pick:
- Database library. I suggest SQLite since it's probably easy given self contained requirement.

## v0: Task and worktree manager

Start with being order and bench manager.

Out of scope of v0:
- AI and Chat features
- Pausing
- Restoring finished orders
- SHOULD NOT violation recovery - all cases can be "Error or undefined behavior"
- GitLab/GitHub integration - do not open PR/MR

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
│ We would like to support authentication with password... │
│                                              │
│ [Bench Commands]                  [Serve][v] │
└──────────────────────────────────────────────┘
```

```
#012 ● Active • Bench 01

# Implement user authentication

Description
> We would like to support authentication with password.
> 
> Need to make it secure and make sure to refresh token.
> Timeout is after 6 hours.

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

## v1

[To be planned in more detail]

v1 scope: ACP only but make sure to design interface that make it possible to provide OpenCode implementation or User-provided OpenAI-compatible API key later.

