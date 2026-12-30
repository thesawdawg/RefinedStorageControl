using System;
using System.Collections.Generic;

namespace RefinedStorageControl.View
{
    /// <summary>A rectangle of screens. Its corner is counted from the screen that was asked about, to the right and down.</summary>
    public readonly struct WallArea
    {
        public int Left { get; }
        public int Top { get; }
        public int Width { get; }
        public int Height { get; }
        public int Count => Width * Height;

        /// <summary>Creates an area.</summary>
        public WallArea(int left, int top, int width, int height)
        {
            Left = left;
            Top = top;
            Width = width;
            Height = height;
        }
    }

    /// <summary>
    /// Finds which screens on a wall make one large picture. A wall is a grid, seen from the front, with the screen in
    /// question at column 0 and row 0.
    /// </summary>
    public static class ScreenWall
    {
        /// <summary>The most screens in one row or column.</summary>
        public const int MaxSide = 8;
        private static readonly WallArea Alone = new WallArea(0, 0, 1, 1);

        /// <summary>
        /// Returns the picture that a screen belongs to. If a screen of it is missing, each of the others is alone, so
        /// that nobody looks at a picture with a hole.
        /// </summary>
        /// <param name="linked">Whether the screen at a column and row has the same link as this one.</param>
        public static WallArea Linked(Func<int, int, bool> linked)
        {
            var found = new HashSet<(int X, int Y)> { (0, 0) };
            var open = new Queue<(int X, int Y)>(found);
            int left = 0, top = 0, right = 0, bottom = 0;
            while (open.Count > 0)
            {
                var (x, y) = open.Dequeue();
                left = Math.Min(left, x); right = Math.Max(right, x);
                top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                if (right - left >= MaxSide || bottom - top >= MaxSide)
                    return Alone;
                foreach (var next in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                    if (!found.Contains(next) && linked(next.Item1, next.Item2))
                    {
                        found.Add(next);
                        open.Enqueue(next);
                    }
            }
            var area = new WallArea(left, top, right - left + 1, bottom - top + 1);
            return area.Count == found.Count ? area : Alone;
        }

        /// <summary>Returns the largest full rectangle around a screen, which is what gets joined.</summary>
        /// <param name="free">Whether the screen at a column and row can join.</param>
        public static WallArea Largest(Func<int, int, bool> free)
        {
            var best = Alone;
            for (int top = 0; top > -MaxSide && (top == 0 || free(0, top)); top--)
                for (int bottom = 0; bottom - top < MaxSide && (bottom == 0 || free(0, bottom)); bottom++)
                {
                    int left = Reach(free, -1, top, bottom), right = Reach(free, 1, top, bottom);
                    right = Math.Min(right, MaxSide - 1 - left);
                    var area = new WallArea(-left, top, left + right + 1, bottom - top + 1);
                    if (area.Count > best.Count)
                        best = area;
                }
            return best;
        }

        // How many whole columns follow on one side.
        private static int Reach(Func<int, int, bool> free, int side, int top, int bottom)
        {
            for (int count = 0; count < MaxSide - 1; count++)
                for (int y = top; y <= bottom; y++)
                    if (!free(side * (count + 1), y))
                        return count;
            return MaxSide - 1;
        }
    }
}
