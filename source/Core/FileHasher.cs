using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;

namespace DuplicateFinder.Core
{
    public static class FileHasher
    {
        public const int QuickBytes = 64 * 1024;

        /// <summary>SHA-256 (hex) of the first <paramref name="maxBytes"/> bytes, or of the whole file when maxBytes is negative.</summary>
        public static string Sha256(string path, long maxBytes, CancellationToken token)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 81920, FileOptions.SequentialScan))
            using (var sha = SHA256.Create())
            {
                var buffer = new byte[81920];
                long remaining = maxBytes < 0 ? long.MaxValue : maxBytes;
                while (remaining > 0)
                {
                    token.ThrowIfCancellationRequested();
                    var want = (int)Math.Min(buffer.Length, remaining);
                    var n = fs.Read(buffer, 0, want);
                    if (n <= 0) break;
                    sha.TransformBlock(buffer, 0, n, null, 0);
                    remaining -= n;
                }
                sha.TransformFinalBlock(new byte[0], 0, 0);
                return BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
