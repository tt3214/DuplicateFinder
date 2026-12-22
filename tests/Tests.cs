using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using DuplicateFinder.Core;
using DuplicateFinder.Sys;

namespace DuplicateFinder.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static readonly List<string> Failures = new List<string>();
        private static readonly CancellationToken None = CancellationToken.None;

        private static int Main(string[] args)
        {
            var live = args.Contains("--live");

            Run("SizeFormat", () =>
            {
                var c = System.Globalization.CultureInfo.InvariantCulture;
                Assert(SizeFormat.Format(0, c) == "0 bytes" && SizeFormat.Format(1, c) == "1 byte" && SizeFormat.Format(1536, c) == "1.5 KB");
                Assert(SizeFormat.Format(1048575, c) == "1.0 MB");
            });

            // ---- folder guard ----
            Run("FolderGuard refuses Windows drive root, Windows, Program Files, ProgramData and below", () =>
            {
                var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                Assert(FolderGuard.WhyProtected(Path.GetPathRoot(win)) != null, "drive root");
                Assert(FolderGuard.WhyProtected(Path.GetPathRoot(win) + ".") != null, "drive root with dot");
                Assert(FolderGuard.WhyProtected(win) != null && FolderGuard.WhyProtected(win.ToUpperInvariant() + "\\System32") != null);
                Assert(FolderGuard.WhyProtected(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)) != null);
                Assert(FolderGuard.WhyProtected(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + "\\Some App") != null);
                Assert(FolderGuard.WhyProtected(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)) != null);
                Assert(FolderGuard.WhyProtected(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)) != null);
                Assert(FolderGuard.WhyProtected(win + "\\..\\Windows\\Temp") != null, "dot-dot path");
            });
            Run("FolderGuard allows user folders and rejects junk", () =>
            {
                Assert(FolderGuard.WhyProtected(Path.GetTempPath()) == null);
                Assert(FolderGuard.WhyProtected(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)) == null);
                Assert(FolderGuard.WhyProtected("") != null && FolderGuard.WhyProtected("   ") != null && FolderGuard.WhyProtected(null) != null);
                Assert(FolderGuard.WhyProtected("bad|path?") != null);
                // look-alike name must not match by prefix
                Assert(FolderGuard.WhyProtected(Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "Old") == null);
            });

            // ---- hasher ----
            Run("FileHasher: known SHA-256, quick vs whole, empty file", () =>
            {
                using (var t = new Temp())
                {
                    var p = t.File("abc.txt", Encoding.ASCII.GetBytes("abc"));
                    Assert(FileHasher.Sha256(p, -1, None) == "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
                    Assert(FileHasher.Sha256(p, 1, None) != FileHasher.Sha256(p, -1, None));
                    Assert(FileHasher.Sha256(p, 100, None) == FileHasher.Sha256(p, -1, None));
                    Assert(FileHasher.Sha256(t.File("empty", new byte[0]), -1, None) == "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855");
                    var big = Bytes(200000, 7);
                    var a = t.File("big", big);
                    Assert(FileHasher.Sha256(a, FileHasher.QuickBytes, None) == FileHasher.Sha256(t.File("big-head", big.Take(FileHasher.QuickBytes).ToArray()), -1, None));
                }
            });
            Run("FileHasher honours cancellation", () =>
            {
                using (var t = new Temp())
                {
                    var p = t.File("x", Bytes(5000, 1));
                    var cts = new CancellationTokenSource(); cts.Cancel();
                    Throws<OperationCanceledException>(() => FileHasher.Sha256(p, -1, cts.Token));
                }
            });
            Run("FileHasher reads a file another program has open", () =>
            {
                using (var t = new Temp())
                {
                    var p = t.File("open", Bytes(3000, 2));
                    using (new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        Assert(FileHasher.Sha256(p, -1, None).Length == 64);
                }
            });

            // ---- finding ----
            Run("Finds exact duplicates across sub-folders, ignores unique files", () =>
            {
                using (var t = new Temp())
                {
                    var data = Bytes(5000, 3);
                    t.File("a.bin", data); t.File("sub\\b.bin", data); t.File("sub\\deeper\\c.bin", data);
                    t.File("unique.bin", Bytes(5000, 4));
                    var r = DuplicateSearch.Run(t.Root, new ScanOptions(), null, None);
                    Assert(r.Groups.Count == 1, "groups " + r.Groups.Count);
                    Assert(r.Groups[0].Files.Count == 3 && r.Groups[0].Size == 5000 && r.Groups[0].Wasted == 10000);
                    Assert(r.TotalWasted == 10000 && r.DuplicateFiles == 2 && r.FilesChecked == 4);
                    Assert(r.Groups[0].Files.Any(f => f.RelativePath == "sub\\deeper\\c.bin"), "relative path");
                }
            });
            Run("Same size and same first 64 KB but different ending is NOT a duplicate", () =>
            {
                using (var t = new Temp())
                {
                    var a = Bytes(150000, 5); var b = (byte[])a.Clone(); b[149999] ^= 0xFF;
                    t.File("a", a); t.File("b", b);
                    Assert(DuplicateSearch.Run(t.Root, new ScanOptions(), null, None).Groups.Count == 0);
                    t.File("c", a);
                    var r = DuplicateSearch.Run(t.Root, new ScanOptions(), null, None);
                    Assert(r.Groups.Count == 1 && r.Groups[0].Files.Count == 2);
                }
            });
            Run("Same size, different content: separate, no group", () =>
            {
                using (var t = new Temp())
                {
                    t.File("a", Bytes(3000, 1)); t.File("b", Bytes(3000, 2));
                    Assert(DuplicateSearch.Run(t.Root, new ScanOptions(), null, None).Groups.Count == 0);
                }
            });
            Run("Two separate groups, sorted by wasted space", () =>
            {
                using (var t = new Temp())
                {
                    var small = Bytes(2000, 8); var large = Bytes(90000, 9);
                    t.File("s1", small); t.File("s2", small); t.File("l1", large); t.File("l2", large); t.File("l3", large);
                    var r = DuplicateSearch.Run(t.Root, new ScanOptions(), null, None);
                    Assert(r.Groups.Count == 2 && r.Groups[0].Size == 90000 && r.Groups[1].Size == 2000);
                }
            });
            Run("Minimum size (default 1 KB) and empty files", () =>
            {
                using (var t = new Temp())
                {
                    var tiny = Bytes(500, 1);
                    t.File("t1", tiny); t.File("t2", tiny); t.File("e1", new byte[0]); t.File("e2", new byte[0]);
                    Assert(DuplicateSearch.Run(t.Root, new ScanOptions(), null, None).Groups.Count == 0);
                    var r = DuplicateSearch.Run(t.Root, new ScanOptions { MinSize = 100 }, null, None);
                    Assert(r.Groups.Count == 1 && r.Groups[0].Size == 500, "tiny group only; empty files never count");
                    Assert(DuplicateSearch.Run(t.Root, new ScanOptions { MinSize = 0 }, null, None).Groups.Count == 1, "empty files ignored even with min 0");
                }
            });
            Run("Option: sub-folders off", () =>
            {
                using (var t = new Temp())
                {
                    var d = Bytes(2000, 1);
                    t.File("a", d); t.File("sub\\b", d);
                    Assert(DuplicateSearch.Run(t.Root, new ScanOptions { IncludeSubfolders = false }, null, None).Groups.Count == 0);
                    Assert(DuplicateSearch.Run(t.Root, new ScanOptions(), null, None).Groups.Count == 1);
                }
            });
            Run("Option: hidden and system files skipped or included", () =>
            {
                using (var t = new Temp())
                {
                    var d = Bytes(2000, 1);
                    t.File("a", d);
                    File.SetAttributes(t.File("hidden", d), FileAttributes.Hidden);
                    File.SetAttributes(t.File("system", d), FileAttributes.System);
                    Assert(DuplicateSearch.Run(t.Root, new ScanOptions(), null, None).Groups.Count == 0);
                    var r = DuplicateSearch.Run(t.Root, new ScanOptions { SkipHiddenAndSystem = false }, null, None);
                    Assert(r.Groups.Count == 1 && r.Groups[0].Files.Count == 3);
                }
            });
            Run("Hidden folder is skipped with its contents", () =>
            {
                using (var t = new Temp())
                {
                    var d = Bytes(2000, 1);
                    t.File("a", d); t.File("h\\b", d);
                    File.SetAttributes(Path.Combine(t.Root, "h"), FileAttributes.Hidden);
                    Assert(DuplicateSearch.Run(t.Root, new ScanOptions(), null, None).Groups.Count == 0);
                }
            });
            Run("Locked file is counted as unreadable and does not stop the search", () =>
            {
                using (var t = new Temp())
                {
                    var d = Bytes(2000, 1);
                    t.File("a", d); t.File("b", d); var locked = t.File("c", d);
                    using (new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    {
                        var r = DuplicateSearch.Run(t.Root, new ScanOptions(), null, None);
                        Assert(r.Unreadable == 1, "unreadable " + r.Unreadable);
                        Assert(r.Groups.Count == 1 && r.Groups[0].Files.Count == 2);
                    }
                }
            });
            Run("Directory junction is not followed (no loop, no double count)", () =>
            {
                using (var t = new Temp())
                {
                    var d = Bytes(2000, 1);
                    t.File("real\\a", d);
                    var link = Path.Combine(t.Root, "link");
                    if (!MakeJunction(link, Path.Combine(t.Root, "real"))) { Console.WriteLine("    (junction could not be created, skipped)"); return; }
                    t.File("real\\loop-source", Bytes(10, 1));
                    MakeJunction(Path.Combine(t.Root, "real", "back"), t.Root);
                    var r = DuplicateSearch.Run(t.Root, new ScanOptions(), null, None);
                    Assert(r.Groups.Count == 0, "files seen through the junction would have made a group");
                    Assert(r.LinksSkipped >= 2, "links skipped " + r.LinksSkipped);
                    DeleteJunction(Path.Combine(t.Root, "real", "back")); DeleteJunction(link);
                }
            });
            Run("Missing folder throws; cancellation stops the search", () =>
            {
                using (var t = new Temp())
                {
                    Throws<DirectoryNotFoundException>(() => DuplicateSearch.Run(Path.Combine(t.Root, "nope"), new ScanOptions(), null, None));
                    t.File("a", Bytes(2000, 1));
                    var cts = new CancellationTokenSource(); cts.Cancel();
                    Throws<OperationCanceledException>(() => DuplicateSearch.Run(t.Root, new ScanOptions(), null, cts.Token));
                }
            });
            Run("Progress reports stages and totals", () =>
            {
                using (var t = new Temp())
                {
                    var d = Bytes(100000, 1);
                    t.File("a", d); t.File("b", d);
                    var p = new SearchProgress();
                    DuplicateSearch.Run(t.Root, new ScanOptions(), p, None);
                    Assert(p.Stage == "Checking whole files" && p.Total == 2 && p.Done == 2, p.Stage + " " + p.Done + "/" + p.Total);
                }
            });
            Run("Non-ASCII and long-ish names work", () =>
            {
                using (var t = new Temp())
                {
                    var d = Bytes(2000, 6);
                    t.File("Fotos \u00FCber\\\u65E5\u672C\u8A9E.bin", d); t.File("copy of \u00E9\u00E8.bin", d);
                    var r = DuplicateSearch.Run(t.Root, new ScanOptions(), null, None);
                    Assert(r.Groups.Count == 1 && r.Groups[0].Files.Count == 2);
                }
            });

            // ---- selection rules ----
            Run("All but newest / oldest keep exactly one, ties are stable", () =>
            {
                var g = Group(("a", 1), ("b", 3), ("c", 2));
                var n = SelectionRules.AllButNewest(g); var o = SelectionRules.AllButOldest(g);
                Assert(n.Count == 2 && !n.Any(f => f.RelativePath == "b"));
                Assert(o.Count == 2 && !o.Any(f => f.RelativePath == "a"));
                var tie = Group(("z", 5), ("m", 5), ("q", 5));
                Assert(SelectionRules.AllButNewest(tie).Count == 2 && SelectionRules.AllButNewest(tie).All(f => f.RelativePath != "m"), "alphabetical first kept on ties");
                Assert(SelectionRules.AllButOldest(tie).All(f => f.RelativePath != "m"));
            });
            Run("Never allows selecting every copy (Enforce / WouldRemoveEveryCopy)", () =>
            {
                var g1 = Group(("a", 1), ("b", 2)); var g2 = Group(("c", 1), ("d", 2), ("e", 3));
                var groups = new[] { g1, g2 };
                var all = new HashSet<string>(groups.SelectMany(g => g.Files).Select(f => f.FullPath));
                Assert(SelectionRules.WouldRemoveEveryCopy(groups, all));
                var ok = SelectionRules.Enforce(groups, all);
                Assert(ok.Count == 3 && !SelectionRules.WouldRemoveEveryCopy(groups, ok), "one file per group stays");
                var one = new HashSet<string> { g2.Files[1].FullPath };
                Assert(!SelectionRules.WouldRemoveEveryCopy(groups, one) && SelectionRules.Enforce(groups, one).Count == 1);
                Assert(SelectionRules.Enforce(groups, new HashSet<string> { @"X:\not\listed" }).Count == 0, "unknown paths dropped");
                Assert(SelectionRules.Enforce(groups, new HashSet<string>()).Count == 0);
                // helpers never produce a violating selection
                var viaHelper = new HashSet<string>(groups.SelectMany(SelectionRules.AllButNewest).Select(f => f.FullPath));
                Assert(!SelectionRules.WouldRemoveEveryCopy(groups, viaHelper));
            });

            // ---- safe removal ----
            Run("SafeRemover removes only verified copies and never the last one", () =>
            {
                using (var t = new Temp())
                {
                    var d = Bytes(5000, 1);
                    t.File("a", d); t.File("b", d); t.File("c", d);
                    var g = Find(t).Groups.Single();
                    var deleted = new List<string>();
                    var all = new HashSet<string>(g.Files.Select(f => f.FullPath));
                    var rep = SafeRemover.Remove(new[] { g }, all, deleted.Add, None);
                    Assert(rep.Removed == 2 && deleted.Count == 2 && rep.RemovedBytes == 10000, "removed " + rep.Removed);
                    Assert(!deleted.Contains(g.Files[0].FullPath), "first listed copy kept");
                }
            });
            Run("SafeRemover skips a file that changed (same size, different content)", () =>
            {
                using (var t = new Temp())
                {
                    var d = Bytes(5000, 1);
                    t.File("a", d); var b = t.File("b", d);
                    var g = Find(t).Groups.Single();
                    var changed = (byte[])d.Clone(); changed[2500] ^= 1; File.WriteAllBytes(b, changed);
                    var deleted = new List<string>();
                    var rep = SafeRemover.Remove(new[] { g }, new HashSet<string> { b }, deleted.Add, None);
                    Assert(rep.Removed == 0 && rep.Changed == 1 && deleted.Count == 0);
                }
            });
            Run("SafeRemover skips a file whose size changed or that vanished", () =>
            {
                using (var t = new Temp())
                {
                    var d = Bytes(5000, 1);
                    t.File("a", d); var b = t.File("b", d); var c = t.File("c", d);
                    var g = Find(t).Groups.Single();
                    File.AppendAllText(b, "x"); File.Delete(c);
                    var deleted = new List<string>();
                    var rep = SafeRemover.Remove(new[] { g }, new HashSet<string> { b, c }, deleted.Add, None);
                    Assert(rep.Removed == 0 && rep.Changed == 1 && rep.Missing == 1 && deleted.Count == 0, rep.Changed + "/" + rep.Missing);
                }
            });
            Run("SafeRemover keeps everything when the kept copy changed or is gone", () =>
            {
                using (var t = new Temp())
                {
                    var d = Bytes(5000, 1);
                    var a = t.File("a", d); t.File("b", d);
                    var g = Find(t).Groups.Single();
                    var keep = g.Files[0].FullPath; var other = g.Files[1].FullPath;
                    File.WriteAllBytes(keep, Bytes(5000, 99));
                    var deleted = new List<string>();
                    var rep = SafeRemover.Remove(new[] { g }, new HashSet<string> { other }, deleted.Add, None);
                    Assert(rep.Removed == 0 && rep.NoKeptCopy == 1 && deleted.Count == 0, "kept copy changed");
                    File.Delete(keep);
                    rep = SafeRemover.Remove(new[] { g }, new HashSet<string> { other }, deleted.Add, None);
                    Assert(rep.Removed == 0 && rep.NoKeptCopy == 1 && deleted.Count == 0, "kept copy gone");
                }
            });
            Run("SafeRemover: a failing delete is counted and the rest continue", () =>
            {
                using (var t = new Temp())
                {
                    var d = Bytes(5000, 1);
                    t.File("a", d); t.File("b", d); t.File("c", d);
                    var g = Find(t).Groups.Single();
                    var sel = new HashSet<string> { g.Files[1].FullPath, g.Files[2].FullPath };
                    var calls = 0;
                    var rep = SafeRemover.Remove(new[] { g }, sel, p => { calls++; if (calls == 1) throw new IOException("busy"); }, None);
                    Assert(calls == 2 && rep.Failed == 1 && rep.Removed == 1);
                }
            });
            Run("SafeRemover: selection of unlisted paths removes nothing", () =>
            {
                using (var t = new Temp())
                {
                    var d = Bytes(5000, 1);
                    t.File("a", d); t.File("b", d); var outsider = t.File("outsider", Bytes(5000, 5));
                    var g = Find(t).Groups.Single();
                    var deleted = new List<string>();
                    SafeRemover.Remove(new[] { g }, new HashSet<string> { outsider }, deleted.Add, None);
                    Assert(deleted.Count == 0);
                }
            });
            Run("Sample data is a valid, made-up result", () =>
            {
                var r = SampleData.Result();
                Assert(r.Groups.Count >= 4 && r.Groups.All(g => g.Files.Count >= 2 && g.Files.All(f => f.FullPath.StartsWith(@"C:\Sample\"))));
                Assert(r.TotalWasted > 0);
            });

            if (live)
            {
                Run("LIVE: RecycleBin.Send moves a dummy temp file to the Recycle Bin (file leaves its folder)", () =>
                {
                    using (var t = new Temp())
                    {
                        var d = Encoding.ASCII.GetBytes("Duplicate Finder test dummy " + Guid.NewGuid());
                        var big = d.Concat(new byte[2000]).ToArray();
                        var a = t.File("a.txt", big); var b = t.File("b.txt", big);
                        var g = Find(t).Groups.Single();
                        var rep = SafeRemover.Remove(new[] { g }, new HashSet<string>(g.Files.Select(f => f.FullPath)), RecycleBin.Send, None);
                        Assert(rep.Removed == 1, "removed " + rep.Removed);
                        Assert(File.Exists(g.Files[0].FullPath) && !File.Exists(g.Files[1].FullPath), "one copy stays, one is gone");
                    }
                });
            }

            Console.WriteLine();
            Console.WriteLine(_passed + " passed, " + Failures.Count + " failed" + (live ? " (live included)" : ""));
            foreach (var f in Failures) Console.WriteLine("  FAIL " + f);
            return Failures.Count == 0 ? 0 : 1;
        }

        private static SearchResult Find(Temp t) => DuplicateSearch.Run(t.Root, new ScanOptions(), null, None);

        private static DuplicateGroup Group(params (string name, int day)[] files)
        {
            var g = new DuplicateGroup { Hash = "h", Size = 10 };
            foreach (var (name, day) in files)
                g.Files.Add(new FileCandidate { FullPath = @"C:\T\" + name, RelativePath = name, Size = 10, ModifiedUtc = new DateTime(2026, 1, day, 0, 0, 0, DateTimeKind.Utc) });
            return g;
        }

        private static byte[] Bytes(int n, int seed)
        {
            var r = new Random(seed); var b = new byte[n]; r.NextBytes(b); return b;
        }

        private static bool MakeJunction(string link, string target)
        {
            var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            using (var p = System.Diagnostics.Process.Start(psi)) { p.StandardOutput.ReadToEnd(); p.WaitForExit(); return p.ExitCode == 0; }
        }

        private static void DeleteJunction(string link) { try { Directory.Delete(link); } catch (IOException) { } }

        private sealed class Temp : IDisposable
        {
            public readonly string Root = Path.Combine(Path.GetTempPath(), "DupFinderTest_" + Guid.NewGuid().ToString("N"));
            public Temp() { Directory.CreateDirectory(Root); }
            public string File(string rel, byte[] data)
            {
                var p = Path.Combine(Root, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                System.IO.File.WriteAllBytes(p, data);
                return p;
            }
            public void Dispose()
            {
                try
                {
                    // junctions must go first so nothing outside the temp folder could ever be touched
                    foreach (var d in Directory.GetDirectories(Root, "*", SearchOption.AllDirectories).ToList())
                        if (Directory.Exists(d) && (new DirectoryInfo(d).Attributes & FileAttributes.ReparsePoint) != 0) Directory.Delete(d);
                    foreach (var f in Directory.GetFiles(Root, "*", SearchOption.AllDirectories)) System.IO.File.SetAttributes(f, FileAttributes.Normal);
                    Directory.Delete(Root, true);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Console.WriteLine("    (temp cleanup issue: " + ex.Message + ")"); }
            }
        }

        private static void Run(string name, Action test)
        {
            try { test(); _passed++; Console.WriteLine("ok   " + name); }
            catch (Exception ex) { Failures.Add(name + ": " + ex.Message); Console.WriteLine("FAIL " + name + ": " + ex.Message); }
        }

        private static void Assert(bool condition, string message = "assertion failed") { if (!condition) throw new Exception(message); }

        private static void Throws<T>(Action a) where T : Exception
        {
            try { a(); } catch (T) { return; }
            throw new Exception("expected " + typeof(T).Name);
        }
    }
}
