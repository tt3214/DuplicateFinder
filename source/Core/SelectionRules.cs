using System;
using System.Collections.Generic;
using System.Linq;

namespace DuplicateFinder.Core
{
    /// <summary>Which copies may be removed. At least one copy in every group always stays.</summary>
    public static class SelectionRules
    {
        /// <summary>Everything except the newest file (by modified time; ties keep the first path alphabetically).</summary>
        public static List<FileCandidate> AllButNewest(DuplicateGroup g)
        {
            var keep = g.Files.OrderByDescending(f => f.ModifiedUtc).ThenBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
            return g.Files.Where(f => !ReferenceEquals(f, keep)).ToList();
        }

        public static List<FileCandidate> AllButOldest(DuplicateGroup g)
        {
            var keep = g.Files.OrderBy(f => f.ModifiedUtc).ThenBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
            return g.Files.Where(f => !ReferenceEquals(f, keep)).ToList();
        }

        /// <summary>True when every copy of some group is selected.</summary>
        public static bool WouldRemoveEveryCopy(IEnumerable<DuplicateGroup> groups, ISet<string> selectedPaths) =>
            groups.Any(g => g.Files.Count > 0 && g.Files.All(f => selectedPaths.Contains(f.FullPath)));

        /// <summary>
        /// The selection that is allowed: paths that are not in any group are dropped, and a group with
        /// every copy selected keeps its first file (the one listed first) out of the selection.
        /// </summary>
        public static HashSet<string> Enforce(IEnumerable<DuplicateGroup> groups, ISet<string> selectedPaths)
        {
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var g in groups)
            {
                var picked = g.Files.Where(f => selectedPaths.Contains(f.FullPath)).ToList();
                if (picked.Count >= g.Files.Count && picked.Count > 0) picked.RemoveAt(0);
                foreach (var f in picked) allowed.Add(f.FullPath);
            }
            return allowed;
        }
    }
}
