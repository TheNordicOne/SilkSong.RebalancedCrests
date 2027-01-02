using System;
using System.Globalization;
using System.Text.RegularExpressions;
using BepInEx.Configuration;
using UnityEngine;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// How keys and values are shown in the menus. A key reads "&lt;Group&gt; - &lt;Name&gt;".
    /// </summary>
    internal static class SettingText
    {
        private const string GroupSeparator = " - ";

        internal static string Group(string key)
        {
            var separator = key.IndexOf(GroupSeparator, StringComparison.Ordinal);
            return separator > 0 ? key.Substring(0, separator) : null;
        }

        internal static string Name(string key)
        {
            var separator = key.IndexOf(GroupSeparator, StringComparison.Ordinal);
            return separator > 0 ? key.Substring(separator + GroupSeparator.Length) : key;
        }

        internal static string Display(object value)
        {
            switch (value)
            {
                case bool on:
                    return on ? "On" : "Off";
                case float number:
                    return number.ToString("0.###", CultureInfo.InvariantCulture);
                case double number:
                    return number.ToString("0.###", CultureInfo.InvariantCulture);
                case Enum choice:
                    return Spaced(choice.ToString());
                case KeyboardShortcut shortcut:
                    return shortcut.Equals(KeyboardShortcut.Empty) ? "None" : shortcut.ToString();
                case Color color:
                    return "#" + ColorUtility.ToHtmlStringRGBA(color);
                case null:
                case "":
                    return "None";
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
