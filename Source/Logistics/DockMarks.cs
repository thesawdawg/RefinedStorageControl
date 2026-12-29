using System;
using System.Collections.Generic;
using System.IO;
using RefinedStorageControl.Supply;

namespace RefinedStorageControl.Logistics
{
    /// <summary>What one player's map shows of a dock.</summary>
    public sealed class DockMark : IEquatable<DockMark>
    {
        public Guid Id { get; }
        public int X { get; }
        public int Y { get; }
        public int Z { get; }
        public string Label { get; }

        /// <summary>Creates a mark.</summary>
        public DockMark(Guid id, int x, int y, int z, string label)
        {
            Id = id; X = x; Y = y; Z = z; Label = label;
        }

        public bool Equals(DockMark other) =>
            other != null && Id == other.Id && X == other.X && Y == other.Y && Z == other.Z && Label == other.Label;

        public override bool Equals(object other) => Equals(other as DockMark);

        public override int GetHashCode() => Id.GetHashCode();
    }

    /// <summary>The message that tells a player's game which docks to mark on its map.</summary>
    public static class DockMarks
    {
        /// <summary>As many docks with the longest possible names as one message holds.</summary>
        public const int Max = 400;

        /// <summary>Serializes the marks.</summary>
        public static byte[] Encode(IReadOnlyCollection<DockMark> marks) => SupplyWire.Encode(w =>
        {
            w.Write(marks.Count);
            foreach (var m in marks)
            {
                w.Write(m.Id.ToByteArray()); w.Write(m.X); w.Write(m.Y); w.Write(m.Z); w.Write(m.Label);
            }
        });

        /// <summary>Reads and checks the marks.</summary>
        public static DockMark[] Read(byte[] bytes)
        {
            var marks = new DockMark[0];
            SupplyWire.Decode(bytes, r =>
            {
                marks = new DockMark[SupplyWire.Count(r, Max)];
                for (int i = 0; i < marks.Length; i++)
                {
                    marks[i] = new DockMark(SupplyWire.Guid(r), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), SupplyWire.Text(r, SupplyWire.MaxBytes));
                    if (marks[i].Id == Guid.Empty)
                        throw new InvalidDataException("Invalid dock mark.");
                    SupplyWire.CheckText(marks[i].Label, LogisticsStore.MaxNameLength);
                }
            });
            return marks;
        }
    }
}
