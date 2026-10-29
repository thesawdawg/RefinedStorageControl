using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Storage;
using static Harness;

internal static class DiskItemAllocationTests
{
    public static void Run()
    {
        var native = new[] { "resourceParts", "modMaster", "modBarrel", "modBrake", "modSilencer", "modLaser", "modFlashlight", "modScope" };
        var disks = new[] { "rscDisk1k", "rscDisk10k", "rscDisk100k", "rscDisk250k", "rscDisk500k", "rscDisk1m" };
        var xmlOrder = new List<string>(native.Take(1).Concat(disks).Concat(native.Skip(1)));
        var before = Assign(native, new Dictionary<string, int>());
        var broken = Assign(xmlOrder, new Dictionary<string, int>());
        Check(before["modLaser"] == broken["rscDisk500k"], "Original XML order reproduces disk/modifier id collision for an unmapped saved modifier.");
        Check(DiskItemAllocation.Defer(xmlOrder, n => n) == 6, "All six unmapped disk definitions are deferred.");
        var fixedIds = Assign(xmlOrder, new Dictionary<string, int>());
        Check(native.All(n => fixedIds[n] == before[n]), "Native item and modifier ids match the no-RSC baseline after deferral.");
        Check(disks.All(n => fixedIds[n] > native.Max(v => fixedIds[v])), "New disks allocate after native modifiers without hardcoded ids.");
        Check(xmlOrder.Skip(native.Length).SequenceEqual(disks), "Relative disk order stays deterministic.");
        var first = xmlOrder.ToArray(); DiskItemAllocation.Defer(xmlOrder, n => n);
        Check(first.SequenceEqual(xmlOrder), "Repeated allocation preparation cannot reorder identities again.");
        var mapped = new Dictionary<string, int> { ["modLaser"] = 11, ["rscDisk500k"] = 25, ["resourceParts"] = 1 };
        var unassigned = new List<string>(native.Concat(disks).Where(n => !mapped.ContainsKey(n)));
        DiskItemAllocation.Defer(unassigned, n => n);
        var existing = Assign(unassigned, mapped);
        Check(existing["rscDisk500k"] == 25 && existing["modLaser"] == 11 && existing["resourceParts"] == 1,
            "Existing native and RSC mappings remain authoritative; no recorded id is rewritten.");
        var other = new List<string> { "nativeA", "foreignDisk", "rscDisk1k", "rscDiskOther", "nativeB", "rscDisk1m" };
        DiskItemAllocation.Defer(other, n => n);
        Check(other.SequenceEqual(new[] { "nativeA", "foreignDisk", "rscDiskOther", "nativeB", "rscDisk1k", "rscDisk1m" }),
            "Only the six RSC definitions move; other mods and native items preserve relative order.");
        var empty = new List<string>();
        Check(DiskItemAllocation.Defer(empty, n => n) == 0, "A fully mapped/empty allocation pass is unchanged.");
        var ordinary = new List<string> { "nativeA", "nativeB" };
        Check(DiskItemAllocation.Defer(ordinary, n => n) == 0 && ordinary.SequenceEqual(new[] { "nativeA", "nativeB" }),
            "Passes without unmapped RSC disks stay unchanged.");
    }
    // Matches the native allocator's increasing-free-id behavior on its supplied
    // unassigned list. This is allocation evidence, not a native spawn test.
    private static Dictionary<string, int> Assign(IEnumerable<string> unassigned, Dictionary<string, int> recorded)
    {
        var assigned = new Dictionary<string, int>(recorded); var used = new HashSet<int>(recorded.Values); int next = 0;
        foreach (var name in unassigned)
        {
            while (used.Contains(++next)) { }
            assigned[name] = next; used.Add(next);
        }
        return assigned;
    }
}
