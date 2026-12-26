using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Http;
using Nikse.SubtitleEdit.Logic;
using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms.Ocr
{
    public sealed partial class DownloadTesseract5 : Form
    {
        public const string TesseractVersion = "5.5.5";
        public const string TesseractDownloadUrl = "https://github.com/SubtitleEdit/support-files/releases/download/tesseract555/Tesseract555.zip";
        public const string TesseractSha256 = "5f15ed2797d2f3fef0294d99d1a3d2ecc371e3cb41a511607219e1414a288a31";
        public static bool UpdateDeclined { get; set; }
        private readonly CancellationTokenSource _cancellationTokenSource;

        public DownloadTesseract5(string version)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);
            Text = LanguageSettings.Current.GetTesseractDictionaries.Download + " Tesseract " + version;
            labelPleaseWait.Text = LanguageSettings.Current.General.PleaseWait;
            labelDescription1.Text = LanguageSettings.Current.GetTesseractDictionaries.Download + " Tesseract OCR";
            _cancellationTokenSource = new CancellationTokenSource();
        }

        private async void DownloadTesseract5_Shown(object sender, EventArgs e)
        {
            try
            {
                Utilities.SetSecurityProtocol();
                using (var httpClient = DownloaderFactory.MakeHttpClient())
                using (var downloadStream = new MemoryStream())
                {
                    var downloadTask = httpClient.DownloadAsync(TesseractDownloadUrl, downloadStream, new Progress<float>((progress) =>
                    {
                        if (IsDisposed || _cancellationTokenSource.IsCancellationRequested) return;
                        var pct = (int)Math.Round(progress * 100.0, MidpointRounding.AwayFromZero);
                        labelPleaseWait.Text = LanguageSettings.Current.General.PleaseWait + "  " + pct + "%";
                    }), _cancellationTokenSource.Token);

                    if (!await DownloadDialog.WaitAsync(this, downloadTask, _cancellationTokenSource))
                    {
                        return;
                    }
                    CompleteDownload(downloadStream);
                }
            }
            catch (Exception exception)
            {
                labelPleaseWait.Text = string.Empty;
                Cursor = Cursors.Default;
                MessageBox.Show($"Unable to download {TesseractDownloadUrl}!" + Environment.NewLine + Environment.NewLine +
                                exception.Message + Environment.NewLine + Environment.NewLine + exception.StackTrace);
                DialogResult = DialogResult.Cancel;
            }
        }

        private void CompleteDownload(Stream downloadStream)
        {
            InstallArchive(downloadStream, Configuration.TesseractDirectory, TesseractSha256);

            Cursor = Cursors.Default;
            labelPleaseWait.Text = string.Empty;
            Cursor = Cursors.Default;
            DialogResult = DialogResult.OK;
        }

        public static bool IsOutdated(string folder)
        {
            if (!File.Exists(Path.Combine(folder, "tesseract.exe"))) return false;
            var stamp = Path.Combine(folder, "version.txt");
            return !File.Exists(stamp) || !Version.TryParse(File.ReadAllText(stamp).Trim(), out var installed) || installed < new Version(TesseractVersion);
        }

        // Downloaded bytes enter the application here; validate before changing an installed runtime.
        internal static void InstallArchive(Stream archive, string folder, string expectedSha256)
        {
            archive.Position = 0;
            using (var sha = SHA256.Create())
            {
                var actual = BitConverter.ToString(sha.ComputeHash(archive)).Replace("-", "").ToLowerInvariant();
                if (!string.Equals(actual, expectedSha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Tesseract archive SHA256 differs from the published release.");
            }
            archive.Position = 0;
            var root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            using (var zip = ZipExtractor.Open(archive))
            {
                var entries = zip.ReadCentralDir();
                foreach (var entry in entries)
                {
                    var target = Path.GetFullPath(Path.Combine(root, entry.FilenameInZip));
                    if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Tesseract archive entry leaves its installation directory.");
                }
                if (!entries.Exists(entry => entry.FilenameInZip.Equals("tesseract.exe", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("Tesseract archive contains no executable.");
                Directory.CreateDirectory(root);
                foreach (var entry in entries)
                {
                    var target = Path.Combine(root, entry.FilenameInZip);
                    if (File.Exists(target) && entry.FilenameInZip.EndsWith(".traineddata", StringComparison.OrdinalIgnoreCase)) continue;
                    zip.ExtractFile(entry, target);
                }
            }
            File.WriteAllText(Path.Combine(root, "version.txt"), TesseractVersion);
            UpdateDeclined = false;
        }
    }
}
