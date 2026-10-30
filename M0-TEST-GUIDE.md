# M0 focused reliability checks

Use [M0-STATUS.md](M0-STATUS.md) for the current support matrix. The final
maintenance/startup/retry sections extend the older slice tests below; earlier
unsupported-scope expectations are historical. All native checks remain pending.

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
guards. Cabinet mutation checks are described in the next section.

## Cabinet mutation and disk delivery checks

Update/restart every peer again: cabinet request/state packets and slot views now
carry request identities and permission-checked selected disk ids. Cabinet results
include any returned disk; cabinets no longer use the uncorrelated Give path.

1. On a real client, insert a blank disk using the backpack cells in the cabinet
   window. Expect one disk removed from the bag and one installed in the cabinet;
   the pending action finishes even though no item is returned. Remove it and
   confirm the same disk's contents/ownership persist. Repeat on the host.
2. Rapidly click insert/remove while a result is pending. Only one cabinet or
   terminal inventory mutation may be pending. Try opening a terminal and
   depositing/withdrawing before the cabinet reply; no second transfer starts.
   Conversely, a pending terminal transfer must block cabinet mutations before
   another backpack disk is removed.
3. Fill all six cabinet slots, then attempt insertion from an unlocked bag slot.
   Expect the exact original disk returned once and the pending action cleared.
   Repeat with an other-world disk or another valid service rejection on a test
   save. Attempt insertion from a locked backpack slot: it stays untouched.
4. Remove a disk without Configure, then grant it and retry. The refusal returns
   no disk; authorized removal returns exactly one. Test allowlist edits and
   ownership transfer too: success/failure acknowledges once without giving items.
5. Use two authorized players to replace a disk in a selected slot while one
   player's view is stale. Where necessary use a debugger or controlled latency
   so periodic refresh does not update that view first. Attempt remove, permission
   edit and ownership transfer from the stale view. The replacement must remain
   unchanged; rejection asks for refresh. Configure-revoked users must not receive
   a usable disk selection id in the refreshed view.
6. Close/reopen the same cabinet or open another cabinet while a reply is pending.
   A legitimate disk return must still arrive once. The old result must not
   overwrite the new window's status/view. If a bag fills before removal delivery,
   the existing overflow path drops one disk and reports it.
7. Save/restart and verify authorized changes and disk identity/data survived.
   No format migration should be needed. Correlate client `cabinet request` with
   host `cabinet-receipt` log ids; a host outcome is not proof of saved delivery.

Developer fault injection (still pending): replay each mutation request and its
result before/after later actions. Duplicate blank inserts must not create extra
records, duplicate removals must not deliver two disks, and metadata replays must
not undo later edits. Inject wrong action/session/id, wrong refund item state,
wrong removed disk id, or items in metadata/failure results: no delivery or pending
completion is authorized. Temporarily remove the local player and deliver a valid
reply twice, then restore the player: same-session deferral delivers once.

These guards are in memory. Disconnect/restart escrow and automatic reconciliation
remain OPEN for both terminal items and disks. Keep the disposable-world failure
captures from the preceding section; do not infer that replay tests close the
native persistence gap. M2 remains gated on that work and real co-op acceptance.

## Durable host evidence and readiness

This slice adds `<save>/RefinedStorageControl/transfers.dat` (RSCR v1). It preserves
request intents/outcomes and replay boundaries across host restarts. It does not
restore items or prove that native backpack/provider saves committed together.
Update/restart every peer; new recovery-readiness packages are required.

1. Back up the complete test save. Join with an independent client, open a
   terminal/cabinet and wait for the recovery-readiness check. If an immediate
   click says it is checking host recovery storage, wait a few seconds and retry;
   no backpack item should have been removed by that paused click.
2. Deposit and withdraw items, insert/remove a disk, and change an allowlist.
   Confirm ordinary counts and action results, then save/restart the host. On the
   host F1, `rsc recovery` reports recent intent/outcome pairs with the same
   epoch/id as client logs. Original requests/quantities and cabinet slot details
   should survive restart. This command is read-only and host-local.
3. Developer fault injection: replay a captured old request on a fresh connection
   and after host restart. Its recorded user/epoch/id must not mutate storage or
   deliver an extra item. Capture an intent with no outcome by interrupting before
   mutation or before outcome logging. Loading it must never replay inventory;
   the same epoch cannot advance past that uncertain request.
4. On separate disposable save copies with the game CLOSED, alter a byte or
   truncate part of the final recovery frame. Restart: the host must preserve the
   file, report its error, and refuse remote mutations. An existing empty file or
   a log copied from another world must also be refused. Read-only inventories
   and inspection remain available. Client action status explains the pause and
   unsent backpack disks/stacks remain untouched. Restore the whole test backup
   to continue; do not delete the log or substitute an older per-file backup.
5. Developer-controlled write/flush failure during intent/outcome appends must
   disable further remote mutations. A failure before intent success permits no
   host mutation; a failure after native mutation but before recorded outcome
   stays uncertain. No automatic refund or guessed delivery is permitted. Keep
   all player/world/RSC files and both logs for comparison.
6. Test near the configured `RecoveryFileMb` cap using a prepared log or test
   harness. New client mutations pause while existing history remains intact.
   With the host closed, increase the setting (4-1024 MB, default 64), restart,
   and verify normal readiness resumes. Never delete/rotate history to resume.
