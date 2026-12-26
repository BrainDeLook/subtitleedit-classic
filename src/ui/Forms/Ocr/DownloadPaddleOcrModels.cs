using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using SevenZipExtractor;
using System;
using System.IO;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms.Ocr
{
    public sealed partial class DownloadPaddleOcrModels : Form
    {
        public const string DownloadUrl = "https://github.com/timminator/PaddleOCR-Standalone/releases/download/v1.3.0/PaddleOCR.PP-OCRv5.support.files.VideOCR.7z";

        public DownloadPaddleOcrModels()
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);
            Text = LanguageSettings.Current.GetTesseractDictionaries.Download + " Paddle OCR models";
            labelPleaseWait.Text = LanguageSettings.Current.General.PleaseWait;
            labelDescription1.Text = "Downloading Paddle OCR models";
        }

        private async void DownloadTesseract5_Shown(object sender, EventArgs e)
        {
            await ClassicPaddleDownload.InstallAsync(this, labelPleaseWait, DownloadUrl, CompleteDownload);
        }

        private void CompleteDownload(string downloadStream)
        {
            if (!File.Exists(downloadStream) || new FileInfo(downloadStream).Length == 0)
            {
                throw new Exception("No content downloaded - missing file or no internet connection!" + Environment.NewLine +
                                    $"For more info see: {Path.Combine(Configuration.DataDirectory, "error_log.txt")}");
            }

            var dictionaryFolder = Configuration.PaddleOcrDirectory;
            if (!Directory.Exists(dictionaryFolder))
            {
                Directory.CreateDirectory(dictionaryFolder);
            }

            Extract7Zip(downloadStream, dictionaryFolder, "PaddleOCR.PP-OCRv5.support.files");
            Cursor = Cursors.Default;
            labelPleaseWait.Text = string.Empty;
            Cursor = Cursors.Default;
        }

        private void Extract7Zip(string tempFileName, string dir, string skipFolderLevel)
        {
            Text = string.Format(LanguageSettings.Current.Settings.ExtractingX, string.Empty);
            labelDescription1.Text = string.Format(LanguageSettings.Current.Settings.ExtractingX, "PaddleOCR");
            labelDescription1.Refresh();

            using (var archiveFile = new ArchiveFile(tempFileName))
            {
                archiveFile.Extract(entry =>
                {
                    var entryFullName = entry.FileName;
                    if (!string.IsNullOrEmpty(skipFolderLevel) && entryFullName.StartsWith(skipFolderLevel))
                    {
                        entryFullName = entryFullName.Substring(skipFolderLevel.Length);
                    }

                    entryFullName = entryFullName.Replace('/', Path.DirectorySeparatorChar);
                    entryFullName = entryFullName.TrimStart(Path.DirectorySeparatorChar);
                    if (string.IsNullOrEmpty(entryFullName))
                    {
                        return null;
                    }

                    var fullFileName = Logic.SpeechToText.ClassicSpeechDownload.SafeArchivePath(dir, entryFullName);

                    var fullPath = Path.GetDirectoryName(fullFileName);
                    if (fullPath == null)
                    {
                        return null;
                    }

                    var displayName = entryFullName;
                    if (displayName.Length > 30)
                    {
                        displayName = "..." + displayName.Remove(0, displayName.Length - 26).Trim();
                    }

                    labelPleaseWait.Text = string.Format(LanguageSettings.Current.Settings.ExtractingX, $"{displayName}");
                    labelPleaseWait.Refresh();

                    return fullFileName;
                });
            }
        }
    }
}
