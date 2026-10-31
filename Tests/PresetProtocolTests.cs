using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Routing;
using static Harness;

internal static class PresetProtocolTests
{
    public static void Run()
    {
        var id = Guid.NewGuid(); var preview = Guid.NewGuid();
        foreach (PresetAction action in Enum.GetValues(typeof(PresetAction)))
        {
            var q = new PresetRequest { Action = action, Preset = id, Revision = 3, Preview = preview, Name = "Ammo", Page = 12 };
            var copy = PresetRequest.Read(q.Encode());
            Check(copy.Action == action && copy.Preset == id && copy.Revision == 3 && copy.Preview == preview && copy.Name == "Ammo" && copy.Page == 12,
                "Preset action roundtrip preserves scope/revision/paging: " + action);
        }
        Reject<InvalidDataException>(() => new PresetRequest { Action = PresetAction.Apply }.Encode(), "Apply cannot omit its reviewed ticket.");
        Reject<InvalidDataException>(() => new PresetRequest { Action = PresetAction.Replace, Preset = id }.Encode(), "Replace requires a saved revision.");
        Reject<InvalidDataException>(() => new PresetRequest { Action = (PresetAction)99 }.Encode(), "Unknown actions are refused.");
        Reject<InvalidDataException>(() => new PresetRequest { Name = new string('x', 41) }.Encode(), "Request text is bounded before sending.");
        Reject<InvalidDataException>(() => new PresetRequest { Page = 4096 }.Encode(), "Page starts stay inside hard name bounds.");
        var bytes = new PresetRequest().Encode();
        Reject<Exception>(() => PresetRequest.Read(bytes.Take(10).ToArray()), "Truncated requests cannot enter the native dispatcher.");
        Reject<InvalidDataException>(() => PresetRequest.Read(bytes.Concat(new byte[] { 0 }).ToArray()), "Trailing request bytes are refused.");
        // At most 48 KiB per full rule. These compact explicit names fit without truncation.
        var rule = new RoutingRule(10, FilterMode.Allow, Enumerable.Range(0, 4096).Select(i => "i" + i.ToString("D4")));
        var seen = new System.Collections.Generic.List<string>();
        for (int start = 0; start < 4096; start += PresetView.PageSize)
        {
            var v = new PresetView { Available = true, Selected = id, Preview = preview, CanApply = true, Clipboard = true, Page = start,
                Presets = new[] { new PresetSummary { Id = id, Revision = 3, Name = "Ammo", Priority = 10, Mode = FilterMode.Allow, Names = 4096 } },
                Before = PresetPage.From(rule, start), After = PresetPage.From(RoutingRule.Overflow, start) };
            var encoded = v.Encode(); var copy = PresetView.Read(encoded);
            Check(encoded.Length < PresetWire.MaxBytes && copy.Preview == preview && copy.CanApply && copy.Page == start
                && copy.Before.Total == 4096 && copy.After.Total == 0, "Before/after page retains exact review totals without uploading a full rule.");
            seen.AddRange(copy.Before.Names);
        }
        Check(seen.SequenceEqual(rule.Names), "Paging exposes every explicit selection exactly once, including the final short page.");
        var maximum = new PresetView { Available = true, Selected = id, Presets = Enumerable.Range(0, 20).Select(i => new PresetSummary {
            Id = i == 0 ? id : Guid.NewGuid(), Revision = 1, Name = new string('x', 38) + i.ToString("D2"), Priority = 100, Mode = FilterMode.None }).ToArray(),
            Before = new PresetPage { Priority = 1, Total = 12, Mode = FilterMode.Block, Names = Enumerable.Range(0, 12).Select(i => new string('\u4e00', 250) + i.ToString("D2")).ToArray() },
            After = new PresetPage { Priority = 100, Total = 12, Mode = FilterMode.Allow, Names = Enumerable.Range(0, 12).Select(i => new string('\u4e00', 250) + i.ToString("D2")).ToArray() } };
        Check(maximum.Encode().Length < 24000 && PresetView.Read(maximum.Encode()).Presets.Length == 20, "Maximum summaries and long Unicode page names fit comfortably inside the message cap.");
        maximum.Before.Names = maximum.Before.Names.Reverse().ToArray();
        Reject<InvalidDataException>(() => maximum.Encode(), "Unsorted review data is refused instead of disguising differences.");
        var invalid = new PresetView { Available = true, CanApply = true };
        Reject<InvalidDataException>(() => invalid.Encode(), "A frame cannot enable Apply without a preview.");
        invalid.Preview = preview; invalid.Consumed = true;
        Reject<InvalidDataException>(() => invalid.Encode(), "Consumed confirmation cannot enable Apply.");
        invalid.Consumed = false; invalid.Stale = true;
        Reject<InvalidDataException>(() => invalid.Encode(), "Stale confirmation cannot enable Apply.");
        Reject<InvalidDataException>(() => new PresetView { Preview = preview, CanApply = true }.Encode(), "Unavailable target frames cannot enable Apply.");
        var boolBytes = new PresetView().Encode(); boolBytes[32] = 2;
        Reject<InvalidDataException>(() => PresetView.Read(boolBytes), "Noncanonical flags cannot alter review state.");
        Reject<InvalidDataException>(() => PresetView.Read(new byte[PresetWire.MaxBytes + 1]), "Oversized frames are refused before allocation of row counts.");
        var incomplete = new PresetView { Before = new PresetPage { Total = 4, Names = new[] { "wood" } } };
        Reject<InvalidDataException>(() => incomplete.Encode(), "Review pages cannot silently omit explicit selections.");
        var seq = new TransferRequestSequence(); var epoch = Guid.NewGuid();
        Check(seq.TryAccept(epoch, 1) && !seq.TryAccept(epoch, 1) && seq.TryAccept(epoch, 2), "Connection sequence admits each metadata command once across window changes.");
    }
}