7. Include the extra durable flush cost in the pending three-player benchmark:
   each remote mutation adds an intent flush and outcome flush. Pure stream tests
   do not establish acceptable native game latency or actual disk durability.

Readiness is a precheck, not a reserved transaction. IO failure after the source
was uploaded can still leave a pending transfer uncertain. An outcome proves a
host observation, not saved provider state or client delivery. Client durable
removal/delivery evidence, ownership reconciliation/escrow and actual co-op/crash
acceptance remain open. Checksums reject incomplete/altered frames; they cannot
detect external rollback to an older complete log prefix or manual log deletion.

## Durable local client observations

Client evidence is stored separately on EACH player's machine at
`<user game data>/RefinedStorageControl/recovery/<world-guid>-<user-hash>.dat`.
Copy that folder together with the complete host save and both logs when retaining
a failure case or moving development/testing to another machine. No host save or
network packet schema changed in this slice; matching mod versions are still
required. Local `ClientRecoveryFileMb` defaults to 64 MB (range 8-1024).

1. Join an independent client and wait for recovery readiness. Deposit/withdraw,
   insert/remove a disk, and edit cabinet permissions. Check ordinary inventory
   totals and results. On that client's F1, run `rscrecovery`: the latest completed
   request should show `.Deliver observed` with the same epoch/request id as the
   host's `rsc recovery`. The client command executes locally and displays no other
   player's data; existing `rsc` admin command routing is unchanged.
2. Close/reopen windows while awaiting replies and trigger simple-tier budget
   retries. Valid returns still arrive once; each retry gets a new request and a
   complete evidence sequence. Missing-player deferral may repeat validation but
   must not replace or append a second reply observation.
3. Developer fault injection: interrupt before removal, after removal/before
   upload, after reply observation/before insertion, and after insertion/before
   application observation. Reconnect to the same world. Preserve host/client
   files BEFORE attempting more actions. `rscrecovery` must retain the interrupted
   epoch and the appropriate `.Send prepared`, `.Send observed` or `.Deliver
   prepared` cursor. Expect a local interruption notice and NO automatic item
   restoration, resend or reconstructed pending delivery.
4. Also interrupt after `.Deliver observed` but before the native player save.
   That observation is not proof of saved inventory or a persisted overflow drop.
   Record actual loaded backpack/provider/drop totals separately. This case
   remains an ownership-reconciliation gate, not an automated pass.
5. With the game CLOSED and using disposable copies, truncate/alter the local
   evidence file or replace it with an empty file. Rejoin: client transfers must
   pause without erasing evidence or removing new source stacks/disks. Read-only
   stock and Inspect remain usable. A file for another world/player or a host
   recovery log renamed as a client file must not be used as current client data.
   Restore the complete captured files for further tests; do not delete history
   just to resume uncertain inventory.
6. Inject a write/flush failure at each of the four recording boundaries. Before
   preparation succeeds, source stays untouched. After source change, upload must
   not proceed without source observation. Before reply observation succeeds, no
   delivery occurs. After insertion/drop, a failed application write must pause
   new actions and never allow the same reply to insert again. Terminal error
   text must remain visible instead of being hidden by the pending spinner.
7. Near the local size cap, new exchanges pause before touching source, reserving
   room for all four maximum frames. Preserve the file, raise the LOCAL
   ClientRecoveryFileMb setting and reconnect. The host's RecoveryFileMb is a
   separate setting. File history must not rotate or lose replay evidence.
8. Include the extra four client durable flushes per complete exchange, plus two
   host flushes, in the pending co-op performance benchmark. Stream tests do not
   establish actual native disk latency or player-save durability.

Interrupted old sessions remain inspectable; a new epoch may record independent
work without resuming the old one. Automatic ownership resolution, escrow,
compaction and native save/delivery proof remain OPEN before M2. Evidence neither
grants item ownership nor substitutes for actual conservation checks.

## No-console Recovery comparison

Update/restart all peers for the new comparison packets and window. Existing
host/client evidence files use the same format. Native UI and real co-op checks
below remain pending; automated classification tests are not gameplay proof.

1. On an independent client, open a terminal or drive cabinet and select
   **Recovery** in its header. Complete a transfer, then Refresh the report.
   Expect one page per captured client session cursor, up to 32, with interrupted
   sessions first. Prev/Next pages must preserve the corresponding request id.
   Both host outcome and client application may be observed, but the page must
   still say native save persistence is unproven and no items changed.
2. Open Recovery while disconnected from storage power/network. Historical own
   evidence should remain inspectable while connected to the game host. Inspecting
   records must not bypass ordinary inventory access. On the host itself, expect
   an explanation that the comparison needs a co-op client's local evidence,
   with the existing host-local F1 inspection command for remote request records.
3. Capture interruptions using the earlier sections. Compare prepared source,
   source observed, reply observed and application observed cursors. A host-only
   intent must remain uncertain. Host outcome without client application must
   remain uncertain. A client reply/application paired with only host intent
   must show an evidence conflict, not recovered items or a refund suggestion.
4. On disposable whole-save/client-evidence copies, exercise missing host history,
   unavailable/corrupt host evidence and another world's log. Missing evidence
   must never claim the request was rejected. Unavailable history and wrong-world
   data must be distinguished from a matching observation. Files and inventory
   counts must not change as a result of comparison/Refresh.
