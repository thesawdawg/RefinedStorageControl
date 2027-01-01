Refined Storage Control - 7 Days to Die 3.5.0 b16
=================================================

A wired storage network: reach every connected container and storage disk
from one terminal, and craft at connected workbenches, forges and campfires.

CONNECTING STORAGE BLOCKS
- Join the blocks to a storage controller with the wire tool, in any order. Blocks
  that only touch are not connected. An interface still must touch the storage or station.
- Any storage block passes the connection on. A wire reaches 15 blocks and a block
  feeds up to 9 others. Use a Storage Relay for long runs and extra branches.
- Storage wires are violet and show while you hold the wire tool. The flow stops
  when the network has no power.
- Normal power goes to the advanced controller, which supplies all blocks wired to it.

WORLDS THAT USE STORAGE CONDUIT
- They keep working. To switch, back up the whole save. The host then holds E on a
  storage controller and picks "Replace conduits with wires". A window shows what will
  happen before you confirm.
- The wires are made for you, and your items stay where they are. A block that is too
  far away is listed and needs a relay.
- At a base that was not loaded, do the same at its controller afterwards.
- Old conduits do nothing after the switch. Something may rest on them, so check
  before you pick them up. Conduit can no longer be crafted.
- There is no way back except your backup. Every player needs this version.

INSTALL
- Start the game without EasyAntiCheat (EAC must be off).
- Copy this RefinedStorageControl folder into <7 Days To Die>/Mods/.
- In co-op, the host and every player need the same version.
- New worlds are recommended.

DRONE DOCK
- Sends supplies to another dock by drone, even when nobody is there.
- Receiving: give the dock power and put a storage box beside it, or connect it
  to a storage network. In its window, open Setup and accept the sending dock.
- Sending: connect the dock to a powered advanced storage controller. Load the
  courier bay, pick a destination and press Launch. Each flight burns gas cans
  from your storage; longer flights need more.
- Storage disks cannot be sent.
- If a dock is destroyed, use Recover cargo at another dock you own.
- Your docks, and docks you were given access to, are in the Waypoints list of
  your map under the name set in Setup. Track one there to see it on the compass.

BEACON-PAD
- Calls a drone to wherever you place it. The pad needs no power or land claim.
- Press E, pick a dock under "Call from", click the items you want and press
  Call drone. You can use your own docks and docks you were given access to.
- The drone puts your order in the pad's box and waits up to 10 minutes. When it
  leaves, it takes everything in the box home. Lock a slot to keep it there.
- The dock's storage pays the gas for both ways before the drone leaves.
- Hold E to pick the pad up. It must be empty, with no drone on it or on its way.
- The pad is locked to whoever placed it until they share it.

POWER ALERTER
- Place it right against a generator, battery bank or solar bank. Its light is green
  while all is well, yellow when fuel or charge runs low and blinking red when it is
  about to run out. It works without a wire and when your base has no power.
- Wire it to a storage network, and the power page of a Storage Monitor shows each
  source with its fuel or charge, its output and the time left. Monitors warn you too.
- The traps page lists every turret, blade trap, dart trap and electric fence post on the
  wires of these sources, through relays and switches: health, ammo, power and where it is.
  Monitors warn when one is damaged, low on ammo or without power. A trap that you
  switched off yourself is no alarm.
- Press E to choose when it warns. Hold E and open Inspect to give it a name.

POWER PANEL
- Hang it on a wall and wire it to a storage network. It turns everything on and off that
  hangs on the wires of your Power Alerters' sources: traps, lights, doors, switches and
  the sources themselves.
- Put devices in groups, such as Yard lights. A group turns on and off with one button, or
  by itself at dusk and dawn.
- What feeds the storage network itself is marked. Groups never turn it off, and its own
  button asks twice: without it, the panel could not turn it on again.
- It also lights and puts out the fire of every forge, campfire and chemistry station that
  touches a storage interface. Smelting: off keeps raw material in a forge as it is.
  Auto-off puts the fire out when nothing is left to do.
- If the panel is removed or destroyed, the traps and doors that it turned off get their
  power back.

