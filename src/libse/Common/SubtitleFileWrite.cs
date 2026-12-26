using System;
using System.IO;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace Nikse.SubtitleEdit.Core.Common
{
    public static class SubtitleFileWrite
    {
        public static void Text(string path, string content, Encoding encoding)
        {
            Write(path, stream =>
            {
                using var writer = new StreamWriter(stream, encoding, 4096, leaveOpen: true);
                writer.Write(content);
            });
        }

        public static void Write(string path, Action<Stream> write)
        {
            path = Path.GetFullPath(path);
            var temp = Path.Combine(Path.GetDirectoryName(path), Path.GetRandomFileName());
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    write(stream);
                    stream.Flush(flushToDisk: true);
                }

                if (File.Exists(path))
                {
                    try
                    {
                        File.Replace(temp, path, null);
                    }
                    catch (Exception ex) when (CanRetryCommit(ex) && File.Exists(temp) && File.Exists(path))
                    {
                        if (!MoveFileEx(temp, path, 1))
                        {
                            var error = Marshal.GetLastWin32Error();
                            throw new IOException(new Win32Exception(error).Message, unchecked((int)0x80070000) | error);
                        }
                    }
                }
                else
                {
                    try
                    {
                        File.Move(temp, path);
                    }
                    catch (Exception ex) when (CanRetryCommit(ex))
                    {
                        File.Copy(temp, path, overwrite: false);
                    }
                }
            }
            finally
            {
                try { File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static bool CanRetryCommit(Exception error) => error is FileNotFoundException or NotSupportedException ||
            error is IOException { HResult: unchecked((int)0x80070001) or unchecked((int)0x80070032) };

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveFileEx(string existingFileName, string newFileName, int flags);
    }
}