5. Make the host cursor newer than the client's captured cursor (controlled delay
   or a valid older complete client evidence prefix on a disposable copy). Expect
   “host cursor is newer,” with no substitute operation/amounts from its later
   request. The screen only uses the current cursor, not an exhaustive history
   scan; inspect preserved files for older outcomes.
6. Developer-controlled queries: ask for another player's known epoch/id from a
   different authenticated client. No other user's operation, counts or host id
   may be returned. Query packets must contain only world/epoch/request identities;
   no client user selector, item keys or native backpack blobs are uploaded.
7. Delay a response, Refresh, close/reopen the window or change worlds before
   delivering it. Old request tokens/worlds/counts/identity lists must be ignored.
   Refresh clicks within two seconds should not send another batch. No automatic
   polling should replace the captured report behind the player's back.
8. Verify the only report actions are paging and Refresh: no refund, replay,
   record erasure or reconcile/acknowledge action exists. Repeated comparison must
   not append to either recovery log, spend transfer budgets, inspect live stock,
   deliver/drop items or clear pending exchanges.

This report compares observations for manual triage. It does not prove native
ownership, resolve uncertain transfers or close M0. Continue native crash/save,
co-op conservation and performance acceptance before M2.


## Returning-player item-id regression (October 28, 2026)

1. Back up the complete existing save, including Player files and mappings. Keep
   both peers' game logs. Install the same spawn-fix build on both machines and
   fully restart. Use only one active RSC copy; the developer checkout keeps its
   existing RefinedStorageControl_Dev installation, not a new root ModInfo.xml.
2. Host the affected save and look for [RSC] Item ID compatibility: deferred ...
   unmapped RSC disks ... recorded IDs unchanged. Zero deferred is legitimate
   when disk ids are already mapped; do not force a reset.
3. Have the returning friend join with the original character. Expect complete
   spawn without a new ItemValue/Bag EndOfStreamException. Check backpack,
   toolbelt, equipped gear, modifications, quantities and progression.
4. Test new-player join and saved disk portability/reload in existing RSC worlds.
   Previously recorded RSC mappings must remain authoritative. No character data
   or mapping file should be cleared or replaced as part of this test.
5. If spawn still fails, preserve the NEW first exception and both logs. Do not
   delete .ttp, .bak, itemmappings.nim or RSC files to hide it. Already-pinned
   conflicts or removed third-party content need separate evidence. Offline bag
   parsing is not a successful native multiplayer acceptance test.


### Owner co-op report and terminal spacing (October 28, 2026)

Owner confirmed the corrected build works in real co-op: player spawn, storage,
crafting and moving items between containers. This confirms the spawn retry and
normal gameplay path; disconnect/crash recovery, ACL contention and performance
acceptance remain open. Terminal overlaps/crowding were reported. The layout now
corrects simplebutton template offsets, widens to 760 pixels, preserves 60-pixel
cells, pages the backpack in four rows, and separates status from pagination.
Variable labels shrink within their bounds. Check Storage/Crafting/Network tabs,
long recipe/status text, next backpack page, Recovery and Result at the player
UI scale. Owner accepted this spacing change in game on October 28, 2026.

## Player-save readback checkpoint (October 28, 2026)

Owner accepted the terminal spacing in game. This next slice does NOT refund or
recover interrupted items. It records whether a completed transfer's backpack
snapshot can be read from the native primary player file. Use a backed-up test
world. Update/restart BOTH peers: the comparison reply schema changed.

1. Join as the remote player. Complete a Take or Store and leave bag items/locks
   alone. Open Terminal -> Recovery -> Refresh; wait for the exact host outcome.
2. On the application-observed row choose Check player save (wait two seconds
   after Refresh if needed). It sends an ordinary CURRENT native player save,
   with no inventory reconstruction. Wait a moment, then Refresh again. Expect
   'Exact post-application backpack snapshot read...' as separate Player save
   evidence. No additional items should appear or disappear.
3. Repeat with a cabinet insertion/removal. A full-bag overflow drop is NOT
   covered by this checkpoint, even when its backpack snapshot matches.
4. For a NEW completed row, move/change a backpack item or lock before requesting
   the check. Expect no exact match; changed snapshot does not imply item loss.
   Do not reverse the change just to fabricate evidence. Never refund that row.
5. Repeated presses cannot replace the first digest or duplicate matched records.
   An interrupted source/reply-only row has no Check player save action. Missing
   or newer host cursors cannot authorize a new checkpoint; Refresh explains why.
6. Cleanly save/exit and restart the host/client. Previously matched checkpoints
   survive as HISTORICAL observations. A later differing player save does not
   turn that history into proof of current ownership or authorize redelivery.
7. Preserve new <save>/RefinedStorageControl/player-checkpoints.dat together with
   the whole host save. It uses RSCR v1 and a separate RecoveryFileMb cap. On test
   copies only, exercise checksum/incomplete/full history or a failed native
   player write: no NEW match may be claimed. A preexisting exact matching
   primary file can legitimately supply historical readback even if a later
   native write fails. Never load .bak to manufacture a match or delete history
   to clear a pause. Logs report uncertain readback/storage errors.

