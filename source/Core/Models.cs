using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace DuplicateFinder.Core
{
    public sealed class ScanOptions
    {
        public bool IncludeSubfolders = true;
        public long MinSize = 1024;
        public bool SkipHiddenAndSystem = true;
    }

    public sealed class FileCandidate
    {
        public string FullPath;
        /// <summary>Path relative to the chosen folder.</summary>
        public string RelativePath;
        public long Size;
        public DateTime ModifiedUtc;
    }

    public sealed class DuplicateGroup
    {
        public string Hash;
        public long Size;
        public List<FileCandidate> Files = new List<FileCandidate>();
        public long Wasted => Files.Count < 2 ? 0 : Size * (Files.Count - 1);
    }

    /// <summary>Live numbers the screen reads while the search runs on another thread.</summary>
    public sealed class SearchProgress
    {
        private long _done;
        private long _total;
        private long _unreadable;
        public volatile string Stage = "";
        public volatile string Current = "";
        public long Done => Interlocked.Read(ref _done);
        public long Total => Interlocked.Read(ref _total);
        public long Unreadable => Interlocked.Read(ref _unreadable);
        internal void SetStage(string stage, long total) { Stage = stage; Interlocked.Exchange(ref _total, total); Interlocked.Exchange(ref _done, 0); }
        internal void Step() => Interlocked.Increment(ref _done);
        internal void AddUnreadable() => Interlocked.Increment(ref _unreadable);
    }

    public sealed class SearchResult
    {
        public List<DuplicateGroup> Groups = new List<DuplicateGroup>();
        public long FilesChecked;
        public long Unreadable;
        public long LinksSkipped;
        public long FoldersUnreadable;
        public long TotalWasted => Groups.Sum(g => g.Wasted);
        public long DuplicateFiles => Groups.Sum(g => g.Files.Count - 1);
    }
}