MACHINES ON THE MONITOR
- Put a storage interface against a forge, campfire, chemistry station, dew collector,
  apiary or chicken coop. The machines page of a Storage Monitor shows its fuel, what it
  is making, the molten metal in a forge, and how much a collector has ready.
- Monitors warn when a burning machine has less than 10 minutes of fuel, when an order
  stands still, and when a collector is full.

SETTINGS
- Settings.xml in this folder: transfer rates, disk survival chance,
  crafting countdown, and more. Each entry explains its range. Restart the
  game after changing it. In co-op the host's file decides.
- F1 console: "rsc settings" shows the values in use.

YOUR DATA
- Saved next to the world: <save folder>/RefinedStorageControl/
  (connections.dat, disks.dat, nodes.dat, jobs.dat, logistics.dat, journal.log). Back up the whole save
  folder with the game closed.
- "rsc disk export <id|all>" writes a readable list of a disk's contents.
- "rsc journal" shows recent transfers, disk and crafting events.

UPDATE
- Back up the whole save first. A world saved with this version must not be
  opened with an older version again.
- Keep a copy of Settings.xml if you changed it, replace this folder, then
  put your Settings.xml back.

UNINSTALL
- Everything stored on DISKS or held by DRONE DOCKS IS LOST when the mod is removed. Move items
  into ordinary containers first, then delete this folder.

Requires the game's own Mods/0_TFP_Harmony folder. If it is missing, verify the game
files in Steam to restore it.

Device inspection and names (experimental M1 increment)
E on a controller or relay opens Inspect. Hold E on a terminal,
interface or cabinet and select Inspect. Use Refresh status after changing power
or connections. Rename requires native build/claim permission; a cabinet also
requires Configure on every installed disk. Default name clears the label.
Names save with the world and clear when the device is removed or destroyed.
The node save format upgrades to v2; back up the whole save before downgrading.

Storage Monitor
Wire it to a storage network like any other storage block. E shows the next
page. Hold E and open Settings to pick one: storage, top items, changes, low
stock, alerts, pinned items, drones, crafting or camera. Low stock uses your
Keep stock targets. A warning sign blinks on every page while something needs attention.
Each player sees only the storage that they may open.
Pinned items: choose them in Settings, up to 16 per monitor.
Large screen: hang monitors side by side in a rectangle, up to 3x3, open Settings on one
and press JOIN. One wire to any of them is enough.

Surveillance Camera
Wire it to the same network as a monitor and choose the camera page there. Press
E on the camera to aim it with the mouse. Settings on the monitor picks the
camera or shows all of them in turn. Give a camera a name with hold E, Inspect.
If it is too far away to be loaded, you see the last picture and its age.
Pictures cost some frame rate: see CameraPicturesPerSecond in Settings.xml.

TERMINAL CLICKS
- Click an item to move a whole stack, right-click to move one, and hold Shift while
  right-clicking to move half. This works in both directions.

Terminal Network tab (experimental M1)
Use Network -> Devices, Providers or Disconnected. Refresh status after changing
power, connections or permissions. Hold an item before opening/refreshing to probe
its deposit filter and room. Counts are withdrawable variants/items, not slots.
Restricted, in-use and unavailable providers hide their contents. Deposit filters
do not prevent permitted withdrawals. Pages show six rows; disconnected history
is public device type/position only and clears when the terminal closes.

M1 container aliases and transfer receipts
At an interface: hold E -> Inspect -> Container aliases. Select a connected
container with the arrows, then Rename or Default name. Editing requires native
storage access and build permission; close native container windows first. This
changes only the RSC label. Locked containers hide aliases from denied players.
Aliases persist in aliases.dat and clear on native removal/replacement.

Deposits/bulk actions show one final accepted/unmoved summary. Hover the status
or use Result for destination quantities and mixed reasons. Withdrawals show
source quantities and backpack destination, including limited capacity. Wait for
an active deposit before another inventory action. Changed queued slots stay
untouched. Closing cancels pending work, while committed transfers remain done.
All peers need this updated DLL/XML; these receipts do not fix the known
in-flight disconnect loss path. M1 runtime and M0 co-op checks remain open.

