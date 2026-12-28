# Beacon-Pad test guide

About 10 minutes, no console needed. Use a new Creative world or a copy, not your real save. Steps marked
**2P** need a second player with the same build. With the private test kit, `suites/beacon-feel.json` builds
the base and walks you through steps 1 to 3.

The scripted tests already checked that items arrive exactly, once, and survive a restart.

## 1. Call

1. Build a Drone Dock on a powered advanced network with ammo, a weapon and gas cans in storage.
2. Walk at least 200 blocks away and place a Beacon-Pad. Press E on it and click the dock.
3. Order a few items. Try Search, an Amount and a loadout. Press **Call drone** and watch it land.

Look for: is it clear what to do, are the wait and the gas fair, does the landing look right?

## 2. Send home

1. Press E: the box opens. Take your order and put other things in. Lock one slot.
2. Hold E, open **Call a drone** and press **Send home**.
3. Call an empty drone, put something in, and leave it alone. It should go home after ten minutes.

Look for: is it clear that everything in unlocked slots flies home?

## 3. Pack up

1. Try to pick the pad up with something in its box. It should refuse and say why.
2. Empty it and pick it up, outside any land claim. Place it somewhere else.
3. Call a drone, then press **Cancel** before it leaves, or **Recall** in the air.

## 4. Two players (2P)

1. Your friend tries to open your pad. It should be locked until you give them the code or unlock it.
2. Allow your friend at your dock. They place their own pad and call its drone.
3. Your friend tries to pick up your pad. It should refuse.
4. Call from two pads to the same dock. The second should say that the drone is out.
5. Both watch one landing and one take-off.

Look for: anything they can see or take that they should not.

## Report

Tell me what felt wrong and which values to change. The numbers are in `Settings.xml`. If items go missing,
send the log and do not save over the world.
