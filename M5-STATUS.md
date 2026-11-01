# M5 current handoff

M5 co-op supply requests implementation is complete on `design/storage-conduits`.
Native visual, Steam, permissions, controller lifecycle, fault and combined
regression acceptance remains deferred, not passed. M0/M2/M3/M4 native gates and
SAVE-02 limits remain open. M6 Drone Re-Supply is the next planned feature stage;
it is not started here.

## Implemented requirements

| Requirement | Implementation | Acceptance still open |
|---|---|---|
| TEAM-01 | Per-world/placed-controller board, requester/project title, exact material/count lines, Open/In progress/Fulfilled/Cancelled states; terminal Supply window | Native UI and real two-client use |
| TEAM-02 | Explicit owner and board allowlist, separate from storage ACLs; native controller modification authority required to create; denied views contain no project/member/activity data | Native claim/permission and Steam privacy tests |
| TEAM-03 | Explicit selected-line contribution, durable bounded approval before source debit, existing deposit routing, accepted-only credit once; refused remote items retained without dropping | Real host/client partial deposits, full bags, stale approvals and disconnects |
| TEAM-04 | Fulfillment records historical contributions, never reservations; ordinary withdrawals do not reopen projects; existing viewer-accessible stock never auto-credits | Native store/withdraw and competing contributors |
| TEAM-05 | Requester cancellation, owner cancellation/membership management, host revalidation, stable IDs and retained receipts | Native revocation, reordered packets, reconnect/restart |
| TEAM-06 | Random placed-controller identity from M4, removal archive hook, no location-based reassignment or inventory mutation | Native removal/unload/replacement/rollback |

## Player flow

Terminal -> Supply board. A player with native modification authority at the
controller creates the board and becomes its owner. The owner adds an exact known
player name or ID; ambiguous/unknown players are refused. Membership grants no
storage permission. Only members see projects or contribution totals; only the
owner sees/manages the membership list. Nonmember revisions are a constant denied
frame, not a fulfillment activity counter.

A member creates a named Open project, selects searchable material references and
adds exact item/count lines. References combine the public eligible material
catalog with currently viewable stored variants; absent stock can still be
requested. Catalog references are not item grants. Displayed stored counts include
only that viewer's accessible providers. The requester may append lines before
contributions begin; no receipt-bearing lines are deleted, reindexed or rewritten.
Cancel and create a corrected project when a started request needs replacement.

Select a project line, enter a positive amount and explicitly Contribute. One
matching unlocked backpack stack is used per click. The approved amount is capped
by unallocated outstanding demand, then the source debit is capped by that stack.
Excess stays in the original slot. Normal filters, deposit permissions, priority,
power, in-use rules, capacity and transfer budgets still apply. An unsuccessful
attempt is not automatically retried. Another click is a new explicit attempt.

Six-row project/material/line pages, material search, owner membership pages and
three-second metadata refresh are present. Fields retain the revisions visible
when typing began; polling cannot silently rebase edits. Opaque host material
tickets stay stable while a reference remains on the same visible page. Only a
correlated explicit Prepare response can trigger source custody; Query cannot.
New packages and the added Store permit field require every peer to update.

## Accounting and persistence

`Source/Supply` is pure. `SupplyBoardStore` exposes immutable snapshots and checks
membership, optimistic revisions, exact lines, pending headroom and permanent
operation receipts before publication. The native layer derives actor/player from
the registered authenticated Sender or the host's local identity, then rechecks
terminal reach, current powered network and native controller instance. Board
creation uses DeviceInspection.MayConfigure at the controller and fails closed on
unresolved native authority. No disk ACL or keepalive authority is added.

`supplyboards.dat` uses checksummed, world-bound RSCB v1 records for boards,
membership, requests, closed history and pending/completed contributions. Every
mutation is committed immediately; normal World.Save/shutdown also saves dirty
metadata. The file layer validates and durably flushes an exclusive candidate,
checks the previous primary's hash, then atomically publishes. `.bak` is forensic
only: never fall back, promote a candidate, clear a damaged file or discard
receipts to unblock contribution credit. Invalid/changed/missing-history primary
or conflicting candidate pauses this feature while ordinary storage remains usable.

Prepare durably records a unique operation and its bounded request headroom before
issuing a short-lived one-use approval. This reserves no network inventory.
Consumed approvals are removed before routing. Known unused approvals settle zero
on close/revocation/expiry/clean shutdown. An interrupted consumed operation stays
pending after restart; it never reroutes, refunds or receives guessed credit.
Held demand is displayed separately from contributed demand. Preserve the whole
save and evidence for manual inspection of such uncertainty.

Host contributions route through DepositCore and remove only accepted source
quantities. Remote contributions use the existing Store source evidence,
TransferRequestGuard, routing, durable transfer outcome and Give/reply channel.
Credit is applied only from the accepted host result, after the remote outcome is
recorded; reply retries and recovered delivery do not reroute or credit again.
The operation ID is recorded in Store intent/outcome detail for inspection.
Existing recovery evidence formats are not repurposed as board credit grants.

All remote Store remainders now use the retained no-drop delivery path, including
ordinary stores and resumed Store replies. Evidence marks Store application only
after the full returned quantity reaches the backpack. Changed/full/locked bags
hold the validated return and block further custody until it fits. Existing
ordinary budget retry behavior remains; supply contributions never auto-retry.
Cross-file native provider/player/board saves are not atomic: this implementation
does not extend SAVE-02 or promise automatic item or credit recovery after crashes.

Fixed engineering bounds: 1,024 boards/world, 64 members/board including owner,
32 active and 128 retained requests/board, 16 lines/request, 16,384 lines/world,
100,000 permanent contribution receipts, 24 MiB accounted metadata and 32 MiB file
cap. New operations fail before routing on exhaustion; history is never evicted.
RPC frames cap at 60 KiB, with six rows per list and one bounded exact item
reference only in an approved response. Runtime unused approvals cap at 4,096.

## Validation and next work

8,787 automated checks pass, including 95 board/codec/file checks, 505 protocol
checks and 18 contribution/retained-return integration fixtures. Tests cover
private scope, authority boundaries in pure models, quotas, draft construction,
partial/competing headroom, accepted-only credit, receipt replay, pending restart,
corruption/candidate conflicts and bounded/private complete pages. Native adapters
compile with the six existing warnings. These are simulated/static evidence.

`python ./Tools/Check-SupplyUi.py` checks 61 explicit Supply controls/labels,
window/localization/bindings and terminal header bounds. M4's separate checker
still passes for its 50 controls. Neither proves native font/scale/interaction.
The deferred no-console run is in M5-TEST-GUIDE.md. Finish combined native/Steam
acceptance before treating these changes as validated for release. Do not erase
pending receipts, replay inventory or loosen existing recovery guards to make a
test pass.
