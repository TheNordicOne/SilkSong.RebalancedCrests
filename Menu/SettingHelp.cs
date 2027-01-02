using System;
using System.Linq;
using System.Text.RegularExpressions;
using BepInEx.Configuration;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// The text shown for the highlighted setting. Descriptions of a choice explain every option as "Option: text". Only
    /// the chosen option is shown, because the others follow when switching.
    /// </summary>
    internal static class SettingHelp
    {
        internal static string For(ConfigEntryBase entry)
        {
            var text = entry.Description.Description;
            if (IsChoice(entry))
            {
                text = ChosenOption(text, entry);
            }

            // Names of options, e.g. "StrikeTwice only."
            foreach (var setting in new[] { entry, SettingLinks.Parent(entry) })
            {
                if (setting != null && IsChoice(setting))
                {
                    text = Enum.GetNames(setting.SettingType).Aggregate(text, (current, name) =>
                        Regex.Replace(current, $@"\b{name}\b", SettingText.Spaced(name)));
                }
            }

            return entry.Description.Tags.Contains(SettingTags.HideDefault)
                ? text
                : $"{text}\nDefault: {SettingText.Display(entry.DefaultValue)}.".TrimStart();
        }

        private static bool IsChoice(ConfigEntryBase entry) => entry.SettingType.IsEnum && SettingValues.Options(entry) != null;

        private static string ChosenOption(string text, ConfigEntryBase entry)
        {
            var options = Regex.Matches(text, $@"\b({string.Join("|", Enum.GetNames(entry.SettingType))}): ").Cast<Match>().ToList();
            var chosen = options.FindIndex(option => option.Groups[1].Value == entry.BoxedValue.ToString());
            if (chosen < 0)
            {
                return text;
            }

            var end = chosen + 1 < options.Count ? options[chosen + 1].Index : text.Length;
            var intro = text.Substring(0, options[0].Index).Trim();
            var option = text.Substring(options[chosen].Index, end - options[chosen].Index).Trim();
            return intro.Length > 0 ? intro + "\n" + option : option;
        }
    }
}
