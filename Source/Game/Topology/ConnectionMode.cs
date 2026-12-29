using System;
using System.IO;
using RefinedStorageControl.Game.Persistence;

namespace RefinedStorageControl.Game.Topology
{
    /// <summary>
    /// How the storage blocks of this world are connected. Wires are the design; conduits only remain so that a
    /// world built with them keeps working until its host switches it (see WireConversion).
    /// </summary>
    internal static class ConnectionMode
    {
        public static bool Conduits { get; private set; }
        public static bool Ready { get; private set; }
        private static string _path;

        public static void Load()
        {
            Ready = false;
            if (!ConnectionManager.Instance.IsServer)
            {
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<Net.NetPackageRscModeQuery>());
                return;
            }
            _path = RscSaveFile.PathFor("connections.dat");
            if (File.Exists(_path) || File.Exists(_path + ".bak"))
            {
                if (!RscSaveFile.TryLoad(_path, Read, "connection mode", out bool value))
                {
                    RscLog.Error("Connection mode cannot be recovered; RSC access disabled. Restore the save backup.");
                    return;
                }
                Conduits = value;
            }
            else
            {
                string folder = Path.GetDirectoryName(_path);
                if (Directory.Exists(folder) && Directory.GetFiles(folder, "connections.dat*.unreadable-*").Length > 0)
                {
                    RscLog.Error("Previously unreadable connection mode requires restoring a backup; RSC remains disabled.");
                    return;
                }
                Conduits = false;
                if (!Write(Conduits)) return;
            }
            Ready = true;
            Forget();
            RscLog.Out("World connections: " + (Conduits ? "storage conduits" : "wires"));
        }

        private static bool Read(BinaryReader r)
        {
            if (r.ReadInt32() != 0x52534343 || r.ReadByte() != 1)
                throw new InvalidDataException("Unknown connection-mode format");
            byte mode = r.ReadByte();
            if (mode > 1) throw new InvalidDataException("Invalid connection mode");
            return mode == 1;
        }

        private static bool Write(bool value) => RscSaveFile.Write(_path, w =>
        {
            w.Write(0x52534343); w.Write((byte)1); w.Write(value);
        }, "connection mode");

        /// <summary>Switches a conduit world to wires for good. Host only.</summary>
        /// <returns>False if the choice could not be saved; nothing is changed then.</returns>
        public static bool EnableWires()
        {
            if (!Ready || !ConnectionManager.Instance.IsServer || !Write(false)) return false;
            Conduits = false;
            Forget();
            ConnectionManager.Instance.SendPackage(NetPackageManager.GetPackage<Net.NetPackageRscModeState>().Setup());
            return true;
        }

        public static void AcceptServer(bool ready, bool conduits)
        {
            if (ConnectionManager.Instance.IsServer) return;
            Ready = ready; Conduits = conduits;
            Forget();
        }

        public static void Reset() { Ready = false; Conduits = false; _path = null; Forget(); NetworkPower.Reset(); }

        private static void Forget()
        {
            ConduitTopology.Invalidate();
            WireTopology.Invalidate();
            NetworkPower.Invalidate();
        }
    }
}
