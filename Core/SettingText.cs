using System;
using System.Globalization;
using System.Text.RegularExpressions;
using BepInEx.Configuration;

namespace RebalancedCrests.Core
{
    /// <summary>
    /// How keys and values are shown in the menus. A key reads "&lt;Move&gt; - &lt;Change&gt;".
    /// </summary>
    internal static class SettingText
    {
        private const string MoveSeparator = " - ";

        internal static string Move(string key)
        {
            var separator = key.IndexOf(MoveSeparator, StringComparison.Ordinal);
            return separator > 0 ? key.Substring(0, separator) : null;
        }

        internal static string Change(string key)
        {
            var separator = key.IndexOf(MoveSeparator, StringComparison.Ordinal);
            return separator > 0 ? key.Substring(separator + MoveSeparator.Length) : key;
        }

        internal static string Display(object value)
        {
            switch (value)
            {
                case bool on:
                    return on ? "On" : "Off";
                case float number:
                    return number.ToString("0.###", CultureInfo.InvariantCulture);
                case Enum choice:
                    return Spaced(choice.ToString());
                case KeyboardShortcut shortcut:
                    return shortcut.Equals(KeyboardShortcut.Empty) ? "None" : shortcut.ToString();
                default:
                    return value.ToString();
            }
        }

        /// <summary>
        /// Same spelling as ModMenu's choice element ("CriticalStrike" -> "Critical Strike").
        /// </summary>
        internal static string Spaced(string name) => Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ");
    }
}
