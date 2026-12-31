using System;

namespace RefinedStorageControl.View
{
    /// <summary>What a click on an item in the terminal asks for.</summary>
    public enum StackClick { Stack, One, Half }

    /// <summary>How many items a click moves, the same into and out of the storage.</summary>
    public static class StackClicks
    {
        /// <summary>Returns the number of items to move.</summary>
        /// <param name="click">The click.</param>
        /// <param name="available">How many there are to move.</param>
        /// <param name="maxStack">The most that fit into one stack.</param>
        /// <returns>At most one stack. Half of an odd number is rounded down as in the game's own windows, but is never nothing.</returns>
        public static int Amount(this StackClick click, int available, int maxStack)
        {
            int stack = Math.Max(0, Math.Min(available, maxStack));
            return click == StackClick.Stack ? stack : click == StackClick.One ? Math.Min(1, stack) : Math.Min(stack, Math.Max(1, stack / 2));
        }
    }
}
