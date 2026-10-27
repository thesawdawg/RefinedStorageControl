# M0 focused reliability checks

October 26, 2026. Routing-settings hardening is built; these native runtime checks
remain pending. M0 also retains the broader A01-A15, disconnect/replay, six-player
contention and three-player benchmark gates in ROADMAP.md. This focused guide
does not close those gates.

## Setup

1. Close the game and build/install with `pwsh ./Tools/Build.ps1 -Install`.
   Update every peer together and restart with EAC off. Use a backed-up test world.
2. Place a controller, terminal, interface beside a player-placed chest, and drive
   cabinet. Connect the devices using the world's current connection mode.
3. Use an independent second player for co-op. Prepare one disk owned by each
   player and put both in the cabinet. Give the second player native build access
   to the device locations using the game's normal claim/alliance rules.
4. Record initial priorities, filter contents and saved device names. Interface
   settings open with E; cabinet settings open from its Settings button.

## Settings authority

1. As an authorized builder, change an interface priority/filter. Reopen and check
   it saved and the device name remained unchanged. Repeat on host and client.
2. At a cabinet containing both owners' disks, try changing priority/filter as
   the second player without Configure on the first player's disk. Expect a
   Configure rejection, no private settings, and no persisted change. Confirm
   from the authorized owner's view.
3. Grant Configure on every installed disk and retry. Expect settings to save.
   Deposit/Withdraw/Craft without Configure must still fail. Test all six slots,
   with the only denied disk in slot six.
4. Leave the settings window open, revoke Configure from another player, then
   attempt another edit. Expect rejection and cleared settings on the rejected
   client response. Confirm actual settings remain unchanged. Restore Configure
   and reopen to confirm authorized editing resumes.
5. Remove native build access using claim/alliance rules while a window is open.
   Attempt another edit. Expect a build-permission rejection even with Configure
   on every disk. Test an empty cabinet too: emptiness does not bypass claims.
6. Disconnect the device or turn off advanced-controller power while retaining
   permissions. Metadata settings should remain editable. Restore connectivity
   and verify routing uses the new values.
7. Walk beyond eight blocks with settings open and attempt an edit. Expect a
   reach rejection. Remove the block while another player has settings open and
   retry; no settings should be created for the missing block.
8. Save/restart and confirm only authorized edits persisted and labels survived.

## Optional console parity

For players already permitted to run RSC console commands, repeat the same grant
and revocation cases using F1 (replace coordinates and item names):

```text
rsc net config x y z
rsc net priority x y z 25
rsc net filter x y z allow resourceWood
```

Console coordinate targeting is retained; it does not bypass current build or
disk Configure checks. This is not an admin override. Console acceptance is
separate from the no-console UI flow above.

Record host and actual remote results separately. The automated ACL tests do not
prove native claim behavior, save/reload, packet transport safety or conservation
across a disconnect. In-flight client-stack loss/replay remains a known open M0
issue and must be resolved before M2 restock mutations.

## Terminal request/reply checks

Update every peer and restart: terminal Store/Take/Give schemas now carry a
session epoch and 64-bit request id. No save format change. These checks require
an actual independent client; running the pure tests is protocol evidence only.

1. Record exact totals of one common material across client backpack and network
   providers. Deposit a stack, withdraw one, then withdraw a stack. Quantities
   and Result totals must match; the combined total must not change.
2. Rapidly click withdraw and Store All while a withdrawal is waiting. Only the
   single pending exchange should proceed. Repeat with nearly full/full bags,
   native in-use providers, filters, denied permissions and advanced power loss.
3. Use a simple controller and several stacks to trigger budget waits. Each
   refusal must return the entire unaccepted stack; after the delay a new request
   id is used. Move/lock the returned stack or close the terminal during a wait:
   the existing source validation must cancel that retry without consuming it.
4. Close/reopen the terminal while a deposit or take reply is pending. Items
   still arrive once, including legitimate overflow drops when the bag fills.
   The old action's Result must not overwrite the newly opened terminal's status.
5. Inspect host/client logs after these runs. Client `terminal request` and host
   `terminal-receipt` lines share `epoch/id` and describe request/accepted/return
   counts. A host receipt proves its outcome, not client insertion or persistence.

Actual packet replay tests require a developer-controlled fault-injection build
or debugger. They are still pending; repeated clicking sends distinct requests
and is NOT a replay test. In that environment:

- Deliver the same Store package twice before/after later requests. Storage must
  mutate once and the duplicate must never enter routing or spend budget again.
- Repeat Take and replay its Give response. Network extraction and client
  insertion/drop must each happen once, even after closing/reopening the window.
- Send stale epoch/id, changed key, changed original requested quantity, wrong
  returned/accepted sums or a partial-acceptance budget refusal. No inventory
  insertion or new retry is permitted for an invalid reply. Pending state remains
  unresolved rather than attempting a speculative refund.
- Pause availability of the local player without shutting down the session and
  deliver a valid reply twice. Resume the player: only one validated delivery
  should occur. This in-memory deferral does not survive world/session reset.

On a disposable backed-up world, capture disconnect timing before host processing,
after host commit/before delivery, and after client delivery/before native save.
Keep both logs and pre/post player/world files. Disconnect/restart recovery is
STILL OPEN: the code logs unresolved request ids but does not automatically refund
or replay uncertain inventory. Do not mark those cases passed based on the new
guards. Cabinet disk requests/returns also remain outside this terminal protocol.
