using System;
using System.Collections.Generic;

namespace DuplicateFinder.Core
{
    /// <summary>Made-up results for screenshots (WUH_SAMPLE=1), so a real PC's files are never shown.</summary>
    public static class SampleData
    {
        public static SearchResult Result()
        {
            FileCandidate F(string rel, long size, int y, int m, int d) =>
                new FileCandidate { FullPath = @"C:\Sample\" + rel, RelativePath = rel, Size = size, ModifiedUtc = new DateTime(y, m, d, 10, 30, 0, DateTimeKind.Utc) };
            DuplicateGroup G(string hash, long size, params FileCandidate[] files) =>
                new DuplicateGroup { Hash = hash, Size = size, Files = new List<FileCandidate>(files) };
            var r = new SearchResult { FilesChecked = 1842, Unreadable = 2, LinksSkipped = 1 };
            r.Groups.Add(G("a1", 48_300_000, F(@"Videos\Birthday party.mp4", 48_300_000, 2025, 6, 14), F(@"Backup\Birthday party.mp4", 48_300_000, 2025, 6, 14), F(@"Downloads\Birthday party (1).mp4", 48_300_000, 2025, 8, 2)));
            r.Groups.Add(G("b2", 6_420_000, F(@"Holiday photos\IMG_2041.jpg", 6_420_000, 2025, 7, 21), F(@"Holiday photos\Best\IMG_2041.jpg", 6_420_000, 2025, 9, 3)));
            r.Groups.Add(G("c3", 2_150_000, F(@"Documents\Budget 2026.xlsx", 2_150_000, 2026, 1, 9), F(@"Documents\Old\Budget 2026 copy.xlsx", 2_150_000, 2026, 1, 9), F(@"Desktop\Budget 2026.xlsx", 2_150_000, 2026, 2, 17)));
            r.Groups.Add(G("d4", 310_000, F(@"Music\Podcast intro.mp3", 310_000, 2024, 11, 5), F(@"Downloads\Podcast intro.mp3", 310_000, 2025, 3, 30)));
            r.Groups.Add(G("e5", 18_500, F(@"Documents\Letter to landlord.docx", 18_500, 2026, 3, 3), F(@"Documents\Letter to landlord - final.docx", 18_500, 2026, 3, 4)));
            return r;
        }
    }
}
