# M6 test guide: Drone Dock

About 15 minutes, no console needed. Use a new Creative world or a copy, not your real save. Steps marked
**2P** need a second player with the same build.

With the private test kit, `suites/m6-dock-feel.json` builds both bases and walks you through most of steps
1 to 3; end each turn with `tk done` in the F1 console.

The scripted tests already checked that items arrive exactly, once, and survive a restart. This guide is
for what only a person can judge.

## 1. Build it

1. Place a powered advanced controller, storage, and a Drone Dock joined by wires. Put ammo, a modded
   weapon and gas cans in storage.
2. Walk at least 200 blocks away. Place a second dock beside a storage box and wire it to a generator.
3. Press E on the second dock, open **Setup**, name it, and click the first dock under
   **Accept deliveries from**.

Look for: does the drone sit properly on the dock? Is it clear what to do next?

## 2. Send

1. At the first dock, open **Send**. Click items to load them, click one in the courier bay to put it back.
2. Try Search, an Amount, and one of your loadouts.
3. Click the destination, then **Launch**. Close the window and watch the drone leave.
4. Launch again and stand at the destination to watch it land.

Look for: long item names, whether the four columns read well at your screen size, whether distance, time
and fuel feel fair, and whether the take-off looks right.

## 3. Change your mind

1. Launch and press **Cancel** before it leaves. Everything goes back to the courier bay.
2. Launch and press **Recall** in the air. The cargo comes home; the fuel is spent.
3. Try to pick up a dock that holds cargo. It should refuse and say why.

## 4. Two players (2P)

1. Your friend opens your dock. They should see only who owns it.
2. Allow them under **Setup**. They load and send something.
3. Become allies. Your friend accepts deliveries from your dock at their own dock. Send them something
   while they are away from it, and again while they are offline.
4. Both watch one take-off and one landing.
5. Both open the map (M). Before step 2 your friend must not see your dock in the Waypoints list; after it they
   must. Rename the dock: the name changes on both maps within seconds. Remove their access: it goes from theirs.

Look for: anything they can see or take that they should not, and drones that look different on the two
screens.

## Report

Tell me what felt wrong and which values to change. All numbers are in `Settings.xml`, and the fuel item
and recipe are in `Config/`. If items go missing, send the log and do not save over the world.
