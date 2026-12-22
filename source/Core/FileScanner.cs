using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Threading;

namespace DuplicateFinder.Core
{
    public sealed class ScanListing
    {
        public List<FileCandidate> Files = new List<FileCandidate>();
        public long FoldersUnreadable;
        public long LinksSkipped;
    }

    /// <summary>Lists files. Junctions and symbolic links are not followed, unreadable folders are counted and skipped.</summary>
    public static class FileScanner
    {
        private static bool IsReadProblem(Exception ex) =>
            ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException ||
            ex is ArgumentException || ex is NotSupportedException;

        public static ScanListing List(string folder, ScanOptions options, SearchProgress progress, CancellationToken token)
        {
            var root = Path.GetFullPath(folder.Trim());
            if (!Directory.Exists(root)) throw new DirectoryNotFoundException("The folder was not found.");
            root = root.TrimEnd('\\');
            var result = new ScanListing();
            var pending = new Stack<DirectoryInfo>();
            pending.Push(new DirectoryInfo(root));
            while (pending.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                var dir = pending.Pop();
                if (progress != null) progress.Current = dir.FullName;
                IEnumerator<FileSystemInfo> en = null;
                try { en = dir.EnumerateFileSystemInfos().GetEnumerator(); }
                catch (Exception ex) when (IsReadProblem(ex)) { result.FoldersUnreadable++; }
                if (en == null) continue;
                using (en)
                {
                    while (true)
                    {
                        token.ThrowIfCancellationRequested();
                        FileSystemInfo info;
                        try
                        {
                            if (!en.MoveNext()) break;
                            info = en.Current;
                        }
                        catch (Exception ex) when (IsReadProblem(ex)) { result.FoldersUnreadable++; break; }
                        try
                        {
                            var attrs = info.Attributes;
                            if ((attrs & FileAttributes.ReparsePoint) != 0) { result.LinksSkipped++; continue; }
                            if (options.SkipHiddenAndSystem && (attrs & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                            if ((attrs & FileAttributes.Directory) != 0)
                            {
                                if (options.IncludeSubfolders) pending.Push((DirectoryInfo)info);
                                continue;
                            }
                            var fi = (FileInfo)info;
                            var size = fi.Length;
                            if (size < options.MinSize || size <= 0) continue;
                            var full = fi.FullName;
                            result.Files.Add(new FileCandidate
                            {
                                FullPath = full,
                                RelativePath = full.Length > root.Length + 1 ? full.Substring(root.Length + 1) : fi.Name,
                                Size = size,
                                ModifiedUtc = fi.LastWriteTimeUtc,
                            });
                        }
                        catch (Exception ex) when (IsReadProblem(ex)) { /* one odd entry must not stop the scan */ }
                    }
                }
            }
            return result;
        }
    }
}
