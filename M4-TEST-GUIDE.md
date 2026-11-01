# M4 acceptance plan

Pure planning, persistence, native identity/stock/recipe/work adapters and a server
review/confirm service are built. Keep-stock UI/RPC is not exposed yet. Steps are
queued native acceptance after integration; M3 remains the newest playable UI.

1. Save personal concrete-mix and ammo targets for a controller. A second player
   may have different targets on that controller. Another controller/world must
   not inherit them. Save/reload retains the same placed controller's plans;
   removal/replacement at the same coordinates must not silently reassign them.
2. Put target items into authorized storage and backpack/toolbelt separately.
   Only accessible stored exact variants count. Inaccessible/locked/in-use or
   unpowered providers must not leak quantities. Show target/stored/shortage.
3. Show own attributable in-progress output separately; uncollected station output
   never satisfies stock. Warn about relevant visible work without promising it
   is reserved for this target or viewer. Do not infer exact state/controller
   identity for legacy jobs that lack reliable attribution.
4. Choose Craft shortage for concrete mix. Inspect every compatible recipe choice,
   output-per-craft, rounded goal and actual bounded request, immediate ingredients
   and compatible station. Multiple matches require explicit selection. Variant
   mismatch/unresolved outputs cannot silently become a different target item.
5. Try missing ingredients/unlocks/tools/fuel, busy/no station and power/access
   loss. Blockers stay understandable; never recursively craft missing inputs.
   A smaller batch must be explicitly selected, not hidden behind an automatic
   retry or a silently changed request. Normal request limits still apply.
6. Change accessible stock, target revision, relevant work, recipe batch/effective
   cost or station conditions after review. Confirmation must refresh and request
   new review as needed, never queue stale quantities or hide new work warnings.
7. Confirm once: one ordinary manual job/countdown appears. Repeat/delay/replay
   confirmation: at most one request. Cancel/countdown/power/disconnect behavior
   follows the existing crafting rules. Uncertain request publication is inspected,
   not automatically retried or compensated by another job.
8. Cross below target after completion and wait: no job starts until another explicit
   confirmation. Competing players may craft independently; no personal plan is a
   global reservation. Stored stock stays actual, not pending predicted output.
9. Exercise target/controller/byte limits, revision-zero replay after removing all
   lines, maximum integer batch arithmetic, unknown references and saved metadata
   corruption. Fail whole, preserve data, leave ordinary storage/M0 safeguards alone.
10. Recheck M2 restock, M3 routing/labels/ACLs, manual crafting and native co-op.

Automated tests cover pure models, codecs, callback boundaries and filesystem
fixtures. Native identity lifecycle, readiness, attribution, UI/Steam and native
file lifecycle remain unverified.

M4 foundation validation: 8,024 automated checks pass, including personal scopes,
revision tombstones, exact-state stored/progress separation, recipe alternatives,
batch rounding/caps and refresh/one-shot callback guards. Native integration
and native/Steam acceptance are still pending.

## Queued identity and target-file acceptance

After target UI/service integration, create a personal plan, save/reload and unload/
reload the controller chunk: the same placed controller retains its ID and plan.
Rotate/change same-type state without replacement: identity stays. Pick up, destroy
or replace the controller at the same position: the new controller gets no old
plan; old metadata is retained without reattachment. Check both host and remote
players; another actor must never read/edit plans by supplying a Guid.

Use a disposable whole-save copy for metadata faults. Wrong-world or copied-chunk
identity payloads must not be borrowed; malformed matching custom data must stay
preserved and block identity operations. Check native block/TE/chunk read alignment,
including a subsequent vanilla save, and regression-test M0 composite readback.
Verify actual 3.3 b18 placement/remove/reset callbacks; source inspection is not
proof. Existing legacy controllers receive a fresh identity on first M4 use.

Target metadata: no edit means no new stocktargets.dat. Edit/save/restart preserves
private exact variants and empty revision tombstones. Corrupt the primary with a
valid same-world backup: load plans from backup without overwriting either file;
explicit edit/save preserves backup and archives the unreadable primary. Both
invalid or an orphan/conflicting .tmp must not silently create empty plans or
overwrite evidence. These are plan-only recoveries, never inventory recovery.
Controller chunk and plan-file rollback may orphan metadata, never authorize
coordinate-based rebinding, automatic jobs or compensation. Native tests remain
deferred; 8,064 checks are automated evidence only.

## Queued native adapter and attribution checks

The adapter service is compiled; the target UI/RPC still needs integration. When
available, verify additions come from eligible visible stored items, exact variants
stay distinct and locked/in-use/unpowered/inaccessible providers disappear. Give
an actor Withdraw without Craft on a disk: stock may be visible but those items
cannot fund crafting. Backpack quantities never satisfy stock or craft ingredients.

Compare recipe alternatives and effective output/time/cost with native stats.
Check perk/output modifiers, unlocks, immediate shortages, forge materials, tools,
fuel, full/in-use queues and pending reservations. Blocked recipes remain readable;
selecting a smaller feasible batch is explicit. Preview never reserves or moves
items. Change selected station/queue structure, tools/fuel readiness or effective
recipe before confirm: require fresh review; continuous time/fuel ticks alone must
not constantly invalidate it. Reload/replace the terminal or reconnect the player:
old reviews must fail. Confirmation publishes at most one ordinary countdown.

Replace the controller during an identified countdown: cancel without consumption.
Replace a bound controller after dispatch: RSC stops tracking/collection, native
work/output stays at the station under the existing manual handling rule. Check
identity failure also fails closed without refunds or automatic requeue.

Use a copied pre-v2 save with active jobs and banked XP. v1 loads without invented
exact attribution; normal job/XP handling remains. Newly eligible jobs carry v2
world/controller/output/batch metadata at dispatch. Save/restart and compare live
queue tags, unharvested completions and owed output; no guessed total-minus-ledger
progress. Collecting into storage moves stock up and outstanding down. Taking
output by hand reduces the physical bound. Unknown legacy or in-use/unloaded work
is a warning, not a quantity. A second actor sees no private job details. Neither
own progress nor another player's plans reserve fulfillment or reduce shortage.

jobs.dat v2 is forward-only; do not load it with an older mod build or roll back
that file alone. Use the whole-save backup with its matching build to roll back.
8,098 automated checks validate pure/codec/file boundaries only. Native/Steam and
SAVE-02 acceptance remain deferred, not passed.
