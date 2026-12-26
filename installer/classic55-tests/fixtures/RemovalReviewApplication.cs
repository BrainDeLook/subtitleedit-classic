// Isolated native UI host for interactive review; never opens or saves the user's project.
using System;
using System.IO;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic.VideoOcr;

internal static class RemovalReviewApplication
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        var root = AppDomain.CurrentDomain.BaseDirectory;
        foreach (var name in new[] { "DataDirectory", "SettingsFileName", "DictionariesDirectory", "WaveformsDirectory", "AutoBackupDirectory" })
            typeof(Configuration).GetField(name).SetValue(null, name == "SettingsFileName" ? Path.Combine(root, "PreviewSettings.xml") : root);
        Configuration.Settings.General.Language = "ru";
        Configuration.Settings.General.CheckForUpdates = false;
        Configuration.Settings.General.FFmpegLocation = args.Length > 1 ? args[1] : Path.GetFullPath(Path.Combine(root, "../../upstream54/ffprobe/ffmpeg.exe"));
        var info = new VideoInfo { Width = 160, Height = 96, FramesPerSecond = 10, TotalSeconds = 3 };
        var lines = new Subtitle(); lines.Paragraphs.Add(new Paragraph("Первая реплика", 300, 1000)); lines.Paragraphs.Add(new Paragraph("Вторая реплика", 1300, 2300));
        Application.Run(new ClassicBurnedInRemoval(args.Length > 0 ? args[0] : Path.Combine(root, "preview-source.mkv"), info, new ClassicVideoOcrOptions(), lines));
    }
}
