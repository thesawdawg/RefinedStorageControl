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
- Let players connect directly instead of through Epic, which causes the
  [co-op freezes](#co-op-freezes-after-about-an-hour). The game tries a direct connection first by itself:
  1. Set a server password, because the ports are open to the internet.
  2. Open the host's firewall: `sudo ufw allow 26900/tcp` and `sudo ufw allow 26900:26902/udp`.
  3. Forward TCP 26900 and UDP 26900-26902 on the router to the host, and reserve the host's local address.
     See [the router](#the-router-and-testing-it).

### The router, and testing it

Steps as used on an AT&T fiber gateway (**Firewall**, then **NAT/Gaming**):

1. Under **Custom Services**, add one entry for each protocol: TCP 26900 to 26900 and UDP 26900 to 26902.
   **Base Host Port** is the port on the host that gets the traffic, so it is 26900 in both.
2. Back on **NAT/Gaming**, choose each entry, pick the host under **Needed by Device**, and add it.

Test from a network outside the home, while something on the host listens on the port (the hosted game
listens on TCP 26900):

| TCP result | Meaning |
|---|---|
| Connects | Forwarding works |
| Refused at once | A rule took the request to a port or device with nothing listening |
| Times out | No rule applies to that port |

- A router that sends its log to a syslog server shows unforwarded requests as drops.
- A second rule on another port, such as 26800, tells a broken entry from broken forwarding.
- UDP needs its own test: close the game, listen on 26902 on the host, send a message from outside and
  reply to it.
- On January 1, 2027 TCP 26900 was refused while a test rule on another port worked. Deleting the entries
  and adding them again fixed it. The wrong value in the old entries was not identified.

## Co-op freezes after about an hour

**Status:** solved with a direct connection, confirmed in play on January 1, 2027.

**Report:** heavy lag for both players in co-op. It stopped when the remote player left and rejoined.

**Finding:** the freezes follow the age of the Epic connection. They start 50 to 70 minutes after joining and
get worse until the player rejoins. Time the host lost to freezes, from the logs of both players:

| Connection | First 50 min | After that |
|---|---|---|
| Epic, December 26, 1st | 5 s | 99 s in 42 min |
| Epic, December 26, 2nd | 3 s | 27 s in 23 min |
| Epic, December 27, 2nd | 3 s | 27 s in 15 min |
| Epic, December 30, 1st | 4 s | 18 s in 6 min |
| Epic, December 30, 2nd | 3 s | about 5 s in 11 min |
| Epic, December 30, 3rd | 4 s | 33 s in 32 min |
| Steam, December 22 (Windows host, game 3.3) | 2 s | 3 s in 85 min |

- Zombies are not the trigger: about 50 at once caused almost no freezes on a fresh connection.
- The remote player's PC is not the cause: it kept 64 to 88 FPS on average, on a wired network.
- The mods are not a likely cause: the freezes were there before wires and monitors were added, and the
  Windows sessions used RSC too.
- Not known: why the Epic connection degrades. The host's move to Linux, game 3.5 and the switch from Steam to
  Epic all happened on the same day.

**Solution taken:** a direct connection, set up as in [Hosting from Linux](#hosting-from-linux). Direct
connections failed in all four sessions the remote player's logs cover, one of them with the Windows host, so the
router most likely needs the forwarding too.

**Confirmed:** after the router forwarding was set up, the remote player stayed on one direct connection for
3 hours 51 minutes without a rejoin. In the host's log the `INF Time:` lines, due every 30 seconds, were never
more than 5 seconds late. The host saw some short lag while moving. The remote player had none.

**If the freezes return:** check that the connection was direct. The remote player's log shows
`NET: LiteNetLib trying to connect` without `LiteNetLib: Connection failed` or `[EOS-P2PC]` lines after it. Until
it is direct again, rejoining about every 45 minutes avoids the freezes.

## Issues found

| Issue | Status |
|---|---|
| Terminal restart records fill up at 256 and then stop recording | Not new in 3.5; first seen November 11 on 3.3. Normal transfers are unaffected. Fixed (XFER-43). Passed in game on December 28, 2026 with a simulated joined player: a world filled on the old version recorded again, and after restarts the latest reply could be claimed once only. Not yet played with a real second player |
| Heavy frame drops while riding through dense city | Closed. The owner puts it down to view distance, with the host also rendering dense city. Not proven by a repeat ride. No link to RSC found |
| Co-op freezes after about an hour, gone after a rejoin | Solved by a direct connection, confirmed January 1, 2027. See [above](#co-op-freezes-after-about-an-hour) |
| Crouch and sprint toggles sometimes misread | Seen in the same session. Low frame rate can turn a sprint tap into a hold; no cause found for crouch |
| Presets, Keep stock and the Supply board say the target or terminal is unavailable | Not new in 3.5. Happened on blocks the wire tool never touched, which is normal with conduits: the game creates their tile entity only when they are wired. Fixed on `fix/unwired-block-windows`; found and checked in game with `m3-presets`, `m4-keep-stock` and `m5-supply` |
