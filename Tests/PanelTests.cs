using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.View;
using static Harness;

internal static class PanelTests
{
    public static void Run()
    {
        var board = new PanelBoard();
        var yard = board.Create(" Yard ", 7);
        var gate = board.Create("Gate", 7);
        Reject<InvalidOperationException>(() => board.Create("yard", 7), "Two groups cannot have one name.");
        Reject<InvalidOperationException>(() => board.Rename(gate, "  "), "A group needs a name.");
        board.Put(1, "light", yard);
        board.Put(1, "light", gate);
        board.Put(2, "turret", gate);
        Check(yard.Members.Count == 0 && board.GroupOf(1) == gate, "A device is in one group at most.");

        board.SetMode(gate, GroupMode.Night);
        Check(gate.Done == null && gate.WantsOn(true) && !gate.WantsOn(false), "A night group is on at night only, and is switched at once.");
        board.SetDone(gate, true);
        board.Hold(2, PanelHold.NoPower, "turret", 7);
        board.Hold(3, PanelHold.NoPower, "bladeTrap", 7);
        board.Hold(5, PanelHold.NoSmelting, "forge", 7);
        board.Await(4, true);

        byte[] saved = Save(board);
        var loaded = PanelBoard.Read(new BinaryReader(new MemoryStream(saved)));
        Check(Save(loaded).SequenceEqual(saved) && loaded.Holds(2, PanelHold.NoPower) && loaded.Holds(5, PanelHold.NoSmelting) && loaded.GroupOf(2).Done == true && loaded.Waiting[4], "Groups and what is off survive a save.");
        Reject<IOException>(() => PanelBoard.Read(new BinaryReader(new MemoryStream(saved, 0, saved.Length - 1))), "A cut file is refused.");

        // 3 was replaced by another block. 2 was destroyed, so it is not held off when it is rebuilt, but stays in its group.
        string At(long device) => device == 1 ? "light" : device == 3 ? "dartTrap" : null;
        Check(loaded.Tidy(At, device => device == 5, panel => false, (panel, device) => false, device => null).Length == 0 && !loaded.AnyOff && loaded.Holds(5, PanelHold.NoSmelting) && loaded.Get(gate.Id).Members.Count == 2,
            "A destroyed device keeps its group, nothing holds a new one off, and one that is out of sight is left alone.");
        Check(board.Tidy(d => d == 2 ? "turret" : d == 5 ? "forge" : "bladeTrap", d => false, panel => true, (panel, device) => true, device => device == 3 ? 8 : (long?)null)
                .SequenceEqual(new[] { (2L, PanelHold.NoPower), (5L, PanelHold.NoSmelting) })
            && board.Holds(3, PanelHold.NoPower) && !board.Holds(2, PanelHold.NoPower), "Without its panel a device works again, unless another panel reaches it.");
        Check(board.Get(yard.Id) == null && board.Get(gate.Id) == gate, "Only an empty group goes with its panel.");

        var view = new PanelView { Ready = true, Message = "ok", Groups = new[] { new PanelGroup { Id = 1, Name = "Yard", Mode = GroupMode.Day } },
            Devices = Enumerable.Range(0, PanelView.MaxDevices).Select(i => new PanelDevice { Id = i, Block = "block" + i % 9, Kind = PanelKind.Trap, On = true,
                Fire = i == 3 ? new PanelFire { State = MachineState.Working, Item = "x", Fuel = 9, CanSmelt = true } : null }).ToArray() };
        byte[] sent = view.Encode();
        Check(PanelView.Read(sent).Encode().SequenceEqual(sent), "A full list survives being sent.");
        byte[] asked = new PanelRequest { Action = PanelAction.Create, Text = "Yard" }.Encode();
        Check(PanelRequest.Read(asked).Text == "Yard", "A request survives being sent.");
        asked[0] = 99;
        Reject<InvalidDataException>(() => PanelRequest.Read(asked), "An unknown request is refused.");
    }

    private static byte[] Save(PanelBoard board)
    {
        using (var stream = new MemoryStream())
        {
            board.Write(new BinaryWriter(stream));
            return stream.ToArray();
        }
    }
}
