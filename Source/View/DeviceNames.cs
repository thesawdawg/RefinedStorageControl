using System;
using System.Globalization;

namespace RefinedStorageControl.View
{
    // Labels are presentation only. Reject XUi/NGUI markup and invisible controls.
    public static class DeviceNames
    {
        public const int MaxLength = 40;

        public static bool TryNormalize(string input, out string name)
        {
            name = (input ?? "").Trim();
            if (name.Length < 1 || name.Length > MaxLength) return false;
            foreach (char c in input ?? "")
            {
                var category = char.GetUnicodeCategory(c);
                if (char.IsControl(c) || category == UnicodeCategory.Format || category == UnicodeCategory.Surrogate
                    || "<>[]{}".IndexOf(c) >= 0) return false;
            }
            return true;
        }

        public static string ValidateStored(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            if (!TryNormalize(name, out var normalized)) throw new ArgumentException("Invalid device name.", nameof(name));
            return normalized;
        }
    }
}
