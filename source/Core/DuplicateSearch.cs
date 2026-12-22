using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Threading;

namespace DuplicateFinder.Core
{
    /// <summary>Finds exact duplicates: same size, then same hash of the first 64 KB, then same full SHA-256.</summary>
    public static class DuplicateSearch
    {
        public static SearchResult Run(string folder, ScanOptions options, SearchProgress progress, CancellationToken token)
        {
            progress = progress ?? new SearchProgress();
            progress.SetStage("Listing files", 0);
            var listing = FileScanner.List(folder, options, progress, token);
            var result = FindInFiles(listing.Files, progress, token);
            result.LinksSkipped = listing.LinksSkipped;
            result.FoldersUnreadable = listing.FoldersUnreadable;
            return result;
        }

        private static bool IsReadProblem(Exception ex) =>
            ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException || ex is ArgumentException || ex is NotSupportedException;

        /// <summary>The comparison steps, separate from folder listing so they can be tested on their own.</summary>
        public static SearchResult FindInFiles(IList<FileCandidate> files, SearchProgress progress, CancellationToken token)
        {
            progress = progress ?? new SearchProgress();
            var result = new SearchResult { FilesChecked = files.Count };

            // Step 1: same size.
            var bySize = files.GroupBy(f => f.Size).Where(g => g.Count() > 1).Select(g => g.ToList()).ToList();

            // Step 2: same hash of the first 64 KB.
            var quickTotal = bySize.Sum(g => g.Count);
            progress.SetStage("Comparing the start of files", quickTotal);
            var quickGroups = new List<List<FileCandidate>>();
            var quickHashes = new Dictionary<FileCandidate, string>();
            foreach (var sizeGroup in bySize)
            {
                var buckets = new Dictionary<string, List<FileCandidate>>();
                foreach (var f in sizeGroup)
                {
                    token.ThrowIfCancellationRequested();
                    progress.Current = f.FullPath;
                    try
                    {
                        var h = FileHasher.Sha256(f.FullPath, FileHasher.QuickBytes, token);
                        quickHashes[f] = h;
                        List<FileCandidate> list;
                        if (!buckets.TryGetValue(h, out list)) buckets[h] = list = new List<FileCandidate>();
                        list.Add(f);
                    }
                    catch (Exception ex) when (IsReadProblem(ex)) { result.Unreadable++; progress.AddUnreadable(); }
                    progress.Step();
                }
                quickGroups.AddRange(buckets.Values.Where(b => b.Count > 1));
            }

            // Step 3: full SHA-256, only for what is still a candidate. Files up to 64 KB are already fully hashed.
            var fullTotal = quickGroups.Where(g => g[0].Size > FileHasher.QuickBytes).Sum(g => g.Count);
            progress.SetStage("Checking whole files", fullTotal);
            foreach (var cand in quickGroups)
            {
                token.ThrowIfCancellationRequested();
                var buckets = new Dictionary<string, List<FileCandidate>>();
                foreach (var f in cand)
                {
                    token.ThrowIfCancellationRequested();
                    string h;
                    if (f.Size <= FileHasher.QuickBytes) h = quickHashes[f];
                    else
                    {
                        progress.Current = f.FullPath;
                        try { h = FileHasher.Sha256(f.FullPath, -1, token); }
                        catch (Exception ex) when (IsReadProblem(ex)) { result.Unreadable++; progress.AddUnreadable(); progress.Step(); continue; }
                        progress.Step();
                    }
                    List<FileCandidate> list;
                    if (!buckets.TryGetValue(h, out list)) buckets[h] = list = new List<FileCandidate>();
                    list.Add(f);
                }
                foreach (var b in buckets.Where(b => b.Value.Count > 1))
                    result.Groups.Add(new DuplicateGroup
                    {
                        Hash = b.Key,
                        Size = b.Value[0].Size,
                        Files = b.Value.OrderBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase).ToList(),
                    });
            }
            result.Groups = result.Groups.OrderByDescending(g => g.Wasted).ThenBy(g => g.Files[0].RelativePath, StringComparer.OrdinalIgnoreCase).ToList();
            return result;
        }
    }
}
