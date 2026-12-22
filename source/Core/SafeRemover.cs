using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace DuplicateFinder.Core
{
    public enum RemoveOutcome { Removed, SkippedChanged, SkippedMissing, SkippedNoKeptCopy, SkippedNotInGroup, Failed }

    public sealed class RemoveReport
    {
        public int Removed;
        public long RemovedBytes;
        public int Changed;
        public int Missing;
        public int NoKeptCopy;
        public int Failed;
        public int Skipped => Changed + Missing + NoKeptCopy + Failed;
        public List<string> RemovedPaths = new List<string>();
    }

    /// <summary>
    /// Removes the chosen copies one by one, but only after checking again that each one still has the size and
    /// content found by the search and that another verified copy stays. <paramref name="delete"/> does the
    /// actual removal (the app passes the Recycle Bin call; tests pass a stand-in).
    /// </summary>
    public static class SafeRemover
    {
        public static RemoveReport Remove(IEnumerable<DuplicateGroup> groups, ISet<string> selected, Action<string> delete, CancellationToken token)
        {
            var report = new RemoveReport();
            var allowed = SelectionRules.Enforce(groups, selected);
            foreach (var g in groups)
            {
                var chosen = g.Files.Where(f => allowed.Contains(f.FullPath)).ToList();
                if (chosen.Count == 0) continue;
                // At least one copy that is not being removed must still exist with the same content.
                var keptOk = g.Files.Where(f => !allowed.Contains(f.FullPath)).Any(f => Matches(f, g, token) == RemoveOutcome.Removed);
                foreach (var f in chosen)
                {
                    token.ThrowIfCancellationRequested();
                    if (!keptOk) { report.NoKeptCopy++; continue; }
                    var check = Matches(f, g, token);
                    if (check == RemoveOutcome.SkippedChanged) { report.Changed++; continue; }
                    if (check == RemoveOutcome.SkippedMissing) { report.Missing++; continue; }
                    if (check == RemoveOutcome.Failed) { report.Failed++; continue; }
                    try
                    {
                        delete(f.FullPath);
                        report.Removed++;
                        report.RemovedBytes += f.Size;
                        report.RemovedPaths.Add(f.FullPath);
                    }
                    catch (Exception ex) when (!(ex is OperationCanceledException)) { report.Failed++; }
                }
            }
            return report;
        }

        /// <summary>Removed here means "matches": the file exists, has the same size and the same full SHA-256.</summary>
        private static RemoveOutcome Matches(FileCandidate f, DuplicateGroup g, CancellationToken token)
        {
            try
            {
                var info = new FileInfo(f.FullPath);
                if (!info.Exists) return RemoveOutcome.SkippedMissing;
                if (info.Length != g.Size) return RemoveOutcome.SkippedChanged;
                return string.Equals(FileHasher.Sha256(f.FullPath, -1, token), g.Hash, StringComparison.Ordinal)
                    ? RemoveOutcome.Removed : RemoveOutcome.SkippedChanged;
            }
            catch (FileNotFoundException) { return RemoveOutcome.SkippedMissing; }
            catch (DirectoryNotFoundException) { return RemoveOutcome.SkippedMissing; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return RemoveOutcome.Failed; }
        }
    }
}