Automated checks verify correlation, digest immutability, replay rejection,
world/player isolation, failure/cap behavior and restart framing. They do not
verify native file contents/callback ordering in Steam co-op. Source/provider
persistence, guarded reconciliation/escrow and compaction remain open M0 work.

Owner direction (October 28, 2026): defer new in-game/co-op testing until the
next major milestone and run the accumulated checks together. Continue automated
checks per slice. Deferred native checks remain pending, not passed.

## Guarded terminal reply resume - queued for combined milestone

Per owner, do not stop development for this test now. Batch it with player-save
checkpoints, normal co-op regression and the other M0 fault tests at the next
major milestone. Both peers need the matching new package classes/restart.
Use test-world copies and preserve host save plus every client's recovery folder.

1. Arrange a controlled lost ORIGINAL reply after the host completes a terminal
   Store/Take, before the client can log ReplyObserved, then disconnect the client.
   Keep the host world running. Ordinary manual timing may not hit this exact
   phase: classify logs first; a deterministic transport-fault harness is still
   needed for repeatable native acceptance. Do not edit recovery bytes to create it.
2. Rejoin without changing backpack contents/locks. Open a terminal -> Recovery ->
   Refresh. The old row must show Source observed and an exact host outcome.
   If native player-save rollback restored the source, the bag will differ and
   resume must refuse; this is expected, not permission to refund.
3. With enough room for the full original quantity, choose Resume terminal reply.
   Expect only the original withdrawn/unaccepted quantity and normal receipt.
   Accepted stock must not be deposited or withdrawn again. Refresh shows the
   completed application phase; total counts across bags/providers must balance.
4. Repeat click and reconnect attempts: never a second delivery. Close Recovery
   while waiting: an issued reply is still handled. A recovered budget refusal
   returns items but must not initiate another deposit automatically.
5. Host restart, original connection still registered, missing/newer/intent-only
   host cursor, changed bag, insufficient room, reply/application-observed phase,
   cabinet phase and full/oversized cache must refuse with no reconstructed items.
6. Change the bag or lose the RESUMED reply after its one-time grant: stop safely,
   report uncertainty and preserve evidence; do not grant another retry/refund.
7. Verify the new pending-resume state prevents simultaneous terminal/cabinet
   operations, ignores stale token/world/id responses and keeps unrelated players'
   records private. Run normal transfer/crafting/UI cases again with recovery idle.

No native acceptance is claimed by the pure tests. Cabinet reconnect/restart
escrow and source/provider persistence remain open. Do not restore a lone older
client evidence file to manufacture a source-observed phase.

## Cabinet exchange resume - queued for the combined milestone

Do not test per slice: the owner deferred native acceptance until the next major
milestone. Update both peers and restart for the generic resume package types.
The action is now Recovery -> Resume reply for both terminal and cabinet rows.
Native controlled loss of the ORIGINAL reply (after host outcome, before local
ReplyObserved) needs the same transport-fault harness as the terminal cases;
manual disconnect timing alone is not proof that the intended phase occurred.

1. On a save copy, arrange lost successful/rejected Insert and Remove replies,
   disconnect/rejoin the client while keeping the host running, preserve evidence
   and do not alter bag items/locks. Compare the source-observed old row with its
   exact host outcome. Leave an unlocked empty slot in the ORIGINAL snapshot.
2. Resume reply: successful Insert acknowledges only, never creates/installs
   another disk or resets ownership. Failed Insert returns its exact uploaded
   disk; successful Remove returns exactly the selected disk with content/owner
   and world binding preserved. Failed Remove acknowledges with no disk.
3. Repeated clicks and further reconnects cannot return another carrier. Cross
   terminal/cabinet responses must fail their operation/key/id/token guards.
   An issued reply still completes after Recovery closes. Other RSC inventory
   mutations stay blocked while it is pending. No overflow disk is dropped.
4. Reinstalled, destroyed, foreign-world removal and missing-record disks must
   refuse. Also install AND remove the selected disk again before attempting old
   recovery: ending uninstalled must not restore the old grant. On rejected insert
   cases, distinguish an originally missing/foreign carrier (return unchanged)
   from a live local record destroyed/moved after the cached reply (refuse).
5. Change bag items/locks, use a full-bag original snapshot, or let native player
   save rollback restore an upload: refuse safely, without reconstructing sources.
   Prepared/reply/application phases and owner/allowlist changes are unsupported.
6. Revoke cabinet access before recovery. Only the player's original disk exchange
   is delivered if otherwise eligible; no cached owners/allowlists/counts appear.
   An open cabinet must query its CURRENT view and enforce current native/ACL
   access. Replacing/removing the old cabinet must not rerun its action.
7. Restart host, lose the RESUMED grant, change bag during wait or fail evidence
   IO: preserve uncertainty, never refund/retry. Run terminal resume and normal
   store/take/crafting/cabinet/UI regressions with matching peers afterward.

Automated pure tests cover metadata/custody/world/state eligibility, unchanged
save roundtrips, one-time grants and guards. Host restart/source-provider save
ownership and automatic reconciliation remain open, with no native pass claimed.

## Cabinet restart delivery and native admission - combined milestone queue

Owner deferred per-slice tests. Run this at the next major milestone with matching
peers/restart: resume requests now carry a source digest and comparisons include
saved-cabinet status. Preserve the whole host save (including cabinet-outbox.dat)
and each client's recovery folder. Never restore an older outbox alone.

