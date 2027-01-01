using System.IO;
using System.Linq;
using RefinedStorageControl.View;
using static Harness;

internal static class StationTests
{
    public static void Run()
    {
        var marks = new StationMarks();
        marks.Paused.Add(1, "forge", 7);
        marks.Paused.Add(2, "forge", 7);
        marks.Paused.Add(3, "forge", 7);
        marks.AutoOff.Add(1, "forge", 7);
        marks.PutOut.Add(4, "campfire", 7);
        byte[] saved = Save(marks);
        var loaded = StationMarks.Read(new BinaryReader(new MemoryStream(saved)));
        Check(marks.Dirty && !loaded.Dirty && Save(loaded).SequenceEqual(saved) && loaded.Paused.Has(2) && loaded.AutoOff.Has(1) && loaded.PutOut.Has(4),
            "What players chose for stations survives a save.");
        Reject<IOException>(() => StationMarks.Read(new BinaryReader(new MemoryStream(saved, 0, saved.Length - 1))), "A cut station file is refused.");

        // The terminal is gone. Another one reaches 2, nobody can see 3, and a workbench stands where 4 was.
        string At(long station) => station == 4 ? "workbench" : "forge";
        Check(loaded.Tidy(At, station => station == 3, (terminal, station) => true, station => station == 2 ? 8 : (long?)null).SequenceEqual(new long[] { 1 })
            && !loaded.Paused.Has(1) && loaded.Paused.Has(2) && loaded.Paused.Has(3) && !loaded.AutoOff.Has(1) && !loaded.PutOut.Has(4),
            "Without a terminal a forge smelts again, unless another terminal reaches it or nobody can tell.");

        var view = new StationView { Ready = true, Message = "ok", Stations = Enumerable.Range(0, StationView.MaxStations).Select(i => new StationRow
        {
            Id = i, Burns = true, CanSmelt = true, AutoOff = i % 2 == 0, Reading = new MachineReading { Block = "chemistryStation", Station = true, Item = "resourceForgedIron",
                Metals = Enumerable.Range(0, 8).Select(m => new MonitorLine("unit_metal" + m, 9)).ToArray() }
        }).ToArray(), Inside = new StationInside { Id = 7, TakesOrders = true, Fuel = Stacks(3), Raw = Stacks(3), Output = Stacks(12), Stock = Stacks(StationInside.MaxStock),
            Orders = new[] { new StationOrder { Item = "resourceForgedIron", Count = 3, Seconds = 9 } } } };
        byte[] sent = view.Encode();
        Check(StationView.Read(sent).Encode().SequenceEqual(sent), "A full list of stations with the content of one fits into one message.");
        byte[] asked = new StationRequest { Action = StationAction.Smelting, Station = 5, On = true }.Encode();
        Check(StationRequest.Read(asked).Station == 5, "A station request survives being sent.");
        var load = StationRequest.Read(new StationRequest { Action = StationAction.Load, Station = 5, Shown = 6, Part = StationPart.Raw, Count = 50, Item = new byte[] { 1, 2 } }.Encode());
        Check(load.Shown == 6 && load.Part == StationPart.Raw && load.Count == 50 && load.Item.SequenceEqual(new byte[] { 1, 2 }), "So does what to load.");
        Reject<InvalidDataException>(() => StationRequest.Read(new StationRequest { Action = StationAction.Collect, Count = -5 }.Encode()),
            "Nobody can collect less than nothing.");
        asked[0] = 99;
        Reject<InvalidDataException>(() => StationRequest.Read(asked), "An unknown station request is refused.");
    }

    private static StationStack[] Stacks(int count) => Enumerable.Range(0, count).Select(i => new StationStack { Item = new byte[60], Count = i }).ToArray();

    private static byte[] Save(StationMarks marks)
    {
        using (var stream = new MemoryStream())
        {
            marks.Write(new BinaryWriter(stream));
            return stream.ToArray();
        }
    }
}
