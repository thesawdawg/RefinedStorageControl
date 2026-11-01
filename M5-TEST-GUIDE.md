# M5 deferred acceptance guide

M5 implementation is complete; this is the queued native run, not a test pass.
Use a whole-save backup and the same updated build on host and every client.
The new Store permit field and Supply packages require matching peers. Existing
native M0/M2/M3/M4 and SAVE-02 gates remain open. No console commands are needed.

## Normal host and two-client walkthrough

1. Load your working network with a terminal, interfaces/containers and, if used,
   an advanced controller with power and a disk cabinet. Keep a matching material
   stack in each participant's backpack. Include wood or stone for easy counting.
2. Press E on the terminal, then Supply in its header. A player with native build
   permission at the actual controller chooses Create board. Confirm its owner is
   explicit. Native authority unavailable/denied must refuse creation without a
   board, owner change or inventory movement.
3. As owner, enter a friend's exact online player name or known ID, then Allow.
   Use a third participant outside the allowlist: they see a private/unavailable
   message, no titles, requester names, totals, membership or contribution activity.
4. As a member, enter a short title such as Horde repairs and Create project.
   Select it. Use material search to find wood, select its reference, enter 10 and
   Add line. Add another material/count line. Request absent materials from the
   public catalog too; this must grant no items or private storage knowledge.
5. Compare visible stored amounts with the ordinary terminal as each viewer.
   Private/locked/in-use providers remain hidden. Existing stock is not credited
   toward the project, including when it already exceeds the requested quantity.
6. Select the wood request line, enter 100, and click Contribute with 100 wood in
   one unlocked backpack stack. For 10 outstanding, at most 10 should leave; the
   other 90 stay in that slot. Credit only the amount accepted into network storage.
   One click contributes one matching stack, not every stack or every project.
7. Make storage partially full or use a rejecting deposit filter. Try another
   line. Accepted quantities credit only that project once; refused quantities
   return to the backpack. With no budget/capacity/permission, credit zero. Nothing
   should fall on the ground. No automatic repeat occurs; a new click is explicit.
8. Return to the terminal and withdraw fulfilled supplies normally. The project
   remains Fulfilled; it reserves nothing and withdrawals do not reopen it.
9. Run simultaneous contributions from two real clients to the same final demand.
   Prepared headroom must prevent over-credit and cap source removal. Counters
   refresh for other members without clicking repeatedly. Unused approvals expire
   and release held demand; they are not treated as contributed items.
10. Test requester cancellation, refusal when a different ordinary member cancels,
    owner cancellation of any request and owner-only membership changes. Request
    lines may be appended only by their requester before contribution activity.
    Started/closed history stays intact; cancel/create a corrected project instead.

## Permissions and stale actions

- Give board membership without disk Deposit permission. Viewing the board must
  not grant storage or crafting rights. Contributions obey existing deposit ACLs,
  filters, priorities, power, in-use state, capacity and shared transfer budgets.
- Revoke membership while the member's board window is open, including between
  approval and Store. New actions must refuse immediately, unused approval becomes
  zero and polling hides private data. An already accepted deposit is not undone.
- Change board/request state while another player types a quantity or title. The
  old revision must refuse, not silently apply to a newer project. Select/refresh
  again. Change material pages while editing: no ticket can select a different item.
- Disconnect/reconnect, close/reopen or switch terminals/controllers while an
  approval is pending. Only the current correlated explicit Prepare reply may
  debit a source. Delayed Query/old-window replies must never initiate a transfer.
- Missing/ambiguous native player identity refuses an allowlist change. Revoke the
  owner itself: refuse. Unknown native controller modification authority denies
  creation rather than guessing from coordinates, labels or disk ownership.

## Returns, retries and interruption

- Arrange insufficient backpack room while a refused/partial reply is in flight.
  The validated remainder is retained without drops; new custody is blocked until
  enough unlocked room is available. Closing the window must not discard it.
- Recheck ordinary terminal Store budget retries and all existing Take/restock/
  cabinet flows after the shared retained Store-return change. Applied evidence
  must mean full returned quantity was placed, not merely receipt or source debit.
- Simulate lost/delayed replies in a disposable environment. Query may resync the
  view, but Prepare and Store are not blindly retried. Existing supported recovery
  may deliver its original reply only; it must not deposit again or re-credit M5.
- Save/restart with Open, In progress, Fulfilled and Cancelled projects. IDs,
  members, totals and completed receipts survive. Later withdrawals remain separate.
- A crash after durable Prepare/consumed routing with no durable credit can leave
  held demand. Display it as pending/needs attention, never accepted credit. No
  automatic replay, guessed completion, refund or removal of its receipt is valid.
  Inspect the whole save and transfer evidence; this is not a native atomic-save
  guarantee. Cleanly unused approvals should release zero on expiry/close/shutdown.

## Identity, files and bounds

- Unload/reload a controller chunk: preserve the same board. Remove/destroy/pick up
  the controller: show unavailable, archive metadata and leave inventories alone.
  Place a new controller at the same coordinates: it must not inherit the board.
  Keep the existing vanilla land-claim pickup rule. No additional claim keepalive.
- In a disposable save copy, corrupt/truncate or substitute another world's
  supplyboards.dat, remove a primary while retaining history, and leave a conflicting
  .tmp. M5 must pause and preserve files; no .bak fallback, candidate promotion,
  empty reset or counter reconstruction. Ordinary storage remains available.
- Reach member/request/line/receipt/byte caps and inspect error handling. Refusals
  happen before routing. There is no eviction of receipt or closed-request history.
- Page all project/material/line/member entries and inspect Unicode names at your
  normal UI scale/resolution. No overlapping buttons or unreadable essential totals.
  Static coordinate checks do not establish native font/layout behavior.

Current automated evidence: 8,787 checks; static Supply (61 controls), Stock
(50 controls), XML and localization checks. Actual two-client Steam/permissions/
crash/lifecycle/performance acceptance is still deferred.