1. Arrange controlled loss of an ORIGINAL CabinetInsert/Remove reply after host
   outcome but before client ReplyObserved. Ensure the absent-source bag has
   actually been saved for the reconnecting player. Do not manufacture local
   evidence or rely on manual disconnect timing without classifying the logs.
2. Keep original disk custody unchanged. Let normal World.Save seal the pending
   outbox against primary/live disks.dat; inspect Recovery for checkpoint-retained
   status. Exercise orderly shutdown as well: this event precedes final native
   save, so the mod saves/seals digital state before closing the outbox.
3. Restart host and rejoin without changing the bag. Resume reply on the exact
   source-observed cabinet row. Expect only the original disk/result, no repeated
   installation/removal, no old ACL/stock view, and unchanged total disk/content
   counts. Any open cabinet must query current permissions for a fresh view.
4. Restart/reconnect/click again: a durably issued grant is never reissued, even
   if the recovered packet was lost. Lost grants and uncertain application remain
   unresolved; no refund or timeout retry. A SAME-HOST cabinet grant must also
   remain retired after a subsequent host restart.
5. Reject unsealed pre-crash history, wrong/missing/changed/rolled-back primary or
   live disk snapshots, an intervening target disk install/remove cycle, destroyed
   record, wrong world, newer/missing main outcome and non-cabinet provider paths.
   Restarted unsealed history must never become eligible just because a new save
   occurs. Do not overwrite providers to make them match an old fingerprint.
6. Native-source rollback: rejoin with the uploaded disk/item restored by the
   player save. Moving it to another container may make current bag bytes look
   like the old source snapshot; resume MUST still refuse because the first
   admitted native bag differs. Test this for terminal and cabinet live resumes
   as well as cabinet saved resumes. Missing/changed join metadata fails closed.
7. Ordinary resumed delivery still rechecks current bag/evidence/room at arrival.
   Changing items/locks before or during wait cannot create a grant. Closing the
   window must not discard an issued item reply. Original Source, Reply and
   Application phases retain their prior guard rules.
8. On test copies exercise stage/seal/grant flush faults, complete versus partial
   frames, checksum/world mismatch and outbox capacity. No grant on corrupt or
   uncertain history; files stay preserved. The 257th retained identity is not
   captured, with no eviction. Ordinary transfer delivery still proceeds without
   saved recovery when capture is unavailable. RecoveryFileMb independently caps
   this outbox; 64 MiB provider hashing limit refuses larger snapshots.

Automated checks cover stream replay/framing, immutable authority, hash equality,
state/custody conditions, caps and simulated write failures. They do not prove
Steam packet ordering, native admission bag fidelity, actual filesystem save
boundaries or native crash acceptance. Source/provider atomicity for physical or
mixed terminal transfers, uncertain application and compaction remain open.


## Queued terminal provider provenance acceptance

Deferred to the next combined milestone (no new native passes claimed):

1. With updated host/client builds, Store/Take through a single physical provider,
   digital-only providers, and mixed providers. Recovery own-request comparison
   should report captured/total providers. Confirm normal stacking and routing.
2. With two interfaces adjacent to the same storage, verify one provider capture
   for the resolved container. Multi-block storage identifies the parent.
3. Exercise modified/metadata/quality items, slot locks, empty slots and counts.
   Before/after host evidence must preserve raw state differences. No historical
   inventory may be written back, and transfer permissions/in-use checks still apply.
4. A disk above 1024 distinct keys, oversized serialization, or more than 16 touched
   providers reports incomplete evidence while the original transfer still completes.
   Include the added hashing in the deferred multi-player performance benchmark.
5. Old records without a trailer show no retained fingerprints. Unknown/corrupt
   trailers show unreadable evidence. No refund or restart-delivery grant is implied.
6. Compare as another player/world or with a newer/older host cursor: no provenance
   summary from a different request may appear. Clients receive no provider ids,
   hashes, contents or ACLs. Verify Recovery text remains legible at target UI scales.
7. Restart/rollback native provider files after a completed transfer: these live
   fingerprints must NOT enable terminal restart delivery. Preserve the whole save
   plus client recovery evidence for the later native readback/reconciliation work.


## Queued manual digital-provider readback acceptance

Deferred with other native checks to the combined milestone:

1. As remote client, perform Store/Take on a digital-only network. Open Recovery,
   Refresh exact host outcome, then Check providers. Before ordinary World.Save,
   an old primary disks.dat must leave the check uncertain. After normal saving,
   repeat Check providers then Refresh: captured digital providers can match.
2. Exercise multiple digital providers and mixed physical/digital routing. Change
   one captured disk, its ACL, or its cabinet slot: no digital success until all
   captured digital states match. Physical/uncaptured state must remain unverified.
3. Try physical-only and legacy/no-fingerprint outcomes: no digital checkpoint is
   invented. No provider is saved/rewritten, installed/uninstalled or refunded by
   the action. Normal transfers and crafting still work.
4. On disposable copies, test missing/corrupt/wrong-world/oversized/trailing primary
   disks.dat, changed live state and file locks. Never read .bak to obtain a match.
   Preserve and restore the whole test save; no terminal restart delivery occurs.
