# M1: Inspect, device names and terminal Network diagnostics

No console commands are needed. Automated evidence: 421 checks pass, mod builds,
and XML validates. Gameplay results below are still pending. This covers the first two increments. Container aliases and aggregate transfer
summaries remain unimplemented.

## Install and setup

1. Close the game. Build/install with `pwsh ./Tools/Build.ps1 -Install` if needed,
   then restart with EAC off. All co-op participants need the updated build.
2. Use a disposable Creative save or back up the whole existing save. Node data
   writes format v2 after this update; older DLLs cannot read v2. Existing v1
   files load with priorities/filters intact and empty names.
3. Place a controller, conduit, relay, interface, terminal and drive cabinet in
   one connected network. Place a player storage container touching the
   interface. Use an advanced controller and vanilla generator/battery input
   for power tests. Keep a second disconnected conduit nearby.

## Open Inspect and check network status

1. Press E on the controller, relay and conduit. Each opens Inspect. For the
   terminal, interface and cabinet, **hold E and choose Inspect**; normal E still
   opens their usual storage/settings window.
2. Check the block type/location, connection mode, controller name/location and
   device totals. These are device counts, not stock/provider totals. A relay
   still cannot attach storage by itself.
3. Inspect the disconnected conduit: expect Disconnected. Toggle one of its
   ports through hold-E, inspect again and check the capped-face list.
4. Break a path, reopen or press Refresh status, and check the disconnected
   reason. Restore the path and refresh. No automatic status polling is added.
5. Switch off the advanced network's power, then inspect a nearby device and
   refresh. Expect a power reason and useful controller details. Normal terminal
   storage access must still fail. Restore power and refresh after allocation.
6. If testing a legacy save, inspect an unwired device. It must show disconnected
   without errors. Inspection must not trigger conduit conversion.
7. Where reproducible on a disposable save, test a conflicting component and an
   unloaded conduit frontier. Expect an actionable conflict/unavailable reason,
   never usable inventory access. Previously accepted conduit power/migration
   tests remain separate.

## Rename, reset and save

1. Where vanilla permits building, inspect the controller. Enter `Main Base`,
   choose Rename, and inspect another connected device. Its controller field
   should show Main Base and coordinates.
2. Rename an interface `Ammo Wall` and optionally give another device the same
   name. Duplicates are permitted. Leading/trailing spaces are trimmed.
3. Try an empty name, more than 40 characters and `[FF0000]Hidden` or `<b>Name</b>`.
   Expect rejection and the previous saved name. Default name is the explicit
   action for clearing a label.
4. Change the named interface's priority and filter in its usual settings UI.
   Reopen Inspect: its name must remain. Authorized users also see its priority,
   filter mode and selected-name count. Contents are not part of Inspect.
5. Exit normally, reload, and verify names, priorities and filters persisted.
6. Use Default name. The title falls back to localized block name + coordinates;
   priority/filter settings must remain unchanged.
7. Name a device, pick it up under vanilla claim rules and replace it. The name
   must not return. Repeat with destruction/replacement; existing routing/filter
   destruction rules still apply, but the old label must be gone.

## Permissions and actual co-op

1. Use an independent remote client. In unclaimed space, native building permits
   renaming. In a protected claim where that client cannot build, Inspect stays
   available but rename controls are hidden; any stale Rename must fail.
2. Put a disk owned by player A into a cabinet. Player B with no Configure on
   that disk must not see its custom cabinet label or rename controls.
3. Give B Configure and native build permission. Refresh: renaming becomes
   available. Insert another disk B cannot configure: refresh hides renaming
   and the cabinet's private label again. Restore permissions on every disk and
   verify renaming works. No owner/allowlist or stored-item details should appear
   in this window.
4. Leave B's Inspect open, revoke Configure or claim access as A, then click
   Rename as B. The host must reject it and return the current redacted view.
5. Open/close Inspect rapidly across two different blocks, refreshing several
   times. Delayed replies must not populate another block's window. Walking out
   of reach and refreshing or renaming must fail without editing any name.

Record host and real-client results separately. Unit tests do not establish
native UI behavior, remote permission enforcement or transport timing. Deferred
M0 item-loss/co-op/benchmark checks are still required before bulk M2 features.

## Terminal Network panel

1. Press E at a terminal. Confirm Storage, Craft and Network tabs. Check ordinary
   storage and a known manual craft still work when selecting those tabs.
2. Select Network -> Devices. Expect localized/saved names, positions, controller
   status and authorized interface/cabinet settings. Add enough devices for more
   than six rows, then test both paging arrows. A node is not a storage provider.
3. Keep the terminal open, break a branch (using another player or a reachable
   build/remove action), then Refresh. Disconnected should list the previously
   observed node kinds/positions. It must not preserve private names or stock.
   Restore the branch and refresh: the entries disappear. Tab changes retain
   history; closing/reopening the terminal clears it.
4. Select Providers. A container touching two interfaces must appear only once,
   with the same serving interface/filter/priority that routing uses. Each disk
   has its own slot row. Provider totals include restricted providers; quantities
   and variants are separate per-provider withdrawable counts.
5. Have another real player keep a native container open. Refresh Providers:
   expect In use with no quantities. Storage should omit that provider's stock.
   Close it and refresh: counts return. If native slot locks are available, lock
   a nonempty slot and check it no longer contributes withdrawable stock.
6. Apply an Allow filter to an interface, hold an excluded item, reopen terminal
   -> Network -> Providers and Refresh. Expect Filtered. Already stored accessible
   contents must remain withdrawable from Storage. Hold an accepted item and
   repeat. The item used for the probe is shown in the summary.
7. Fill a container, leaving only a partial stack of item A. Holding A should
   report room; holding a different item B should report Full for held item.
   Fill A's remaining stack room and check both probes report full. Empty an
   unlocked slot, refresh and check deposit readiness returns. A full disk should
   report full too; no items move during any diagnostic probe.
8. Revoke native container access or disk Withdraw and Refresh. No private stock
   counts, owners or private cabinet label should appear. A disk with only
   Deposit may show filter-probe results but must reveal no stock or capacity.
   Revoke Configure while retaining Withdraw and confirm private cabinet names
   and configuration details are redacted while permitted quantities remain.
9. Cut advanced power and Refresh. The panel still shows connection/controller
   information, while Providers reveals no usable stock. Switch to Storage and
   verify transfers are denied. Restore power, refresh and verify recovery.
10. With a real client, rapidly page/change tabs, close/reopen another terminal,
    and walk out of reach before refreshing. No stale response should populate
    another session or restore private provider details.
11. If scale-testing a component larger than 512 nodes, expect an incomplete
    history notice and disabled provider inspection. It must not infer that
    unreported nodes were removed or change the actual transfer cap. Benchmark
    cost independently; passing graph tests is not runtime performance evidence.

Diagnostic snapshots refresh on open/actions, not continuously. No provider
inspection is performed per frame while Network is selected. Actual containers
and disks remain authoritative, and every later transfer rechecks current access.
