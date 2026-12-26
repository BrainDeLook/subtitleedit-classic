// Interactive production-window host. All documents, settings and caches are isolated.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.BinaryEdit;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.VideoPlayers;

internal static class Beta10InterfaceReviewApplication
{
    private sealed class PendingPlayer : VideoPlayer
    {
        public override string PlayerName => "Isolated pending stream";
        public override double Duration => 0;
        public override int Volume { get; set; }
        public override double CurrentPosition { get; set; }
        public override bool IsPaused => true;
        public override bool IsPlaying => false;
        public override event EventHandler OnVideoLoaded { add { } remove { } }
        public override event EventHandler OnVideoEnded { add { } remove { } }
        public override void Play() { } public override void Pause() { } public override void Stop() { }
        public override void Initialize(Control owner, string file, EventHandler loaded, EventHandler ended) { }
        public override void DisposeVideoPlayer() { }
    }

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        var root = AppDomain.CurrentDomain.BaseDirectory;
        foreach (var name in new[] { "DataDirectory", "SettingsFileName", "DictionariesDirectory", "WaveformsDirectory", "AutoBackupDirectory", "ShotChangesDirectory", "SpectrogramsDirectory" })
            typeof(Configuration).GetField(name).SetValue(null, name == "SettingsFileName" ? Path.Combine(root, "ReviewSettings.xml") : root);
        Configuration.Settings.General.Language = "ru-RU";
        Configuration.Settings.General.CheckForUpdates = false;
        Configuration.Settings.General.DisableVideoAutoLoading = true;
        Configuration.Settings.General.VideoPlayer = "MPV";
        Configuration.Settings.General.Undocked = false;
        Configuration.Settings.InitialLoad = false;
        Configuration.Settings.General.FFmpegLocation = Path.GetFullPath(Path.Combine(root, "../../upstream54/ffprobe/ffmpeg.exe"));
        LanguageSettings.Current = Language.Load(Path.Combine(root, "Languages/ru-RU.xml"));
        new ClassicEditorPreferences { VideoFlipButton = true, CycleVideoFlipShortcut = "Ctrl+Shift+F" }.Save();
        var owner = new Form { Text = "Classic beta10 — изолированная проверка", Size = new Size(1250, 900), StartPosition = FormStartPosition.CenterScreen };
        var list = new ListBox { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 11) };
        var open = new Button { Text = "Открыть выбранное окно", Dock = DockStyle.Bottom, Height = 44 };
        var cases = new List<Func<Form>>();
        Action<string, Func<Form>> add = (name, create) => { list.Items.Add((cases.Count + 1) + ". " + name); cases.Add(create); };
        add("Смещение — тайм-код из видео", () => new SetVideoOffset(Path.Combine(root, "time-code.mov")));
        add("Настройки отражения", () => new ClassicEditorPreferencesForm());
        add("YTT — имена и копии", () => {
            var head = new YttHead(); head.Pens.Add(new YttPen { Id = 1, Name = "Mr_Smith & Alice" }); head.Pens.Add(new YttPen { Id = 2, Name = "Русский стиль" });
            return new ClassicYttStyles(head.ToHeader());
        });
        add("Перемещение графических реплик", () => new ClassicBinaryMoveCaptions(new[] { new BinaryCaptionPosition(900, 50), new BinaryCaptionPosition(920, 40), new BinaryCaptionPosition(100, 45) }, 1920, 1080, () => new[] { 5, 0, 4 }));
        var pending = new PendingPlayer();
        add("Ожидание онлайн-видео (без сети)", () => new ClassicOnlineVideoWait(() => pending, () => true, () => { }, () => { }));
        add("Основное окно — реальный mpv", () => {
            var f = new Nikse.SubtitleEdit.Forms.Main();
            var sample = new Subtitle { Header = AdvancedSubStationAlpha.HeaderNoStyles, OriginalFormat = new AdvancedSubStationAlpha() };
            sample.Paragraphs.Add(new Paragraph("Субтитры остаются читаемыми.", 0, 11000)); sample.Renumber();
            var file = Path.Combine(root, "review.ass");
            File.WriteAllText(file, new AdvancedSubStationAlpha().ToText(sample, "Review"), Encoding.UTF8);
            f.Shown += (s, e) => {
                typeof(Nikse.SubtitleEdit.Forms.Main).GetMethod("OpenSubtitle", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(string), typeof(Encoding) }, null).Invoke(f, new object[] { file, Encoding.UTF8 });
                typeof(Nikse.SubtitleEdit.Forms.Main).GetMethod("OpenVideo", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(string), typeof(int) }, null).Invoke(f, new object[] { Path.Combine(root, "review-video.mkv"), 0 });
            };
            return f;
        });
        owner.Controls.Add(list); owner.Controls.Add(open); owner.AcceptButton = open; list.SelectedIndex = 0;
        open.Click += (s, e) => {
            var index = list.SelectedIndex;
            using (var form = cases[index]()) {
                form.ShowInTaskbar = true;
                var normal = form.Size; form.KeyPreview = true;
                form.KeyDown += (sender, key) => { if (key.KeyCode == Keys.F9) { form.Size = form.Size == normal ? form.MinimumSize : normal; key.Handled = true; } };
                form.ShowDialog(owner);
                File.AppendAllText(Path.Combine(root, "interactive-review.log"), "CLOSE " + list.SelectedItem + " " + form.Size + Environment.NewLine);
            }
            if (index + 1 < list.Items.Count) list.SelectedIndex = index + 1;
            open.Focus();
        };
        Application.Run(owner);
    }
}
