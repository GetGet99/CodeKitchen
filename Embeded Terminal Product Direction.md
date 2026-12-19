# Embeded Terminal Product Direction

## Problem

I have a problem with CodeKitchen today that OpenCode ACP has not really been doing well - it's
missing model selector, even though real OpenCode can do it, and many functionalities are quite
degraded.

OpenCode v2 API integration is also quite far away. Git and Code Review also needs another window to do.

## Idea

So, I got an idea... to basically embed a terminal into CodeKitchen. This will also make it more
flexible. Git functionalties? open a terminal and use git, or lazygit.

So, I went and made /mnt/Data/Codes/UnoTerminal/ that basically provide a terminal that is good enough for me to use OpenCode.

And now, that's done and here we are...

## Integration

So, I still want to keep the boundaries clear because maybe far future remote Kitchen will happen. Same FE <-> BE <-> IO/OS integration

UnoTerminal project is basically a good FE. With leaving a lot of rooms to connect the plug.

## Design

### UI

A very rough design, but maybe in the Kitchen details page, we could have redesign the UI.

Instead of order details page, suggestion is a tabbed UI

```
| [Back icon] | [Order icon] | [Terminal 1] | [Terminal 2] | [Chat Session 1] | [+ (split button)]                |
| --------------------------------------------------------------------------------------------------------------- |
The Content, on Order icon selected, it will show order detail. Other tabs show thier content or their existing sessions not already opened.
```

Back icon navigates back to order board.

The `+` button: Click to create terminal, and split button dropdown shows all possible ACP chat kinds.

For orders without bench assigned, terminals and chat sessions MUST NOT be avaliable and UI should not offer to create them.

### Lifecycle

Closing a terminal tab kills and awaits that process. Otherwise, running terminals remain until the
operation that makes their bench available for reuse, such as serving or abandoning the order. Those
operations stop and await remaining terminals before bench checks to prevent processes from
affecting working-tree checks.

Before serving or abandoning an order with an assigned bench, ask for confirmation that its
remaining terminal processes will be killed.

When CodeKitchen window is closing, if there are any shell process remaining for that Kitchen, that
should ask user for confirmation that the process will be killed. Terminal, its history, and its
running processes are NOT restored after app restart.

Tabs are frontend state and are not restored after app restart. The `+` menu lists existing sessions
for the current order, and terminal entries show whether their process is running or exited.
Closing a terminal tab stops its process; reopening that exited session does not start a new process.

New Terminal is created with the working directory to be on the bench's working directory.

### Ownership

Integrated terminals and ACP Chats are provided as convenience to instead of user doing operation
themselves on the other appplication in the bench folder, they can do directly in teh app.

Commands run by user or agent in integrated terminal should be considered user direct operation and
is not treated as operation done from CodeKitchen in the ownership of commands run. In other words,
harmful commands from user or agent to the bench or computer is not treated as CodeKitchen's fault.

Any commands or chat agents run in the CodeKitchen UI, in respect to security, is entirely dependent
on the command user runs. CodeKitchen is not responsible to prevent harmful commands or harmful
behaviors from user and is treated as out of scope user actions.

Far future design where remote agents are a thing: CodeKitchen is not responsible for guarding any
user activities and remote setup should do permission constraint on their side consider that agents
and users are able to do anything that permission allows.

Each terminal and ACP chats are separate entity. User and agents SHOULD NOT do operations that
interfere with other chat ACP session. CodeKitchen is not responsible for enforcing
non-interference.

## Remarks

Problem and Idea section are provided for informational purpose only. Using terminal to use git,
lazygit, or OpenCode are not substitude to any planned features. They are still considered as
planned features and terminal is not a replacement of those planned features, even if they are
about git or opencode.
