using System;
using System.IO;
using System.Linq;

namespace DuplicateFinder.Core
{
    /// <summary>Refuses folders where removing files could break Windows or installed programs.</summary>
    public static class FolderGuard
    {
        /// <summary>A plain-English reason when the folder should not be used, or null when it is fine.</summary>
        public static string WhyProtected(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return "Choose a folder first.";
            string full;
            try { full = Path.GetFullPath(folder.Trim()).TrimEnd('\\'); }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException) { return "That is not a valid folder."; }

            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var winDriveRoot = string.IsNullOrEmpty(windows) ? "" : (Path.GetPathRoot(windows) ?? "").TrimEnd('\\');
            if (winDriveRoot.Length > 0 && string.Equals(full, winDriveRoot, StringComparison.OrdinalIgnoreCase))
                return "This is the top of the Windows drive. Choose a folder with your own files inside it.";

            var protectedRoots = new[]
            {
                windows,
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            };
            foreach (var p in protectedRoots.Where(p => !string.IsNullOrEmpty(p)).Select(p => p.TrimEnd('\\')))
                if (string.Equals(full, p, StringComparison.OrdinalIgnoreCase) || full.StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase))
                    return "This folder belongs to Windows or to installed programs. Removing files here can stop them working. Choose a folder with your own files.";
            return null;
        }
    }
}
