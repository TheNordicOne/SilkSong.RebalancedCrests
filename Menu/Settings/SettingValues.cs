using System;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// Which values a setting of any type can have. Decides which control it gets.
    /// </summary>
    internal static class SettingValues
    {
        private static readonly Type[] WholeNumbers =
        {
            typeof(int), typeof(long), typeof(short), typeof(byte), typeof(uint), typeof(ulong), typeof(ushort), typeof(sbyte),
        };

        private static readonly Type[] Fractions = { typeof(float), typeof(double), typeof(decimal) };

        /// <summary>
        /// The values to choose from: those of an enum or of an AcceptableValueList. Null if there is no such list.
        /// KeyCode is a key, not a choice, and an enum with flags can have several values at once.
        /// </summary>
        internal static Array Options(ConfigEntryBase entry)
        {
            if (Accepted(entry, typeof(AcceptableValueList<>)))
            {
                return (Array)Read(entry.Description.AcceptableValues, "AcceptableValues");
            }

            var type = entry.SettingType;
            return type.IsEnum && type != typeof(KeyCode) && !type.IsDefined(typeof(FlagsAttribute), false) ? Enum.GetValues(type) : null;
        }

        /// <summary>
        /// The steps of a number with an AcceptableValueRange. Null for everything else.
        /// </summary>
        internal static NumberSteps Steps(ConfigEntryBase entry)
        {
            var isWhole = WholeNumbers.Contains(entry.SettingType);
            if ((!isWhole && !Fractions.Contains(entry.SettingType)) || !Accepted(entry, typeof(AcceptableValueRange<>)))
            {
                return null;
            }

            var min = Convert.ToSingle(Read(entry.Description.AcceptableValues, "MinValue"));
            var max = Convert.ToSingle(Read(entry.Description.AcceptableValues, "MaxValue"));
            return isWhole ? new NumberSteps(min, max, 1f) : new NumberSteps(min, max);
        }

        /// <summary>
        /// Compared as in the config file, because saving rounds some values, e.g. colours.
        /// </summary>
        internal static bool IsDefault(ConfigEntryBase entry)
        {
            return Equals(entry.BoxedValue, entry.DefaultValue)
                || entry.GetSerializedValue() == TomlTypeConverter.ConvertToString(entry.DefaultValue, entry.SettingType);
        }

        internal static void SetNumber(ConfigEntryBase entry, float value)
        {
            var rounded = WholeNumbers.Contains(entry.SettingType) ? Math.Round(value) : Math.Round(value, 4);
            entry.BoxedValue = Convert.ChangeType(rounded, entry.SettingType);
        }

        /// <summary>
        /// The value as it is typed. Like in the config file, but texts without quotes and escaped characters.
        /// </summary>
        internal static string ToText(ConfigEntryBase entry)
        {
            return entry.SettingType == typeof(string) ? (string)entry.BoxedValue ?? "" : entry.GetSerializedValue();
        }

        /// <summary>
        /// False if the text is not a value of the setting's type, which leaves the setting as it is.
        /// </summary>
        internal static bool TrySetText(ConfigEntryBase entry, string text)
        {
            try
            {
                entry.BoxedValue = entry.SettingType == typeof(string) ? text : TomlTypeConverter.ConvertToValue(text.Trim(), entry.SettingType);
                return true;
            }
            catch (Exception)
            {
                // Every type's converter throws its own exceptions
                return false;
            }
        }

        private static bool Accepted(ConfigEntryBase entry, Type kind)
        {
            var type = entry.Description.AcceptableValues?.GetType();
            return type != null && type.IsGenericType && type.GetGenericTypeDefinition() == kind;
        }

        private static object Read(AcceptableValueBase values, string property)
        {
            return values.GetType().GetProperty(property).GetValue(values);
        }
    }
}
