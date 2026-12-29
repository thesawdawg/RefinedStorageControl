# Conduit branch in-game test guide

**Superseded on December 28, 2026:** wires replaced conduits, see [WIRE-STATUS.md](WIRE-STATUS.md). Kept as history.

This is the experimental `design/storage-conduits` build. Asset generation and
unit tests are separate from gameplay evidence; the checks below still require
the owner to run them. EAC off, identical builds on host and clients. No console
commands are required. Use a new Creative world for the first pass.

Owner verification, October 24, 2026: the vertical-placement and flush-model
issues are confirmed fixed in game. The latest build passed 391 automated checks;
Unity verified main-model voxel dimensions and six flush connection faces.
This report does not close the separate power, migration, co-op or scale tests.

## 1. Physical storage, no wires

1. Place a **Storage Controller**, **Storage Terminal**, **Storage Interface**
   and a player-placed chest. Put the chest directly against the interface.
2. Place **Storage Conduit** blocks in continuous face-adjacent paths from the
   controller to the terminal and interface. Use separate branches if convenient.
   Conduits occupy empty block cells; they do not share walls or floor voxels.
3. Aim at a conduit or controller: E should show network status. Hold E for
   options. Shapes should form straight runs, corners and branches automatically.
4. Open the terminal. Deposit and withdraw supplies. No RSC-to-RSC wires should
   be present. A relay alone touching a chest must not register that chest.
5. Place a terminal against a controller and an interface against the terminal.
   Verify both devices join the network. Move the terminal so it touches the
   controller only diagonally and verify that the path disconnects.

## 2. Caps, breaks, loops and conflicts

Start with a supported block on the ground, then stack at least four conduits
straight upward. Add a horizontal branch at the top and a supported downward
run. Aim at the top, bottom and four sides of both conduit and every RSC device;
each should offer the correct neighboring placement cell. All RSC blocks now
override the inherited relay's non-supporting flag and use a centered 1x1x1
root collider. Normal native structural limits still apply; unsupported spans
are not made invulnerable or permanently floating.

Controllers, interface, terminal and cabinet have a 1x1x1 rendered envelope and
six centered receiving pads. Conduit arms end on +/-0.5 voxel planes. Check all
six joins for visible gaps, including top/bottom and rotated placements; confirm
the worn finish is preserved. The relay retains its compact decorative form.

1. Hold E on a conduit, choose a face toggle (world east/west/up/down/north/south).
   Cap a connected face: that link disappears, and an isolated terminal refuses
   storage access. Reopen the face: the path restores.
2. Repeat after rotating the placed conduit. Face labels always refer to world
   axes; the displayed arms and caps must agree with actual membership.
3. Build an alternate path around a break. Destroy one side of the loop: the
   terminal still works. Break the final path: it disconnects immediately.
4. Create a second controller network. Ordinary local placement that would join
   both must fail. An already-present conflict (including a concurrent remote
   edit) must show Conflict and deny transfers. Remove/cap the bridge to recover.
   No block destruction or automatic item refunds are used to resolve a race.
5. Confirm pickup still requires your vanilla land claim. A loaded cabinet must
   still refuse pickup. Destruction behavior is otherwise unchanged.

## 3. Advanced controller and real wattage

1. Build a separate advanced network: one **Advanced Storage Controller**, one
   interface, one terminal, one drive cabinet and conduit paths. Insert a disk.
2. Use the vanilla wire tool to connect generator/battery power to the advanced
   controller only. RSC-to-RSC wires and wires into conduit must be rejected.
3. With enough generation, the controller/conduit Inspect reports **20 W**:
   10 controller + 2 interface + 3 terminal + 5 cabinet. Verify the source's
   actual native power usage, not only the RSC tooltip. Conduit/relay adds 0 W.
4. Add a second interface: expect **22 W** at the source. Remove it: expect 20 W.
   Include a supply-limited case crossing the threshold in each direction;
   insufficient supply must prevent access until native power is reallocated.
5. Shut off power during a terminal crafting countdown: cancel with no consumed
   ingredients. Shut it off after dispatch: native work continues normally and
   collection waits. Restore power and collect each output once.
6. Repeat source checks with battery-only, solar and generator-to-battery wiring,
   plus an earlier competing vanilla load on the same electrical source. No stale
   allocation may leave an unpaid RSC component accessible.

## 4. Reload and unloaded paths

1. Save/exit/reload with a capped face. The mask, world connection mode and stock
   must survive. Reopen the cap and recheck transfers.
2. Extend a path into a distant chunk, leave that area and inspect status.
   When necessary path/frontier chunks are missing, expect an unverified-path
   message and denied access, not remote storage access from cached topology.
3. Return and reload those chunks: valid access should recover. This first build
   intentionally requires loaded paths; it introduces no permanent keepalive.
4. Compare disk totals and exact equipment variants before and after repeated
   breaks/reloads. Conduits themselves store no inventory.

## 5. Existing-world conversion (backup copy only)

1. Close the game and copy the **whole save** to a backup. Keep a compatible
   legacy build for restoration. Test conversion on a disposable copy first.
2. Load a prior RSC save: wires must still work, and Inspect reports legacy mode.
3. Finish all terminal jobs/countdowns. Build conduit paths connecting every
   existing device to exactly one controller. Load every old RSC network.
   Conduits remain inert for data until conversion.
4. As the local host, hold E on a controller and choose **Preview conduit
   conversion**. Disconnected devices, conflicts, active jobs and known unloaded
   legacy devices must block it.
5. After successful preflight, choose **Confirm world conversion** within 30
   seconds. This changes the entire world's mode, not just this controller.
   It detaches RSC data wires and preserves vanilla controller power inputs.
6. Inspect actual source wattage, transfers and disk ownership/contents. Clean
   save/reload and verify obsolete wires do not reappear or double-charge.
7. Rollback means restoring the complete pre-conversion backup. Do not toggle
   settings or restore only connections.dat after changing inventories.

Conversion cannot discover never-wired, unloaded devices in this first loaded
index. Inspect all your bases before conversion; load them all or use a new
world. Crash-atomic migration is not promised. Corrupt connections.dat should
recover from its .bak or block access; it must not silently choose a new mode.

## 6. Actual co-op and scale

- Two real clients place/cap/break paths concurrently; both see the same results.
  Capping requests use the expected old mask, so retrying a stale request must
  not toggle the face twice. Native placement races may safely surface Conflict.
- Verify claim restrictions on cap changes, source permissions, terminal reach,
  last-stack contention and disk ACL revocation. No conduit action grants access.
- Convert as host with a connected client; its connection mode must update.
- Measure 100/500/1,000 conduit runs with the normal 24-interface benchmark;
  these are stress sizes, not a supported limit. Record frame time and join/load
  costs, especially native powered tile-entity overhead per conduit.
- Re-run P2/P3 acceptance for routing, destruction and native crafting.

Record host, remote-client and performance results independently. Do not treat
the pure graph's 1,000-segment test as evidence of in-game performance.
