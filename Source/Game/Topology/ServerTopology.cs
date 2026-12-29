using System.Collections.Generic;
using RefinedStorageControl.Core;

namespace RefinedStorageControl.Game.Topology
{
    /// <summary>The host's view of the storage networks, from wires or, in a world not switched yet, from conduits.</summary>
    internal static class ServerTopology
    {
        /// <summary>Returns the current network graph.</summary>
        /// <returns>A graph that must not be changed.</returns>
        public static NetworkRegistry Snapshot() =>
            ConnectionMode.Conduits ? ConduitTopology.Snapshot() : WireTopology.Snapshot();

        /// <summary>The blocks in that graph.</summary>
        public static IReadOnlyDictionary<NodeId, ConduitGraph.Part> Parts =>
            ConnectionMode.Conduits ? ConduitTopology.Known : WireTopology.Parts;

        /// <summary>Returns the game's power data for a block.</summary>
        /// <param name="pos">Block position.</param>
        /// <returns>The power item, or null if the block was never wired.</returns>
        public static PowerItem PowerItemAt(Vector3i pos) =>
            PowerManager.Instance?.GetPowerItemByWorldPos(pos);
    }
}