5. Restart with a successful checkpoint: status is explicitly historical even if
   newer provider saves differ. Repeated clicks cannot replace it. Another player,
   wrong world, or newer/older host request cannot borrow it. No provider ids,
   contents, hashes or ACL entries should appear on the client.
6. Test provider-checkpoints.dat write/flush/capacity/corruption failures separately
   from primary read errors. Keep files intact: no old tombstones are discarded.
   Diagnostic failure must not stop ordinary transfers. An unresolved same-epoch
   intent stays preserved; it is not automatically cancelled for another request.
7. Verify Check providers, Resume reply, Check player save, page controls and Refresh
   do not overlap at supported UI scales. Include manual 64 MiB disk readback and
   per-transfer fingerprints in the deferred multiplayer performance benchmark.


## Queued physical primary chunk envelope acceptance

Deferred to the combined milestone; no native pass claimed:

1. As remote client, transfer through physical-only/mixed storage, compare the
   exact terminal host outcome, click Check providers then Refresh. Successfully
   read primary envelopes must STILL say container contents are unverified.
2. Put two containers in one chunk and others across region/chunk boundaries,
   including negative X/Z and -32/-1 chunk coordinates. Read only the deduplicated
   requested primary chunks, using the exact native negative indexing convention.
3. Missing/unsaved/locked/oversized primary, wrong magic/version/coordinates,
   reserved or overlapping sectors, length overflow and decompression limits must
   remain uncertain. Never create region files, load backups or force a save.
4. In disposable test-save copies, corrupt/remove physical-chunks.dat or inject
   append/flush/capacity failures. Preserve evidence, disable only this diagnostic,
   and confirm ordinary transfers/digital readback remain available.
5. Reconnect/restart: historical status remains historical. Newer host cursors,
   another player/world/request must not borrow it. A later provider rollback,
   destruction or changed container must NOT produce a terminal delivery grant.
6. Confirm no tile entity is instantiated, loaded, modified or replayed by the
   check. No chunk body/item inventory should be copied into physical-chunks.dat.
   Native container contents are not compared in this slice, even for a readable
   envelope. Include manual worst-case IO/inflation in the deferred perf run.


## Queued restricted physical content decoder acceptance

Deferred to combined milestone; synthetic parser checks are not native acceptance:

1. In a disposable test world, put player storage in a chunk containing only
   composite TEs and no serialized entities. Use a controller/powered stations in
   another chunk. Perform remote terminal Store/Take, allow ordinary world save,
   compare the exact request, Check providers then Refresh. Supported post-state
   can report a historical captured physical saved/live match.
2. Check counts/seed/quality/durability/metadata/modifications/cosmetics/texture and
   slot lock bits. Changed primary or live contents, missing provider/feature,
   changed block type, wrong parent position, revoked access or in-use container
   must prevent the historical content promotion. No inventory gets rewritten.
3. Include a native powered TE, serialized entity, preferences or unsupported
   legacy/version layout in the chunk: result remains envelope-only/unverified,
   with no native TE/item instantiation. Record these coverage gaps for expansion.
4. Test malformed size markers, duplicate positions/features, dimensions, strings,
   item nesting and lock lengths on copied saves; preserve originals. Parser
   refusal must not pause ordinary storage/crafting or digital readback.
5. Reopen/restart existing v1 envelope and v2 content records: preserve immutable
   distinction, identity and historical wording. No upgrade/retry replaces an old
   result. New transfer evidence is required for a later content comparison.
6. Mixed/partially captured transfers must not imply digital/uncaptured providers
   matched. Terminal host-restart delivery remains unavailable even with a v2
   content match; no refund/replay entitlement exists.


## Queued preference-bearing grid coverage

Deferred to combined milestone:

1. Repeat supported physical readback with saved toolbelt/equipment/bag preferences
   present. Storage post-state may match even when preference copies differ; copied
   preference items/counts must never appear as additional terminal inventory.
2. Exercise absent/empty/full preference arrays, equipment null entries, empty
   stack slots and modified/metadata items. Verify following grid time/ownership
   bytes align, without restoring preferences or touching native player data.
3. On disposable saved copies, truncate preference payloads or use invalid flags,
   unknown item versions and count limits. Physical contents stay unverified;
   ordinary storage, digital checks and envelope evidence remain available.
4. Re-run permission/in-use/changed-live and saved-state mismatch checks. Preference
   support must not bypass them or allow a terminal restart delivery grant. Old
   immutable envelope-only records remain unchanged; create new request evidence.
5. Entity-bearing/non-composite chunks remain unsupported; retain those native
   coverage cases for later work. Include preference parsing in the perf test.


## Queued powered-neighbor content readback

Deferred to combined milestone; automated fixtures are not native acceptance:

1. Place physical storage and ordinary RSC devices in the SAME entity-free chunk.
   Perform remote terminal transfer, allow normal save, Check providers then
   Refresh. Inspected type15 powered nodes must no longer force envelope-only
   results when captured primary/live storage states match.
2. Repeat with native generator/battery/solar source type16, with no wires and
   populated wire lists, and with preferences on the storage. Device ordering
   before/after the storage in the save must not change the content fingerprint.
3. Power state/fuel/battery counts must never appear as terminal storage stock,
   and the check must not create power items, reconnect wires, toggle devices or
   touch power.dat. Existing routing/power/access/in-use checks remain effective.