Terminal transfer reliability: Store/Take exchanges are serialized and replies
are matched to session/request identities and exact item quantities before
backpack delivery. Install the same current mod on all peers and restart after
updating. A disconnect during an in-flight transfer still requires manual
reconciliation; do not assume automatic recovery. Cabinet mutations now share
request replay protection and use a single correlated result with any returned
disk. Selected disk identities protect against stale slot actions. Update/restart
all peers together. Preserve host/client logs if an in-flight disconnect occurs.

Transfer recovery evidence: the host appends remote request intents/outcomes to
<save>/RefinedStorageControl/transfers.dat and flushes them before mutation/reply.
Clients pause new uploads when host recovery storage is unavailable. This is NOT
automatic item recovery: disconnected transfers can remain uncertain. Back up the
whole save including transfers.dat; do not delete/rotate or restore it alone.
If only its size cap is reached, preserve it, increase RecoveryFileMb in Settings.xml
and restart. Corrupt/incomplete logs require whole-save recovery/reconciliation.
Host-local F1: rsc recovery prints recent read-only evidence, never replays items.

Clients now keep durable request/backpack/reply/application observations under
<user game data>/RefinedStorageControl/recovery/, scoped per world/player. Include
this folder from EACH client when backing up or migrating machines. Local F1:
rscrecovery shows that machine's evidence; it never restores items. Interrupted
sessions remain recorded and display a notice. ClientRecoveryFileMb is a separate
local cap (64 MB default; 8-1024). Preserve files; increase the cap and reconnect
if full. IO failures pause uploads. Applied observations do not prove native saves
or overflow drops persisted; automatic disconnect recovery is still incomplete.

No-console triage: open a terminal or drive cabinet and click Recovery in its
header. Page through host/client phase comparisons and Refresh manually. Only
your request identities are sent; backpack snapshots stay local. Missing evidence
or matching completion observations do not establish item ownership/native save
persistence. The screen cannot restore, replay, erase or acknowledge anything.
Update/restart all peers together for the new read-only comparison packages.

October 28 spawn compatibility fix: new unmapped RSC disk ids allocate after native
items/modifiers, preserving returning players' saved modifier identities. Recorded
native/RSC mappings are unchanged. Update/restart both peers and retry on a complete
save backup; character deletion/reset is not required to test this fix. Check host
logs for "[RSC] Item ID compatibility". Already-pinned conflicts/removed third-party
content need separate investigation; do not erase mapping/player files.

Recovery: Check player save compares a completed remote transfer's backpack
snapshot against the host's primary native player save. It requests a normal
CURRENT player snapshot and does not restore items. A match is historical, not
proof of provider/drop persistence or permission to refund. Preserve new host
RefinedStorageControl/player-checkpoints.dat with the whole save. Updated peers
are required together because the Recovery comparison reply schema changed.

Recovery -> Resume terminal reply supports a narrow lost-reply case after client
reconnect while the host world keeps running. It needs exact source evidence and
an unchanged backpack; it delivers the retained original reply once and never
repeats storage routing. Host restart, changed/rolled-back bags, uncertain delivery
and cabinet disks are not recovered. Preserve logs; no speculative refunds.
Both peers need this build's new resume package types. Native tests are deferred
to the next combined milestone run at the owner's request.

Recovery -> Resume reply now also handles original cabinet Insert/Remove replies
while the host stays running. Exact bag/disk/custody checks prevent repeating
exchanges or returning moved/destroyed disks. Cached replies contain no cabinet
owner/allowlist/stock view; current cabinet access is requeried. Host-restart and
uncertain-delivery recovery remain unsupported. Both peers must update/restart.

Cabinet restart recovery now retains original disk exchange replies plus a saved
disk-state checkpoint in RefinedStorageControl/cabinet-outbox.dat. Resume requires
an exact matching provider snapshot, valid disk custody and matching original
join/backpack evidence. Each recovered grant is durably retired before sending
and cannot be issued twice after restart. Preserve this file with the whole save;
never restore it alone or delete it to clear a pause. Limit: 256 retained requests
and an independent RecoveryFileMb cap, with no history deletion/compaction yet.
All resumes also match the first native join backpack, preventing restored-source
items moved elsewhere from becoming a second delivery. Both peers need the new
resume/comparison schemas. Native acceptance is deferred to the combined test run.
Physical/mixed terminal restart recovery and uncertain/lost recovered grants
remain unsupported; no speculative refunds or provider rewrites are performed.


