# M6 current handoff

M6 Drone Re-Supply started November 1, 2026 on `design/storage-conduits`.
The dev-only native spike and a game-independent route approval model are built.
Production docks, shipments, Logistics UI and courier visuals are pending.
All M0-M5 native/Steam acceptance stays deferred, not passed; SAVE-02 is unchanged.

Accepted decisions: DRONE-D1..D9 in SPECS. They override the conflicting ROADMAP M6
recommendations. DRONE-01..12 stay proposed until promoted after the spike.

## Current step: waiting on the native spike

Run: [M6-TEST-GUIDE.md](M6-TEST-GUIDE.md). Code: `Source/Game/Prototypes/DockSpike.cs`,
reached by `rsc proto dock`. It stores `dockspike.dat` in the save's
RefinedStorageControl folder. Remove the code once findings are recorded.

| Question | Decides | Known from code reading only |
|---|---|---|
| Does raw ItemValue state survive a host file and restart? (S1) | Cargo format, D9 | ItemValue.Write/Read cover quality, mods, metadata and seed |
| Does placed identity survive restart but not replacement? (S2) | Dock identity | M4 pattern; unproven natively |
| When do chunks go absent, and is it safe to drain right after they return? (S3) | Drain trigger, D2 | Mutations must wait for a loaded, player-placed target |
| Does PowerManager answer for unloaded blocks? (S3) | Status display only, D6 | Not known |
| Can an offline owner's identity pass a lock and drain? (S4) | D7 | Lock checks compare stored ids; no live entity used |

The spike doesn't test digital disks. Their ACLs are id-based in pure code, and
real drain routing is built after the spike. Land claims are not consulted by
container access checks, so they are not part of draining.

## Next, once results are in

1. Record findings here; promote DRONE-01..12 with the D1..D9 amendments into SPECS.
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
approval cases. The spike still requires the in-game run described above.