4. In disposable copied saves, test unknown powered versions/enums, placement
   flags, duplicate/air/child positions and truncated trailing powered records.
   Fail closed even after storage was decoded. Native diagnostics/ordinary
   transfers must remain independent; preserve all recovery history files.
5. Other non-composite subclasses and serialized entities remain unsupported.
   Keep those cases in coverage backlog; no terminal restart delivery is enabled.


## Queued trap/trigger/light neighbor coverage

Deferred to the combined milestone:

1. Save supported physical storage sharing a chunk with ranged/melee traps,
   native triggers (switch/plate/timer/motion/tripwire) and native lights. After
   remote transfer and ordinary save, Check providers can compare unchanged
   captured storage with these records before or after it in tile order.
2. Include absent/present motion and trap owners, populated existing wires and
   storage preferences. Checks must not resolve owner entities, toggle devices,
   reset triggers, edit lighting, consume ammo or add ammo/fuel to terminal stock.
3. On disposable save copies, corrupt subclass/local versions, trigger enum,
   owner presence/length and trailing bytes. Do not guess layout or report a
   content match after reading only an earlier valid storage record.
4. Re-run saved/live mismatch, access revocation, in-use and immutable history
   cases. No new recovery grant or terminal restart delivery is authorized.
5. Serialized entities and remaining uninspected TE types stay unverified; retain
   these coverage gaps and include auxiliary parsing in the performance run.


## Current combined recovery acceptance additions

All tests below are PENDING native acceptance. Keep earlier permissions, routing,
A01-A15, P2/P3, conduit and M1 cases in the combined run. Use disposable backed-up
worlds and independent accounts; serializer/fixture runs are not Steam evidence.
Record the exact DLL hash on both machines, logs and all original host/client
recovery files before altering a fault-test copy. Do not edit production saves.

### Evidence maintenance

1. Perform many ordinary terminal and cabinet transfers. Record the latest
   request/phase from Recovery, including an interrupted source-only operation
   on a separate test case. Finish active work and select Maintain logs on each
   client (local evidence) and on the host (host evidence).
2. Compare latest ids, original source/reply phases, pending intents, player and
   provider checkpoints and grant-issued/retired state. They must not regress.
   Repeat maintenance, restart and confirm ordinary transfers continue. Old
   superseded phases may leave active files; this is not a full audit archive.
3. Confirm a useful projection publishes .precompact while .compact.tmp is gone.
   No inventory changes, native save restoration, authority reset or new chunk
   keepalive may occur. With a pending inventory operation, maintenance refuses.
4. On CLOSED disposable copies, retain an interrupted .compact.tmp or corrupt an
   RSCR primary. Reopen: preserve files and refuse the affected recovery path;
   mandatory host/client evidence faults must stop new remote source removal.
   Never substitute .precompact/.bak. Confirm raising the configured cap is still
   needed when identity/uncertainty retention leaves insufficient compacted room.
5. Capture an old request in a controlled developer replay test, compact/restart
   and replay it: no second mutation or delivery. Repeat for a previously issued
   saved grant. The 256-identity outbox cap must not be reset by maintenance.

### Saved terminal response: digital, physical and mixed

1. Repeat Store and Take using digital only, physical only and mixed providers.
   Use exact item variants/metadata and locked slots, and record total counts in
   all bags, providers and any drops. Establish a controlled failure after host
   outcome/staged response but BEFORE original client ReplyObserved. An ordinary
   save must establish a retained provider checkpoint; preserve evidence that it
   actually did, since region writes can lag World.Save.
2. Restart the host with the captured physical providers ALREADY LOADED during
   startup. Reconnect with the unchanged original source backpack. Recovery ->
   Resume reply must deliver only the original response once, without another
   deposit/withdraw routing mutation. Refresh, retry and restart: no second grant.
   Digital-only recovery must also work without a live physical chunk.
3. Repeat without the provider checkpoint, with a rolled-back primary disk or
   region snapshot, missing/inaccessible/in-use storage, changed digital custody
   or unsupported saved layout. Startup must retire the unproven current reply
   before remote mutation readiness, not wait for later matching live counts.
4. After that refusal, deliberately return provider counts to the original
   post-state through ordinary gameplay and save. Resume and Maintain logs must
   still refuse. No later disk count match, load or provider replacement may
   create admission. On a separate initially admitted case, unload/reload or
   replace the physical container: the original instance proof must fail.
5. Change only the digital half of a mixed footprint, then only the physical
   half. Either change must prevent saved delivery. Missing raw item metadata,
   changed locks, permission revocation and a changed source backpack must not
   be treated as successful proof. No normalization or historical replay occurs.
6. Fail the one-time grant's evidence flush on an isolated developer fault case.
   No response may be issued on uncertainty. Preserve the partial file. After
   a successful grant, lose delivery across ANOTHER disconnect/restart: report
   the retired/uncertain state; do not manufacture a second recovery grant.
7. Before startup eligibility testing, verify host startup logs/actual loaded
   chunks. Dedicated hosts with no player-loaded provider chunks may correctly
   refuse physical startup proof. Do not force-load chunks to make this pass.

### Same-connection recovered-response retry

1. In a controlled developer transport fault, drop the FIRST recovered response
   while leaving the authenticated connection alive. The client retries the
   original token/tuple/digest after three seconds and receives frozen bytes.
   Count exactly one host claim, provider mutation and client application.
