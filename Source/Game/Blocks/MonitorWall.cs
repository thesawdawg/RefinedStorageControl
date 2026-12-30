using System;
using System.Collections.Generic;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.Blocks
{
    /// <summary>One picture: a single monitor, or several that were joined.</summary>
    internal readonly struct MonitorGroup
    {
        /// <summary>Its monitors, row by row from the top left. The first one draws the picture.</summary>
        public Vector3i[] Panels { get; }
        public int Width { get; }
        public int Height { get; }
        public Vector3i Leader => Panels[0];
        public bool Joined => Panels.Length > 1;

        /// <summary>Creates a group.</summary>
        public MonitorGroup(Vector3i[] panels, int width, int height)
        {
            Panels = panels;
            Width = width;
            Height = height;
        }

        /// <summary>Whether two groups are the same monitors.</summary>
        public bool Same(MonitorGroup other) =>
            other.Panels != null && Leader == other.Leader && Width == other.Width && Height == other.Height;
    }

    /// <summary>
    /// Joins monitors that hang side by side into one large screen. Joined monitors have the same number, 1 to 15, in the
    /// block's meta bits, which the game saves and sends to everybody; 0 is a monitor on its own. Two large screens that
    /// touch have different numbers.
    /// </summary>
    internal static class MonitorWall
    {
        private const int MaxLink = 15;

        /// <summary>The grid of one wall, with a monitor at column 0 and row 0.</summary>
        private readonly struct Grid
        {
            private readonly Vector3i _origin, _right, _down;
            private readonly byte _rotation;

            private Grid(Vector3i origin, Vector3i right, Vector3i down, byte rotation)
            {
                _origin = origin;
                _right = right;
                _down = down;
                _rotation = rotation;
            }

            /// <summary>Finds the wall of a monitor. Fails for one that was turned by half a right angle, which has no neighbours.</summary>
            public static bool TryGet(Vector3i pos, out Grid grid)
            {
                grid = default;
                var value = GameManager.Instance.World.GetBlock(pos);
                if (!(value.Block is BlockRscMonitor))
                    return false;
                var turn = BlockShapeNew.GetRotationStatic(value.rotation);
                // The model's front faces +z, so its right side for a viewer is -x.
                if (!TryAxis(turn * Vector3.left, out var right) || !TryAxis(turn * Vector3.down, out var down))
                    return false;
                grid = new Grid(pos, right, down, value.rotation);
                return true;
            }

            private static bool TryAxis(Vector3 direction, out Vector3i axis)
            {
                axis = new Vector3i(Mathf.RoundToInt(direction.x), Mathf.RoundToInt(direction.y), Mathf.RoundToInt(direction.z));
                return (axis.ToVector3() - direction).sqrMagnitude < 0.001f;
            }

            public Vector3i At(int column, int row) => _origin + _right * column + _down * row;

            /// <summary>Returns the link of the monitor at a place, or -1 if none hangs there the same way round.</summary>
            public int LinkAt(int column, int row)
            {
                var value = GameManager.Instance.World.GetBlock(At(column, row));
                return value.Block is BlockRscMonitor && value.rotation == _rotation ? value.meta : -1;
            }

            public MonitorGroup Group(WallArea area)
            {
                var panels = new Vector3i[area.Count];
                for (int i = 0; i < panels.Length; i++)
                    panels[i] = At(area.Left + i % area.Width, area.Top + i / area.Width);
                return new MonitorGroup(panels, area.Width, area.Height);
            }
        }

        /// <summary>Returns the picture that a monitor is part of.</summary>
        public static MonitorGroup GroupOf(Vector3i pos)
        {
            int link = GameManager.Instance.World.GetBlock(pos).meta;
            if (link == 0 || !Grid.TryGet(pos, out var grid))
                return new MonitorGroup(new[] { pos }, 1, 1);
            return grid.Group(ScreenWall.Linked((x, y) => grid.LinkAt(x, y) == link));
        }

        /// <summary>Returns the page that the picture of a monitor shows.</summary>
        public static MonitorPage PageOf(Vector3i pos) => BlockRscMonitor.PageOf(GameManager.Instance.World.GetBlock(GroupOf(pos).Leader));

        /// <summary>Whether <see cref="Join"/> would make the picture of a monitor larger.</summary>
        public static bool CanJoin(Vector3i pos) => TryPlan(pos, out _, out _, out _);

        /// <summary>
        /// Finds the largest full rectangle around a monitor and a free number for it. Monitors that already belong to
        /// another large screen keep it.
        /// </summary>
        /// <returns>False if there is no rectangle larger than what is joined now.</returns>
        private static bool TryPlan(Vector3i pos, out MonitorGroup own, out MonitorGroup group, out byte link)
        {
            own = group = default;
            link = 0;
            if (!Grid.TryGet(pos, out var grid))
                return false;
            own = GroupOf(pos);
            var mine = new HashSet<Vector3i>(own.Panels);
            var known = new Dictionary<(int, int), bool>();
            bool Free(int x, int y)
            {
                if (!known.TryGetValue((x, y), out bool free))
                {
                    var at = grid.At(x, y);
                    known[(x, y)] = free = grid.LinkAt(x, y) >= 0 && (mine.Contains(at) || !GroupOf(at).Joined);
                }
                return free;
            }
            var area = ScreenWall.Largest(Free);
            if (area.Count <= own.Panels.Length)
                return false;
            var taken = new HashSet<int> { 0 };
            for (int y = area.Top - 1; y <= area.Top + area.Height; y++)
                for (int x = area.Left - 1; x <= area.Left + area.Width; x++)
                    if (x < area.Left || x >= area.Left + area.Width || y < area.Top || y >= area.Top + area.Height)
                        taken.Add(grid.LinkAt(x, y));
            while (taken.Contains(link))
                link++;
            group = grid.Group(area);
            return link <= MaxLink;
        }

        /// <summary>Joins the monitors around this one into the largest full rectangle, which shows the page of this one.</summary>
        public static void Join(Vector3i pos)
        {
            if (!TryPlan(pos, out var own, out var group, out byte link))
                return;
            // What is left of the old picture must not keep a number that could match the new one.
            var kept = new HashSet<Vector3i>(group.Panels);
            foreach (var panel in own.Panels)
                if (!kept.Contains(panel))
                    Write(panel, 0, null);
            var page = BlockRscMonitor.PageOf(GameManager.Instance.World.GetBlock(pos));
            foreach (var panel in group.Panels)
                Write(panel, link, page);
        }

        /// <summary>Makes every monitor of a picture stand on its own again. They keep the page.</summary>
        public static void Split(Vector3i pos)
        {
            foreach (var panel in GroupOf(pos).Panels)
                Write(panel, 0, null);
        }

        /// <summary>Shows a page on the whole picture. Every monitor keeps it, so none is lost when one is removed.</summary>
        public static void Show(Vector3i pos, MonitorPage page)
        {
            foreach (var panel in GroupOf(pos).Panels)
                Write(panel, null, page);
        }

        private static void Write(Vector3i pos, byte? link, MonitorPage? page)
        {
            var world = GameManager.Instance.World;
            var value = world.GetBlock(pos);
            uint before = value.rawData;
            if (link.HasValue)
                value.meta = link.Value;
            if (page.HasValue)
                value.meta2 = (byte)page.Value;
            if (value.rawData != before)
                world.SetBlockRPC(pos, value);
        }
    }
}
