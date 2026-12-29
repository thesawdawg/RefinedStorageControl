using System;
using System.Collections.Generic;
using System.Linq;
using Platform;
using RefinedStorageControl.Logistics;
using UnityEngine;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>
    /// Shows docks as waypoints on the local player's map, from the list the host sends. They are the game's own
    /// waypoints, so tracking, searching and the compass work as usual, but the game never saves them: the player
    /// file stays free of docks that are gone, and the world opens without the mod.
    /// </summary>
    internal static class DockWaypoints
    {
        private const string Icon = "ui_game_symbol_drone", NavClass = "waypoint";

        // The violet of the storage wires, to tell docks from the player's own drone, which has the same icon.
        private static readonly Color Tint = new Color(0.72f, 0.45f, 1f);
        private static readonly Dictionary<Guid, Waypoint> Shown = new Dictionary<Guid, Waypoint>();

        // Waypoints the player deleted from the list. They stay away until the next join.
        private static readonly HashSet<Guid> Deleted = new HashSet<Guid>();
        private static DockMark[] _marks;
        private static WaypointCollection _collection;
        private static bool _changed;

        /// <summary>Forgets everything when the world closes. The game clears the map itself.</summary>
        public static void Reset()
        {
            Shown.Clear();
            Deleted.Clear();
            _marks = null;
            _collection = null;
            _changed = false;
        }

        /// <summary>Takes the host's current list. It can arrive before the player exists.</summary>
        /// <param name="marks">Every dock this player may use.</param>
        public static void Accept(DockMark[] marks)
        {
            if (_marks != null && _marks.SequenceEqual(marks))
                return;
            _marks = marks;
            _changed = true;
        }

        /// <summary>Brings the map up to date after a change.</summary>
        public static void Tick()
        {
            var player = _marks == null ? null : GameManager.Instance.World?.GetPrimaryPlayer();
            // The game replaces the collection when it loads the player.
            if (player?.Waypoints == null || !_changed && ReferenceEquals(player.Waypoints, _collection))
                return;
            _changed = false;
            var list = player.PlayerUI?.xui?.GetWindow("mapArea")?.Controller.Parent.GetChildById("waypointList") as XUiC_MapWaypointList;
            if (!ReferenceEquals(player.Waypoints, _collection))
            {
                foreach (var old in Shown.Values)
                    NavObjectManager.Instance.UnRegisterNavObject(old.navObject);
                Shown.Clear();
                _collection = player.Waypoints;
            }
            foreach (var id in Shown.Where(s => !_collection.ContainsWaypoint(s.Value)).Select(s => s.Key).ToList())
            {
                Shown.Remove(id);
                Deleted.Add(id);
            }
            var current = new HashSet<Guid>(_marks.Select(m => m.Id));
            Deleted.IntersectWith(current);
            foreach (var id in Shown.Keys.Where(id => !current.Contains(id)).ToList())
                Remove(id, list);
            foreach (var mark in _marks.Where(m => !Deleted.Contains(m.Id)))
                if (Shown.TryGetValue(mark.Id, out var waypoint))
                    Rename(waypoint, mark.Label);
                else
                    Add(mark);
            if (list?.ViewComponent?.IsActiveInHierarchy == true)
                list.UpdateWaypointsList(list.SelectedWaypoint);
        }

        /// <summary>Describes the dock waypoints on the local player's map, for the console and the scripted tests.</summary>
        /// <returns>One line per waypoint.</returns>
        public static IEnumerable<string> Describe() =>
            (GameManager.Instance.World?.GetPrimaryPlayer()?.Waypoints.Collection.list ?? new List<Waypoint>()).Where(w => w.icon == Icon && w.lastKnownPositionEntityId == -1)
                .Select(w => "waypoint '" + w.name.Text + "' at " + w.pos + " map='" + w.navObject?.DisplayName + "' compass=" + !w.navObject?.hiddenOnCompass
                    + " tracked=" + w.bTracked + " saved=" + w.IsSaved);

        private static void Add(DockMark mark)
        {
            var waypoint = new Waypoint { pos = new Vector3i(mark.X, mark.Y, mark.Z), icon = Icon, hiddenOnCompass = true, IsSaved = false };
            waypoint.name.Update(mark.Label, PlatformManager.MultiPlatform.User.PlatformUserId);
            // The player accepted this very waypoint from a friend before getting access. That copy is theirs.
            if (_collection.ContainsWaypoint(waypoint))
                return;
            // The middle of the block: the game would share the marker of another waypoint at exactly the same point.
            waypoint.navObject = NavObjectManager.Instance.RegisterNavObject(NavClass, waypoint.pos.ToVector3() + Vector3.one * 0.5f, Icon, hiddenOnCompass: true);
            waypoint.navObject.IsActive = false; // not tracked
            waypoint.navObject.UseOverrideColor = true;
            waypoint.navObject.OverrideColor = Tint;
            waypoint.navObject.name = mark.Label;
            _collection.Collection.Add(waypoint);
            Shown.Add(mark.Id, waypoint);
        }

        // Keeps the waypoint itself, so a tracked dock stays tracked. The collection finds waypoints by their name.
        private static void Rename(Waypoint waypoint, string label)
        {
            if (waypoint.name.Text == label)
                return;
            _collection.Collection.Remove(waypoint);
            waypoint.name.Update(label, waypoint.name.Author);
            waypoint.navObject.name = label;
            _collection.Collection.Add(waypoint);
        }

        private static void Remove(Guid id, XUiC_MapWaypointList list)
        {
            var waypoint = Shown[id];
            Shown.Remove(id);
            // The map's list must let go first: it would switch a marker that the game has reused by then.
            if (list != null && list.TrackedWaypoint == waypoint)
                list.TrackedWaypoint = null;
            if (list != null && list.SelectedWaypoint == waypoint)
                list.SelectedWaypoint = null;
            _collection.Collection.Remove(waypoint);
            NavObjectManager.Instance.UnRegisterNavObject(waypoint.navObject);
        }
    }
}
