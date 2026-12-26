using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    internal static class DownloadDialog
    {
        public static async Task<bool> WaitAsync(Form owner, Task download, CancellationTokenSource cancellation)
        {
            void CancelDownload(object sender, FormClosingEventArgs e)
            {
                e.Cancel = true;
                cancellation.Cancel();
            }

            owner.FormClosing += CancelDownload;
            try
            {
                await download;
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                // User cancellation is handled below, including a race with successful completion.
            }
            finally
            {
                owner.FormClosing -= CancelDownload;
            }

            if (!cancellation.IsCancellationRequested)
            {
                return !owner.IsDisposed;
            }

            await Task.Yield();
            if (!owner.IsDisposed)
            {
                owner.DialogResult = DialogResult.Cancel;
                if (!owner.Modal)
                {
                    owner.Close();
                }
            }

            return false;
        }
    }

    internal sealed class TemporaryDownload : IDisposable
    {
        private readonly string _path;

        public TemporaryDownload(string path)
        {
            _path = path;
        }

        public void Dispose()
        {
            try
            {
                File.Delete(_path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