Terminal recovery diagnostics now report retained live provider fingerprint counts.
These are observations, not proof that vanilla saved a container. Physical/mixed
terminal restart delivery remains unavailable. All co-op peers must update/restart
for the extended Recovery comparison response. Native checks are queued for the
combined milestone.


Recovery -> Check providers manually checks captured digital provider state in
primary disks.dat. Refresh shows historical results; unsaved/changed state stays
uncertain. This action does not force a save. Physical/uncaptured providers and
terminal restart delivery remain unverified. Preserve provider-checkpoints.dat
with the whole host save. Update/restart all co-op peers for this build.


Check providers also reads primary region chunk envelopes for captured physical
providers, recording historical hashes in physical-chunks.dat. This does not
verify container contents or enable terminal restart delivery. No world/tile
entity is loaded and no provider is saved or rewritten by this action. Preserve
physical-chunks.dat with the whole save. Update/restart all co-op peers together.


Check providers can now compare supported physical storage contents with captured
post-transfer and current live state. Coverage is restricted to inspected modern
composite-only/entity-free chunks without grid preferences. Other layouts remain
unverified. Historical matches do not authorize terminal restart delivery. Existing
envelope-only history is preserved rather than upgraded. Update all co-op peers.


Physical readback now supports saved inventory preferences in the inspected modern
grid format. Preference copies are bookkeeping and never add terminal stock.
Entity-bearing/non-composite chunks remain unverified. Existing recovery history
and terminal restart restrictions are unchanged. Native testing is still queued.


Physical save checks now support ordinary saved powered blocks and power sources
sharing a chunk with storage, without loading/restoring power state or counting
fuel/battery slots as stock. Other unsupported tile types/entities remain
unverified. Terminal restart recovery remains unavailable; native tests queued.


Physical save checks also support inspected trap, trigger and native light
neighbors without activating devices or treating their ammo/settings as storage.
Serialized entities and other unsupported layouts remain unverified. New work
adds no terminal restart delivery; in-game testing remains queued.


RECOVERY MAINTENANCE AND LIMITS
- Recovery -> Maintain logs compacts valid local evidence; the host maintains
  host recovery files. Finish pending inventory operations first.
- It preserves replay identities, original recent phases and grant tombstones.
  Previous .precompact files are forensic evidence, never automatic backups.
  Preserve an interrupted .compact.tmp together with the primary; do not delete
  or restore individual recovery files to bypass an error.
- Resume reply can use proven saved terminal/cabinet responses. Terminal saved
  recovery needs matching provider state at startup; unloaded, changed or
  unsupported providers stay unproven. Later matching item counts do not qualify.
- A lost recovered response retries on the same connection only. Another
  disconnect, uncertain application or a retired grant cannot receive a refund.
- New world file: terminal-outbox.dat. Native fault/co-op/performance acceptance
  is still pending. Keep whole-save backups and client recovery evidence.

LOADOUT EDITOR (M2 IN PROGRESS)
- Open a terminal and choose Loadouts in the header. Create, rename, copy or
  delete personal profiles; select a supply from Network stock or Backpack.
- Set the desired total in Target, then Save target / Add supply. Select a line
  to edit; target zero or Remove selected line removes it. # codes distinguish
  exact item states. Preview counts use backpack only and do not reserve stock.
- Profiles are private per player/world. Limits default to 20 profiles/40 lines
  in host Settings.xml; lower limits preserve existing data.
- Capture backpack opens an editable supply draft. Review targets, remove rows,
  name it and Save as new loadout, or Discard. Existing profiles stay unchanged.
- Editor/capture actions change
  profile metadata only; they never move items or auto-craft.
- Every co-op peer must update for the new packages. Native UI/co-op/fault and
  performance acceptance remains pending; M0 testing is deferred by the owner.

