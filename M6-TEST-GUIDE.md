# M6 native spike guide

This answers engine questions before the shipment and custody design is locked.
It tests no player feature: there is no dock block, Logistics UI or courier yet.
Use a **new Creative world or a backed-up copy**, not a real save.

Allow about 20 minutes. S1-S3 and S5 work alone. S4 is the most important check
and needs a second player on a separate Steam account.

Open the console with F1. All commands run as the host. Close the game before
reinstalling. Results are in `%AppData%\7DaysToDie\logs\output_log_client__*.txt`
(newest file); search for `[RSC] dock` or just send me the file.

## Setup

1. Start the world with `RefinedStorageControl_Dev` installed.
2. Place a controller and power it (`rsc proto look` shows the coordinates of the
   block you face).
3. Place a storage box close by, unlocked. Put in one stack of ammo in slot 0 and
   one modded, damaged weapon in slot 1.
4. Bind them. Replace the coordinates with yours:
   ```
   rsc proto dock bind <controller x y z> <box x y z>
   ```

## S1: exact cargo in a host file

1. Run `rsc proto dock capture 0`, then `rsc proto dock capture 1`. Note both `hash` values.
2. Check that the slots are empty in the box.
3. Save and quit to the menu, then load the world again.
4. Run `rsc proto dock status`. **Expect:** two stacks with the same hashes.
5. Run `rsc proto dock drain`. **Expect:** the log shows `exactBytes=True` for each stack.
6. Open the box. **Expect:** same ammo count, and the weapon has the same quality,
   durability and mods.

## S2: dock identity (uses a controller as a stand-in)

1. Run `rsc proto dock status`. **Expect:** `id=same`.
2. Restart the world and run it again. **Expect:** `id=same`.
3. Break the controller, place a new one in the same spot, and run it again.
   **Expect:** `id=CHANGED`, proving a replacement doesn't inherit the identity.
4. Rebind so later steps start clean: run the `bind` command again.

## S3: arrival at an unloaded base

1. Capture a stack with `rsc proto dock capture <slot>`, then run `rsc proto dock drainonload`.
   The box is loaded, so this drains within seconds. Check the box, then capture again.
2. Run `rsc proto dock watch`.
3. Travel far away (`teleport <x> <y> <z>` at least 2,000 blocks). Wait 2 minutes.
   Run `rsc proto dock status`. **Record:** do `controllerChunk` and `targetChunk`
   go `absent`, how long does that take, and does `power` still read a value?
4. While away, run `rsc proto dock drain`. **Expect:** `held: target chunk absent`, no item change.
5. Run `rsc proto dock drainonload`, then travel back. **Expect:** the log shows
   `drainonload: drained` after arrival and the item is in the box.
6. Save, restart and check the box. **Expect:** the item is there exactly once.

## S4: drain with the owner offline (second player)

1. Have the second player join, place a lockable storage box, put a stack in
   slot 0, lock it with a password, and close it.
2. Host: run `rsc proto dock players` and copy that player's ID.
3. Host: bind with their ID:
   ```
   rsc proto dock bind <controller x y z> <their box x y z> <their id>
   ```
4. Host: `rsc proto dock capture 0`, then `rsc proto dock status`.
   **Expect:** `ownerOnline=True access=True ownerIsThisMachine=False`.
5. The second player logs out. Host: `rsc proto dock status`.
   **Expect:** `ownerOnline=False access=True`.
6. Host: `rsc proto dock drain`. **Expect:** `drained ... ownerOnline=False`.
7. The second player rejoins and opens the box. **Expect:** the item is there and intact.

Denied case, which works alone too:

1. Lock a box with a stack in slot 0 and close it. The buffer must be empty.
2. Run the `bind` command with that box and `stranger` as the last argument.
3. Run `rsc proto dock status`. **Expect:** `access=False`.
4. Run `rsc proto dock capture 0`. **Expect:** `rejected: owner denied by the target's lock`.

`debugMenu=True` can make the host's own identity pass any lock, so only trust
access results for your own identity with the debug menu off. S4 isn't affected.

## S5: clean up

Empty the buffer with `rsc proto dock drain`, then run `rsc proto dock reset`.

## What to send back

Send the log file, and say which steps did not match. For S3 step 3, the time to
`absent` is useful even if everything else passes. If you can't run S4, say so:
draining would stay unproven for offline owners, and I'd make the design hold
cargo until the owner is back.
