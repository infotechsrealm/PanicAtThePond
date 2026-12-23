using System;

namespace PanicAtThePond.Utilities
{
    /// <summary>
    /// Letter combinations the Fish Timer (the three keys a hooked fish has to press) must never show
    /// (client, 1.21). Every sequence, on the host and on clients, is made here.
    /// </summary>
    public static class LetterBlacklist
    {
        public static readonly string[] Blocked =
        {
            "FUC", "FUK", "FCK", "CUN", "CNT", "CUM", "DIK", "DIC", "KKK", "FAG", "FGT", "NGR", "NIG"
        };

        /// <summary>True when the text contains a blocked combination, in any capitalization.</summary>
        public static bool IsBlocked(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (string bad in Blocked)
            {
                if (text.IndexOf(bad, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        /// <summary>Random letters A-Z without a blocked combination.</summary>
        public static string RandomSequence(int length)
        {
            char[] letters = new char[length];
            string result;
            do
            {
                for (int i = 0; i < length; i++) letters[i] = (char)('A' + UnityEngine.Random.Range(0, 26));
                result = new string(letters);
            }
            while (IsBlocked(result));
            return result;
        }
    }
}
