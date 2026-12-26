using System;
using System.Collections.Concurrent;
using System.IO;

namespace Nikse.SubtitleEdit.ClassicConsole
{
    internal sealed class ClassicCliStaging : IDisposable
    {
        private static readonly ConcurrentDictionary<ClassicCliStaging, byte> Active =
            new ConcurrentDictionary<ClassicCliStaging, byte>();

        private readonly string _directory;
        private readonly string[] _files;

        static ClassicCliStaging()
        {
            AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            {
                foreach (var staging in Active.Keys)
                {
                    if (Active.TryRemove(staging, out _))
                    {
                        staging.Dispose();
                    }
                }
            };
        }

        public ClassicCliStaging(string file) : this(null, new[] { file })
        {
        }

        public ClassicCliStaging(string directory, string[] files)
        {
            _directory = directory;
            _files = files;
            Active.TryAdd(this, 0);
        }

        public void BeginBinaryCommit()
        {
            // Only the writer or exit cleanup may take ownership before a binary commit.
            if (!Active.TryRemove(this, out _))
            {
                throw new OperationCanceledException();
            }
        }

        public void Dispose()
        {
            var deleted = true;
            foreach (var file in _files)
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    deleted = false;
                }
            }

            if (_directory != null && Directory.Exists(_directory))
            {
                try
                {
                    // A binary commit may have put recovery backups in the same directory.
                    Directory.Delete(_directory);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    deleted = false;
                }
            }

            if (deleted)
            {
                Active.TryRemove(this, out _);
            }
        }
    }
}
