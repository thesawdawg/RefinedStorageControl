# M1 first increment: Inspect and device names

No console commands are needed. Automated evidence: 411 checks pass, mod builds,
and XML validates. Gameplay results below are still pending. This covers the
first increment; the terminal Network panel, container aliases, provider status
rows and transfer summaries are not built yet.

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
