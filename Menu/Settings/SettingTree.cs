using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// The settings of one section in the order the custom menu shows them: in their groups, and every setting that
    /// belongs to another one (<see cref="SettingLinks"/>) directly below it, one level deeper. Settings without a
    /// group come first, so they do not seem to belong to the group above them.
    /// </summary>
    internal static class SettingTree
    {
        internal static List<Group> Build(IEnumerable<ConfigEntryBase> section)
        {
            var entries = section.ToList();
            return entries
                .Where(entry => SettingLinks.Parent(entry) == null)
                .GroupBy(entry => SettingText.Group(entry.Definition.Key))
                .OrderBy(group => group.Key != null)
                .Select(group => new Group(group.Key, group.SelectMany(entry => WithChildren(entry, 0, entries)).ToList()))
                .ToList();
        }

        private static IEnumerable<Node> WithChildren(ConfigEntryBase entry, int depth, List<ConfigEntryBase> entries)
        {
            return new[] { new Node(entry, depth) }.Concat(entries
                .Where(child => SettingLinks.Parent(child) == entry)
                .SelectMany(child => WithChildren(child, depth + 1, entries)));
        }

        internal sealed class Group
        {
            internal Group(string title, List<Node> nodes)
            {
                Title = title;
                Nodes = nodes;
            }

            internal string Title { get; }

            internal List<Node> Nodes { get; }
        }

        internal sealed class Node
        {
            internal Node(ConfigEntryBase entry, int depth)
            {
                Entry = entry;
                Depth = depth;
            }

            internal ConfigEntryBase Entry { get; }

            internal int Depth { get; }
        }
    }
}
