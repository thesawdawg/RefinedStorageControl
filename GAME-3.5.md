# Move to game 3.5.0 b16

Completed December 26, 2026. RSC and Project Coruscant run together on 3.5.0 b16, and an
existing 3.3.0 co-op world was carried over with its storage intact.

## What changed in RSC

- Builds on Linux as well as Windows (`Tools/Build.ps1`, `Tools/Package.ps1`).
- Uses the game's own `Mods/0_TFP_Harmony`; the mod no longer ships its own `0Harmony.dll`.
- The DLL no longer contains local build paths.
- No storage, crafting, save-format or network code needed changing. Save files from 3.3 load as they are.

## What was verified in game

One session of nearly three hours: Linux host (Proton 11), one remote player, both mods.

| Check | Result |
|---|---|
| Load a 3.3 world with 6 disks, 42,317 items and a craft job in progress | Loaded; the job finished |
| Remote player joins, leaves and rejoins | Passed; both players confirmed backpacks correct |
| Remote deposits and withdrawals | 29 and 56, all completed in full |
| Terminal crafting | 7 new jobs finished, requested by both players |
| New disks, a second cabinet, moving disks between cabinets | Passed |
| Stored items against the transfer log | No sign of loss or duplication |
| RSC errors or exceptions in the host log | None |

The item comparison reads disks only. Items in connected containers explain part of the
difference, so allow for them when repeating it.

Not covered: fault injection, more than two players, and the deferred M0-M5 acceptance runs.
Those stay deferred, not passed.

## Hosting from Linux

- Add `-nosteamnetworking` to the Steam launch options. Without it the game crashed as it accepted a
  remote player's Steam connection, before login and before any RSC code for joining players runs. The
  cause is not proven. With the option, the player joined through Epic.
- Players on Windows do not need the option.
- To avoid relying on Epic, forward UDP 26900-26902 and TCP 26900 to the host. This was not tested.

## Issues found

| Issue | Status |
|---|---|
| Terminal restart records fill up at 256 and then stop recording | Not new in 3.5; first seen November 11 on 3.3. Normal transfers are unaffected. Fixed (XFER-43). Passed in game on December 28, 2026 with a simulated joined player: a world filled on the old version recorded again, and after restarts the latest reply could be claimed once only. Not yet played with a real second player |
| Heavy frame drops while riding through dense city | Closed. The owner puts it down to view distance, with the host also rendering dense city. Not proven by a repeat ride. No link to RSC found |
| Crouch and sprint toggles sometimes misread | Seen in the same session. Low frame rate can turn a sprint tap into a hold; no cause found for crouch |
| Presets, Keep stock and the Supply board say the target or terminal is unavailable | Not new in 3.5. Happened on blocks the wire tool never touched, which is normal with conduits: the game creates their tile entity only when they are wired. Fixed on `fix/unwired-block-windows`; found and checked in game with `m3-presets`, `m4-keep-stock` and `m5-supply` |
