using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DuplicateFinder.Core;
using DuplicateFinder.Sys;
using WUH.Shared;

namespace DuplicateFinder.UI
{
    public sealed class MainForm : UtilityForm
    {
        private const string AppName = "Duplicate Finder";
        private readonly bool _sample;
        private readonly StatusPanel _status;
        private readonly TextBox _folder;
        private readonly Button _choose, _find, _cancel, _recycle, _keepNewest, _keepOldest, _clear, _openLocation;
        private readonly CheckBox _subfolders, _skipHidden;
        private readonly NumericUpDown _minKb;
        private readonly ThemedListView _list;
        private readonly Label _summary;
        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer { Interval = 200 };
        private CancellationTokenSource _cts;
        private SearchProgress _progress;
        private SearchResult _result;
        private string _root = "";
        private bool _busy;
        private bool _updating;

        public MainForm(string[] args) : base(AppName, "Find files with identical content and move the extra copies to the Recycle Bin.", 760)
        {
            _sample = Environment.GetEnvironmentVariable("WUH_SAMPLE") == "1";

            Root.Controls.Add(FieldLabel("Folder to search"));
            var pick = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, S(2), 0, S(6)) };
            _folder = new TextBox
            {
                Width = S(440), Font = new Font("Segoe UI", 10f), BackColor = Theme.InputBackground, ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, S(4), S(8), 0), AccessibleName = "Folder to search",
            };
            _choose = SecondaryButton("Choose folder...", 130);
            _choose.Margin = new Padding(0, 0, S(8), 0);
            _find = PrimaryButton("Find duplicates", 130);
            _find.Margin = new Padding(0, 0, S(8), 0);
            _cancel = SecondaryButton("Cancel", 80);
            _cancel.Margin = Padding.Empty;
            _cancel.Visible = false;
            pick.Controls.AddRange(new Control[] { _folder, _choose, _find, _cancel });
            Root.Controls.Add(pick);

            var opts = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, S(4)) };
            _subfolders = Option("Include sub-folders");
            _subfolders.Checked = true;
            _skipHidden = Option("Skip hidden and system files");
            _skipHidden.Checked = true;
            var minLabel = new Label { Text = "Ignore files smaller than", AutoSize = true, ForeColor = Theme.Text, Margin = new Padding(S(8), S(9), S(6), 0), UseMnemonic = false };
            _minKb = new NumericUpDown
            {
                Minimum = 0, Maximum = 10000000, Value = 1, Width = S(80), BackColor = Theme.InputBackground, ForeColor = Theme.Text,
                Margin = new Padding(0, S(6), S(6), 0), AccessibleName = "Minimum file size in kilobytes",
            };
            var kb = new Label { Text = "KB", AutoSize = true, ForeColor = Theme.Text, Margin = new Padding(0, S(9), 0, 0), UseMnemonic = false };
            opts.Controls.AddRange(new Control[] { _subfolders, _skipHidden, minLabel, _minKb, kb });
            Root.Controls.Add(opts);

            _status = NewStatusPanel();
            _status.Visible = false;
            Root.Controls.Add(_status);

            _list = new ThemedListView(Theme)
            {
                Size = new Size(ContentWidth, S(260)), Margin = new Padding(0, S(2), 0, S(6)),
                MultiSelect = true, AccessibleName = "Duplicate files", ShowItemToolTips = true,
            };
            _list.Columns.Add("File", S(380));
            _list.Columns.Add("Size", S(130));
            _list.Columns.Add("Modified", S(150));
            _list.SelectedIndexChanged += (s, e) => OnSelectionChanged();
            _list.DoubleClick += (s, e) => OpenLocation();
            Root.Controls.Add(_list);

            var helpers = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, S(4)) };
            _keepNewest = SecondaryButton("Select all but the newest", 190);
            _keepOldest = SecondaryButton("Select all but the oldest", 190);
            _clear = SecondaryButton("Clear selection", 130);
            _openLocation = SecondaryButton("Open file location", 160);
            foreach (var b in new[] { _keepNewest, _keepOldest, _clear }) b.Margin = new Padding(0, 0, S(8), 0);
            _openLocation.Margin = Padding.Empty;
            helpers.Controls.AddRange(new Control[] { _keepNewest, _keepOldest, _clear, _openLocation });
            Root.Controls.Add(helpers);

            _summary = new Label { AutoSize = true, ForeColor = Theme.MutedText, Font = new Font("Segoe UI", 8.75f), Margin = new Padding(0, S(2), 0, S(10)), UseMnemonic = false };
            Root.Controls.Add(_summary);

            _recycle = PrimaryButton("Move selected to Recycle Bin", 230);
            var close = SecondaryButton("Close");
            Root.Controls.Add(ButtonRow(close, _recycle));
            Root.Controls.Add(FooterLabel("Version " + Version + "  -  Files are only moved to the Recycle Bin, never deleted for good, and at least one copy of each file always stays. Nothing is sent over the internet."));

            _choose.Click += (s, e) => ChooseFolder();
            _find.Click += (s, e) => StartSearch();
            _cancel.Click += (s, e) => _cts?.Cancel();
            _keepNewest.Click += (s, e) => SelectBy(SelectionRules.AllButNewest);
            _keepOldest.Click += (s, e) => SelectBy(SelectionRules.AllButOldest);
            _clear.Click += (s, e) => { _list.SelectedItems.Clear(); };
            _openLocation.Click += (s, e) => OpenLocation();
            _recycle.Click += (s, e) => RecycleSelected();
            close.Click += (s, e) => Close();
            _folder.KeyPress += (s, e) => { if (e.KeyChar == (char)Keys.Enter) { e.Handled = true; StartSearch(); } };
            _timer.Tick += (s, e) => ShowProgress();
            Disposed += (s, e) => _timer.Dispose();
            FormClosing += (s, e) => _cts?.Cancel();
            AcceptButton = _find;
            CancelButton = close;
            UpdateButtons();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_sample)
            {
                _folder.Text = @"C:\Sample";
                _root = @"C:\Sample";
                _result = SampleData.Result();
                ShowResult();
                SelectBy(SelectionRules.AllButNewest);
            }
            else _folder.Focus();
        }

        private void ChooseFolder()
        {
            using (var dialog = new FolderBrowserDialog { Description = "Choose the folder to search for duplicates", ShowNewFolderButton = false })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK) _folder.Text = dialog.SelectedPath;
            }
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _find.Enabled = _choose.Enabled = _folder.Enabled = _subfolders.Enabled = _skipHidden.Enabled = _minKb.Enabled = !busy;
            _cancel.Visible = busy;
            UseWaitCursor = false;
            UpdateButtons();
        }

        private void StartSearch()
        {
            if (_busy) return;
            var path = _folder.Text.Trim();
            var why = FolderGuard.WhyProtected(path);
            if (why != null) { _status.Show(StatusKind.Warning, "This folder cannot be searched.", why); _status.Visible = true; return; }
            if (!Directory.Exists(path)) { _status.Show(StatusKind.Warning, "That folder was not found.", "Check the path or choose the folder again."); _status.Visible = true; return; }

            var options = new ScanOptions { IncludeSubfolders = _subfolders.Checked, SkipHiddenAndSystem = _skipHidden.Checked, MinSize = (long)_minKb.Value * 1024 };
            _list.Items.Clear();
            _result = null;
            _root = Path.GetFullPath(path).TrimEnd('\\');
            _cts = new CancellationTokenSource();
            _progress = new SearchProgress();
            var cts = _cts;
            var progress = _progress;
            SetBusy(true);
            ShowProgress();
            _timer.Start();
            if (_sample) { _timer.Stop(); _result = SampleData.Result(); SetBusy(false); ShowResult(); return; }
            Task.Run(() => DuplicateSearch.Run(_root, options, progress, cts.Token)).ContinueWith(t =>
            {
                try { BeginInvoke((Action)(() => SearchFinished(t, cts))); } catch (InvalidOperationException) { }
            });
        }

        private void SearchFinished(Task<SearchResult> t, CancellationTokenSource cts)
        {
            _timer.Stop();
            cts.Dispose();
            SetBusy(false);
            if (t.IsCanceled || (t.IsFaulted && t.Exception.InnerExceptions.OfType<OperationCanceledException>().Any()))
            {
                _status.Show(StatusKind.Info, "Search cancelled.", "Nothing was changed.");
                _status.Visible = true;
                UpdateButtons();
                return;
            }
            if (t.IsFaulted)
            {
                var ex = t.Exception.GetBaseException();
                _status.Show(StatusKind.Error, "The search could not finish.", ex is DirectoryNotFoundException ? "The folder was not found." : "Windows reported a problem reading the folder.");
                _status.Visible = true;
                return;
            }
            _result = t.Result;
            ShowResult();
        }

        private void ShowProgress()
        {
            var p = _progress;
            if (p == null) return;
            var msg = p.Stage + (p.Total > 0 ? "... " + p.Done + " of " + p.Total + " files" : "...");
            var detail = "Now in: " + Shorten(p.Current, 90) + (p.Unreadable > 0 ? "  (" + p.Unreadable + " unreadable)" : "");
            _status.Show(StatusKind.Progress, msg, detail);
            _status.Visible = true;
        }

        private static string Shorten(string s, int max) => string.IsNullOrEmpty(s) || s.Length <= max ? (s ?? "") : "..." + s.Substring(s.Length - max + 3);

        private void ShowResult()
        {
            _updating = true;
            _list.BeginUpdate();
            _list.Items.Clear();
            var n = 0;
            foreach (var g in _result.Groups)
            {
                n++;
                var head = new ListViewItem("Group " + n + ": " + g.Files.Count + " identical files, " + SizeFormat.Format(g.Size) + " each") { Tag = g, ToolTipText = "SHA-256 " + g.Hash };
                head.SubItems.Add(SizeFormat.Format(g.Wasted) + " extra");
                head.SubItems.Add("");
                _list.Items.Add(head);
                foreach (var f in g.Files)
                {
                    var item = new ListViewItem("    " + f.RelativePath) { Tag = f, ToolTipText = f.FullPath };
                    item.SubItems.Add(SizeFormat.Format(f.Size));
                    item.SubItems.Add(f.ModifiedUtc.ToLocalTime().ToString("g"));
                    _list.Items.Add(item);
                }
            }
            _list.EndUpdate();
            _list.FillLastColumn();
            _updating = false;

            var skipped = new List<string>();
            if (_result.Unreadable > 0) skipped.Add(SizeFormat.Count(_result.Unreadable, "file", "files") + " could not be read");
            if (_result.FoldersUnreadable > 0) skipped.Add(SizeFormat.Count(_result.FoldersUnreadable, "folder", "folders") + " could not be opened");
            if (_result.LinksSkipped > 0) skipped.Add(SizeFormat.Count(_result.LinksSkipped, "link", "links") + " not followed");
            var detail = skipped.Count > 0 ? "Skipped: " + string.Join(", ", skipped) + "." : null;
            if (_result.Groups.Count == 0)
                _status.Show(StatusKind.Success, "No duplicates found.", "Checked " + SizeFormat.Count(_result.FilesChecked, "file", "files") + "." + (detail != null ? " " + detail : ""));
            else
                _status.Show(StatusKind.Info,
                    SizeFormat.Count(_result.Groups.Count, "group", "groups") + " of duplicates. " + SizeFormat.Format(_result.TotalWasted) + " could be freed.",
                    "Checked " + SizeFormat.Count(_result.FilesChecked, "file", "files") + ", " + SizeFormat.Count(_result.DuplicateFiles, "extra copy", "extra copies") + "." + (detail != null ? " " + detail : ""));
            _status.Visible = true;
            UpdateButtons();
        }

        private DuplicateGroup GroupOf(FileCandidate f) => _result?.Groups.FirstOrDefault(g => g.Files.Contains(f));

        private List<FileCandidate> SelectedFiles() => _list.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag).OfType<FileCandidate>().ToList();

        private void OnSelectionChanged()
        {
            if (_updating) return;
            // Group heading rows only label a group; they cannot be selected.
            var headings = _list.SelectedItems.Cast<ListViewItem>().Where(i => i.Tag is DuplicateGroup).ToList();
            if (headings.Count > 0)
            {
                _updating = true;
                foreach (var h in headings) h.Selected = false;
                _updating = false;
            }
            UpdateButtons();
        }

        private void SelectBy(Func<DuplicateGroup, List<FileCandidate>> pick)
        {
            if (_result == null) return;
            var chosen = new HashSet<FileCandidate>(_result.Groups.SelectMany(g => pick(g)));
            _updating = true;
            _list.BeginUpdate();
            foreach (ListViewItem i in _list.Items) i.Selected = i.Tag is FileCandidate f && chosen.Contains(f);
            _list.EndUpdate();
            _updating = false;
            UpdateButtons();
        }

        private bool EveryCopySelected(out DuplicateGroup offender)
        {
            offender = null;
            if (_result == null) return false;
            var paths = new HashSet<string>(SelectedFiles().Select(f => f.FullPath), StringComparer.OrdinalIgnoreCase);
            offender = _result.Groups.FirstOrDefault(g => g.Files.All(f => paths.Contains(f.FullPath)));
            return offender != null;
        }

        private void UpdateButtons()
        {
            var has = _result != null && _result.Groups.Count > 0 && !_busy;
            _keepNewest.Enabled = _keepOldest.Enabled = has;
            var files = SelectedFiles();
            _clear.Enabled = has && files.Count > 0;
            _openLocation.Enabled = has && files.Count > 0;
            DuplicateGroup bad;
            var all = EveryCopySelected(out bad);
            _recycle.Enabled = has && files.Count > 0 && !all;
            if (all && !_busy)
            {
                _summary.Text = "Every copy in one group is selected. Unselect at least one file in each group to keep it.";
                _summary.ForeColor = Theme.MutedText;
            }
            else
            {
                var size = files.Sum(f => f.Size);
                _summary.Text = files.Count == 0 ? "Select the copies to remove. Double-click a file to open its location."
                    : SizeFormat.Count(files.Count, "file", "files") + " selected, " + SizeFormat.Format(size) + " would be freed.";
            }
        }

        private void OpenLocation()
        {
            if (_sample) return;
            var f = SelectedFiles().FirstOrDefault();
            if (f == null) return;
            try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + f.FullPath + "\"") { UseShellExecute = true }); }
            catch (Win32Exception) { _status.Show(StatusKind.Warning, "File Explorer could not be opened."); _status.Visible = true; }
        }

        private void RecycleSelected()
        {
            if (_busy || _result == null) return;
            DuplicateGroup bad;
            if (EveryCopySelected(out bad)) { UpdateButtons(); return; }
            var files = SelectedFiles();
            if (files.Count == 0) return;
            var size = files.Sum(f => f.Size);
            var question = "Move " + SizeFormat.Count(files.Count, "file", "files") + " (" + SizeFormat.Format(size) + ") to the Recycle Bin?\n\n" +
                           "Each file is checked again first, and skipped if it has changed. At least one copy of every file stays. You can restore files from the Recycle Bin.";
            if (MessageBox.Show(this, question, "Move to Recycle Bin", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            if (_sample) return;

            var paths = new HashSet<string>(files.Select(f => f.FullPath), StringComparer.OrdinalIgnoreCase);
            var groups = _result.Groups.ToList();
            _cts = new CancellationTokenSource();
            var cts = _cts;
            SetBusy(true);
            UseWaitCursor = true;
            _status.Show(StatusKind.Progress, "Checking and moving files...", "You can cancel. Files already moved stay in the Recycle Bin.");
            _status.Visible = true;
            Task.Run(() => SafeRemover.Remove(groups, paths, RecycleBin.Send, cts.Token)).ContinueWith(t =>
            {
                try { BeginInvoke((Action)(() => RecycleFinished(t, cts))); } catch (InvalidOperationException) { }
            });
        }

        private void RecycleFinished(Task<RemoveReport> t, CancellationTokenSource cts)
        {
            cts.Dispose();
            SetBusy(false);
            if (t.IsFaulted || t.IsCanceled)
            {
                _status.Show(StatusKind.Warning, "Stopped before everything was moved.", "Search again to see what is left.");
                _result = null;
                _list.Items.Clear();
                UpdateButtons();
                return;
            }
            var r = t.Result;
            var gone = new HashSet<string>(r.RemovedPaths, StringComparer.OrdinalIgnoreCase);
            foreach (var g in _result.Groups) g.Files.RemoveAll(f => gone.Contains(f.FullPath));
            _result.Groups.RemoveAll(g => g.Files.Count < 2);
            ShowResult();
            var skipped = new List<string>();
            if (r.Changed > 0) skipped.Add(r.Changed + " changed");
            if (r.Missing > 0) skipped.Add(r.Missing + " missing");
            if (r.NoKeptCopy > 0) skipped.Add(r.NoKeptCopy + " without a verified copy left");
            if (r.Failed > 0) skipped.Add(r.Failed + " could not be moved");
            _status.Show(r.Skipped == 0 ? StatusKind.Success : StatusKind.Warning,
                "Moved " + SizeFormat.Count(r.Removed, "file", "files") + " (" + SizeFormat.Format(r.RemovedBytes) + ") to the Recycle Bin.",
                r.Skipped == 0 ? "You can restore them from the Recycle Bin." : "Skipped: " + string.Join(", ", skipped) + ". Search again to refresh the list.");
            _status.Visible = true;
        }
    }
}
