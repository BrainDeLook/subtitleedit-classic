using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Http;
using Nikse.SubtitleEdit.Logic;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms.Ocr
{
    internal static class ClassicPaddleDownload
    {
        public static async Task InstallAsync(Form form, Label status, string url, Action<string> extract)
        {
            var archive = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".7z");
            var result = DialogResult.Cancel;
            using (var cancellation = new CancellationTokenSource())
            {
                FormClosingEventHandler cancelDownload = (sender, args) =>
                {
                    cancellation.Cancel();
                    args.Cancel = true;
                };
                form.FormClosing += cancelDownload;
                try
                {
                    Utilities.SetSecurityProtocol();
                    using (var output = new FileStream(archive, FileMode.CreateNew, FileAccess.Write))
                    using (var client = DownloaderFactory.MakeHttpClient())
                    {
                        var progress = new Progress<float>(value =>
                        {
                            if (!status.IsDisposed)
                            {
                                var percent = Math.Round(value * 100.0, MidpointRounding.AwayFromZero);
                                status.Text = LanguageSettings.Current.General.PleaseWait + "  " + percent + "%";
                            }
                        });
                        await client.DownloadAsync(url, output, progress, cancellation.Token);
                    }

                    cancellation.Token.ThrowIfCancellationRequested();
                    extract(archive);
                    result = DialogResult.OK;
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                {
                }
                catch (Exception exception)
                {
                    MessageBox.Show("Unable to download or extract PaddleOCR." + Environment.NewLine + exception.Message);
                }
                finally
                {
                    form.FormClosing -= cancelDownload;
                    try
                    {
                        File.Delete(archive);
                    }
                    catch (IOException exception)
                    {
                        SeLogger.Error(exception);
                    }
                    catch (UnauthorizedAccessException exception)
                    {
                        SeLogger.Error(exception);
                    }
                }
            }

            if (!form.IsDisposed)
            {
                form.DialogResult = result;
            }
        }
    }
}
