# M6 current handoff

M6 Drone Re-Supply started November 1, 2026 on `design/storage-conduits` and
continues on `feat/m6-drone-resupply`.
The dev-only native spike and a game-independent route approval model are built.
Production docks, shipments, Logistics UI and courier visuals are pending.
All M0-M5 native/Steam acceptance stays deferred, not passed; SAVE-02 is unchanged.

Accepted decisions: DRONE-D1..D9 in SPECS. They override the conflicting ROADMAP M6
recommendations. DRONE-01..12 stay proposed until promoted after the spike.

## Native spike: done December 28, 2026

Run in the real game, 3.5.0 b16 under Proton, with the scripted suites of the
separate test kit (`m6-cargo`, `m6-unloaded`, `m6-access`) in throwaway worlds.
Every restart closed and reopened the game.

| Question | Result | Decides |
|---|---|---|
| Does raw ItemValue state survive a host file and restart? (S1) | Yes. A 137-round stack and a worn quality 4 pistol with a laser sight came back byte-identical, once each | D9: raw bytes are a safe cargo format |
| Does placed identity survive restart but not replacement? (S2) | Yes. Same ID after restart; a new controller in the same spot got a new ID | The M4 pattern works for docks |
| When do chunks go absent? (S3) | Within one second of teleporting 2,500 blocks away. A drain was refused and the cargo kept | D2 |
| Is it safe to drain right after they return? (S3) | Yes, after three ready seconds. The stack arrived once and was still there once after a restart | D2 drain trigger |
| Does PowerManager answer for unloaded blocks? (S3) | Yes. It still read powered after two minutes away | D6: status can be shown remotely |
| Can an offline owner's identity pass a lock and drain? (S4) | Yes for the box's owner; a stranger was refused at both access and capture | D7 |

Limits: S4 used a made-up offline player identity on a box the test kit locked.
A real second player with a password was not tested. Travel on foot or by vehicle,
crashes and dedicated servers were not tested either.

The spike code (`Source/Game/Prototypes/DockSpike.cs`, `rsc proto dock`) stays until
the real dock replaces it, because the suites use it. Then remove it.

The spike doesn't test digital disks. Their ACLs are id-based in pure code, and
real drain routing is built after the spike. Land claims are not consulted by
container access checks, so they are not part of draining.

## Next

1. Promote DRONE-01..12 with the D1..D9 amendments into SPECS.
2. Pure core in `Source/Logistics`: dock/route/shipment models, the custody state
   machine, cargo eligibility, RSCF file format and tests.
3. Local freight: dock block, staging, pairing, buffer, drain, recall and recovery.
4. Remote freight: distance/time, unloaded handling, power and destruction.
5. Player workflow: Logistics UI, manifests, visuals, recipes, costs and test guide.

## Route approval foundation

`Source/Logistics/DockRouteApproval.cs` binds an approval ID to one world and
one ordered pair of placed dock IDs. Matching rejects reversed routes, replaced
docks, foreign worlds and superseded approval IDs. The game adapter will need
to resolve the current approval and verify on-site pairing authority. The model
has no inventory or game dependencies, so it can be validated before the spike.

## Validation

The route approval build passes 8,800 automated checks, including 11 new route
approval cases. The native spike results are above.
