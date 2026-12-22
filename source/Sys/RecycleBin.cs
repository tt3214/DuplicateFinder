using Microsoft.VisualBasic.FileIO;

namespace DuplicateFinder.Sys
{
    /// <summary>Moves a file to the Recycle Bin. There is no permanent-delete path in this app.</summary>
    public static class RecycleBin
    {
        public static void Send(string path) =>
            FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
    }
}
