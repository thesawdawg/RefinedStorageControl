# M0 current handoff

Owner direction: M0 native testing is deferred and M2 implementation is now
authorized despite its outstanding acceptance gates. This supersedes earlier
instructions to block M2 work. Preserve existing recovery safeguards and known
SAVE-02 limits; deferral does not count as a native/co-op/performance pass.

This is the current M0 implementation/acceptance index. Earlier dated slice notes
in DEVELOPMENT, SPECS, the design and test guide describe their original scope;
the additions below supersede their statements that compaction, entity-bearing
chunks or all terminal restart delivery are unimplemented.

## Implemented, awaiting native acceptance

| Area | Current behavior |
|---|---|
| Authority | Settings edits recheck native build access and all installed disks' Configure grants. Transfers retain current native access, in-use, locks, power and routing checks. |
| Correlation | Terminal and cabinet requests have per-connection replay guards, conservation checks and one correlated acknowledgement. |
| Evidence | Durable host intent/outcome and client prepare/source/reply/application records; Recovery UI compares authenticated own history. No console is required. |
| Readback | Manual primary player/digital/physical save checks, exact raw provider fingerprints, bounded pure parsers and immutable historical observations. |
| Same-host reconnect | Resume the original terminal/cabinet reply only after original-connection exit, unchanged join/source backpack proof and exact host outcome. The mutation is never rerun. |
| Saved cabinet reply | Requires its separate saved outbox, matching primary/live disk snapshot and loaded custody at startup, immutable admission, fresh state checks at claim and a durable one-time grant. |
| Saved terminal reply | Digital, physical or mixed footprints must be complete and checkpointed. Startup must prove original post-state before remote mutations are enabled. Saved physical content and the currently loaded, accessible, unused container must match; claim must use the same container instance. |
| Lost recovery response | Retry the same token/tuple/digest every three seconds only on its original authenticated transport connection; return frozen original bytes without claiming twice. |
| Temporary player absence | One exact recovered response is buffered in memory until the local player/backpack is available. Duplicate frames do not replace it; receipt stops dispatch retries. Source/evidence/capacity/conservation checks still run before application. |
| Evidence maintenance | Verified compaction at open when useful, or Recovery -> Maintain logs. Preserve every user/epoch high-water mark and the latest four phase ids, including their original evidence and pending intents. |

The suite passes 1,735 automated checks. These are pure/fixture/filesystem checks
and compilation, not native game or Steam transport acceptance.

## Persistence and restart boundaries

Include the whole host save and the client's separate local recovery files in
fault-test evidence. New host file: terminal-outbox.dat (RSCR v1). Host recovery
files also include transfers.dat, cabinet-outbox.dat, player-checkpoints.dat,
provider-checkpoints.dat and physical-chunks.dat.

Terminal sealing runs after ordinary RSC disk saves and at early shutdown. It
reads only existing primary region/disk files; it does not force native chunk
saves. Region writes can lag World.Save, so a checkpoint may remain unavailable
until a later ordinary save. No .bak or region-cache fallback can establish proof.
Startup mismatch, missing checkpoint, unsupported/unloaded/inaccessible provider
or non-baseline custody retires the exact current reply before new remote
mutations. Matching counts after later gameplay cannot create admission.
Physical admissions retain weak instance references, not chunks/keepalive.
Cabinet replies now use the same startup retirement policy as terminal replies.
Both journals must finish startup admission before remote mutations are ready.
A failed or unavailable initial audit cannot evaluate fresh eligibility during
same-runtime maintenance: it can only finish retirement. Successful admissions
survive ordinary maintenance; file reopen does not manufacture a new startup.
These runtime guards do not add generic cross-file durability after an IO fault.

Claim again checks source/join proof, current host outcome, startup admission,
current exact saved/live snapshot and original loaded instance/custody. A durable
claim tombstone precedes response send. It does not establish that the recipient
saved/applied the reply. Live and saved grants share retirement protection.

Native readback covers the inspected chunk47 / TE19 / composite18 / storage20 /
grid2 / item9 formats, preferences, powered/source/trap/trigger/light neighbors,
workstation50 / queue2 / recipe1 / completion1 and sleeper18. EntityCreationData38
supports inspected generic nonplayer, item, falling-block(s), tree and drone
framing. Entity blobs and station/preferences copies never become stored stock.
Unknown layouts, player profiles, trader payloads and legacy formats stay unknown.

## Maintenance is not reset

RecoveryLogFiles validates the primary, writes and durably flushes a distinct
.compact.tmp, verifies retained phases/cursors, then publishes with File.Replace.
.precompact is the previous generation for forensics, never an automatic input.
An interrupted candidate or corrupt/empty/wrong-world primary fails closed.
Do not delete/restore individual files to clear a fault.

Older superseded phases can leave the active log; this is not a full audit
archive. Latest interrupted evidence, exact replay boundaries, original outbox
payload/checkpoint/grant tombstones and every identity remain. Outboxes still
retain at most 256 identities; maintenance does not erase tombstones or free that
identity cap. Uncaptured/oversized replies keep ordinary delivery but cannot gain
saved recovery. Configured file caps still apply and may still stop new work.
Maintenance never changes inventories or upgrades a startup refusal.

## Still open: M0 is not accepted

- Native claim/Configure revocation, concurrent transfers/crafting, save/reload
  and actual independent-client disconnect/reconnect/fault acceptance.
- Six-player contention and the separate 24-interface, two-terminal, two-cabinet,
  three-player performance profile. F12 stays configurable until measured.
- Package/UI/localization/model smoke checks with every peer on the same build.
- The known in-flight loss blocker must be reproduced and shown resolved at the
  supported lifecycle boundaries before M2 bulk mutations.
- Generic native cross-file crash atomicity is not provided (SAVE-02). A host
  intent without outcome, absent original source proof, ReplyObserved without
  AppliedObserved, changed/missing startup providers, or a recovered grant lost
  across another connection/restart remains a hold. Matching later live counts
  alone cannot determine ownership. No speculative refund or replay is allowed.

Conservative holds do not count as proof that item loss is resolved. There is no
automatic reconciliation/escrow for these uncertain cases; complete the native
fault matrix and decide any necessary recovery extension from that evidence.
The owner now explicitly defers native tests and authorizes M2 implementation.
M0 remains unaccepted; keep its unresolved cases and recovery safeguards visible.

Follow the current additions in [M0-TEST-GUIDE.md](M0-TEST-GUIDE.md), then the
existing acceptance, conduit, M1 and P2/P3 guides. Record build hash, test world,
actual accounts, injection boundary, initial/final exact item totals and skipped
cases. Keep host/client logs and both sets of recovery evidence together.

## Recovered response deferral slice

ResumeReplyInbox retains at most one immutable 16 KiB payload for the exact
session token/world/epoch/request. The operation remains pending while the
player or initialized backpack is unavailable; the update loop retries local
application, not another server claim. Closing a window does not clear it.
Duplicate frames are ignored, conflicting/invalid frames hold delivery, and
stale identities do not populate the inbox. Player return still requires the
original source/evidence identity, capacity and normal conservation checks.
Reset/disconnect clears this volatile buffer. It does not persist response
custody across another connection or solve SAVE-02 uncertain application.