HOST AND CO-OP RESTOCK
- Host and remote clients: Terminal -> Loadouts -> select a saved profile -> Restock backpack.
  Only shortages enter the backpack. Cancel restock or close to stop future batches.
  Per-line got counts/states and the total delivered remain visible afterward.
- Remote restock is now implemented alongside profile editing/capture.
  All native acceptance testing for this slice remains pending.

RETAINED CO-OP TAKES
- If a Take reply no longer fits, it waits instead of dropping overflow. Free
  backpack room; the held reply completes even after closing the terminal.
- New transfers remain blocked until it completes. Preserve recovery evidence
  on uncertainty/disconnect; this adds no automatic crash refund/replay.
- Store/disk return behavior is unchanged. See M2 completion notes below.

M2 LOADOUTS - IMPLEMENTATION COMPLETE
- Host and remote clients: Terminal -> Loadouts -> select a saved profile ->
  Restock backpack. Cancel restock or close to stop future batches. Exact supplied
  variants top up the backpack only; no auto-craft, surplus clearing or overflow drop.
- Remote in-flight items wait if bag room or target capacity changes. Free room
  or use/move matching supplies; other transfers stay blocked until full delivery.
- Per-line got counts and total progress reflect confirmed full application.
  Update all peers together for new Take fields/restock packages.
- Native/co-op acceptance remains deferred. Preserve evidence on uncertain
  disconnect/crash outcomes; no automatic replay/refund guarantee is added.

ROUTING PRESETS (M3)
- Open interface settings or a drive cabinet's Settings, then Presets.
- Name and Save current to capture that target's priority/filter. Replace from
  target, Rename and Delete edit only your private saved presets.
- Copy current, open another device, then Preview paste; or select a saved rule
  and Preview saved. Preview Overflow stages unfiltered priority 100 with normal ties.
- Review priority/mode and every page of names, then Apply explicitly. Discard
  changes nothing further. No contents, device names or access permissions are copied.
- Names such as Ammo do not classify items. Save current captures the target,
  not uncommitted after-values. A changed/replaced target requires a fresh review.
- Update all peers together. Native/co-op acceptance testing remains pending.

KEEP STOCK (M4)
- Terminal -> Keep stock. Select visible stored supply and Save target; 0 removes.
- Targets are personal per controller. Stored excludes backpack and station output.
- Select a recipe explicitly. Crafts 0 uses the capped shortage batch; positive
  values request an explicit smaller batch. Review every Details page, then Confirm.
- One ordinary manual countdown/job is submitted. Use the terminal Craft tab to
  inspect/cancel countdowns. Closing Keep stock discards unsubmitted reviews only.
- No automatic replenishment, ingredient recursion or reservation across plans.
- Refresh after a timeout; mutations are not retried. Inspect Craft before repeating
  an uncertain confirmation. Update all peers for the new packages/window.
- Native/Steam acceptance remains deferred. jobs.dat v2 requires a matching reader;
  use the matching whole-save/build backup for rollback, not individual files.

SUPPLY BOARD (M5)
- Terminal -> Supply. Native controller build authority is required to Create board.
- The board owner adds/revokes exact known player names or IDs. Only members see
  projects; board membership gives no storage/deposit/crafting permissions.
- Create a named project, search material references, select and Add line/count.
  Catalog references grant no items. Only the requester edits unstarted drafts.
- Select a material line and Contribute a positive amount from one unlocked
  matching backpack stack. Outstanding demand and source size cap the amount.
- Credit only accepted deposits. Excess stays in its slot; refused remainders
  return without drops (retained until room exists if backpack contents change).
- Fulfillment is historical, not a stock reservation. Withdrawals do not reopen it.
- Requesters cancel theirs; owners cancel any. No auto-retry, craft or keepalive.
- Update every peer for Supply packages and the new Store permit field. Recheck
  ordinary Store/Take/restock/cabinet behavior after the shared retained-return change.
- Preserve supplyboards.dat and all generations/candidates. Interrupted pending
  headroom needs inspection, never a guessed credit/refund/replay or backup rollback.
- Native/Steam/lifecycle/fault acceptance remains deferred; implementation is built.