2. Deliver the delayed first response after success: it is ignored. Change the
   bag before a pending retry: no new recovery send. A changed tuple/token, cache
   limit or connection replacement cannot repeat the claim callback.
3. A real disconnect or uncertain ReplyObserved/application remains a hold.
   Label injected harness/serializer checks separately from actual Steam tests.

### Saved native context and milestone exit

1. Put storage in a chunk with ordinary creature/drop/drone/falling context,
   storage preferences, powered devices/traps/triggers/lights, a native workstation
   with fuel, queued recipe/repair and XP completion, and sleeper markers. Check
   providers after ordinary save; inspect exact captured storage post-state.
   Context records must not become stock or change station, power or entity state.
2. Run isolated fixture rejection cases for old/unknown versions, trader/player
   payloads, oversized lists/strings/blobs, bad flags and trailing truncation.
   A valid earlier storage feature cannot excuse an invalid later record. These
   fixture results are NOT native world acceptance of corrupted game data.
3. Complete permission revocation, competing transfers/crafting, ordinary save/
   reload and independent-client fault/reconnect cases, six-player contention
   and the separate 24-interface/two-terminal/two-cabinet/three-player benchmark.
   Record latency/frame/save/IO effects of startup/ordinary-save readback and
   maintenance. Measure F12; do not select a final cap from synthetic results.
4. Smoke-test the packaged/dev-installed build, Recovery UI at normal UI scales,
   localized Maintain logs button, models and a clean save/reload on every peer.
5. Count any known in-flight loss or unreconciled ownership case as OPEN. Native
   SAVE-02 uncertainty, absent host outcomes, missing source proof, uncertain
   application and lost grants across another connection have no automatic
   refund/escrow. Do not declare M0 accepted or enable M2 bulk mutations until
   the safety gate is demonstrated or a further supported recovery policy is
   explicitly designed from the collected native evidence.

## Cabinet startup parity and failed-audit maintenance

Queued native acceptance for the new slice (automated fixtures are separate):

1. Repeat saved recovery for CabinetInsert and CabinetRemove with an exact
   checkpointed original outcome, unchanged join/source backpack and loaded
   custody baseline. Startup admission must be established before new remote
   mutations. Resume returns only the original reply once; repeat/restart and
   maintenance cannot issue it twice.
2. Before restarting, change OTHER installed disk stock and save after the
   original cabinet reply was sealed, keeping the exchange disk/custody unchanged.
   Startup must retire the now-mismatched global snapshot. Return that other
   disk's stock to the original values through ordinary gameplay and save;
   Resume must still refuse. This specifically tests later snapshot washing
   without relying solely on a custody cycle to reject the old reply.
3. Repeat with missing checkpoint/primary, changed custody, unrelated current
   host outcome and already retired grant. No guessed refund, new source removal
   or repeated cabinet mutation is allowed. Confirm retirement remains through
   compaction and another restart, preserving all original evidence.
4. In controlled developer faults on disposable worlds, fail initial journal
   access, main-journal readiness, provider proof or retirement flush. Cabinet
   readiness must remain false and new remote mutations must stop. Preserve
   files. After restoring IO, maintenance may finish retirement, but cannot
   establish eligibility from later matching state. Repeat for terminal replies.
5. On a separate initially SUCCESSFUL audit, maintain/reopen logs while disk,
   backpack and provider state remain unchanged. The prior valid admission
   must remain usable once; ordinary maintenance must not reassess or reset it.
6. Record actual host/client accounts, DLL hashes, phase/fault boundary, item/disk
   totals and recovery files. These checks remain pending, including native IO
   behavior; no generic cross-file crash/durability guarantee is added.

## Recovered reply during player/backpack unavailability

Queued native lifecycle checks; controlled fixture results are separate:

1. For Store, Take, CabinetInsert and CabinetRemove, establish an original
   source-observed recovery candidate and request Resume reply. In a controlled
   developer lifecycle/transport test, receive the recovered response while the
   local player object or initialized backpack is unavailable, without closing
   the connection. Record the actual lifecycle boundary and native evidence.
2. Recovery must retain the response and keep the operation pending. Close and
   reopen UI: no new terminal/cabinet mutation or Maintain logs operation may
   start. Once receipt is buffered, no further recovery dispatch is sent.
3. Restore player/backpack availability with unchanged source/evidence and room.
   Tick must apply only the original reply once through existing guards, with
   no second provider mutation or recovery grant. Duplicate/delayed responses
   before or after availability must not replace bytes or deliver twice.
4. In separate cases, change the bag, locks, available capacity or evidence
   before player return. The retained payload does not bypass validation or
   authorize a guessed refund. Keep initial/final inventory totals and logs.
5. Deliver foreign token/world/epoch/id frames: ignore them. Deliver conflicting
   bytes for the ORIGINAL identity before application: hold delivery and stop
   retries. Null/oversized synthetic payloads also hold; empty unavailable
   responses remain one correlated result. Label synthetic checks accurately.
6. Disconnect/reset while the reply is buffered: it is volatile and discarded.
   Record the unresolved original grant; do not retry on a fresh connection or
   claim this case recovered. Cross-file/application uncertainty remains open.
   Complete the existing real co-op, fault, contention and benchmark gates.
