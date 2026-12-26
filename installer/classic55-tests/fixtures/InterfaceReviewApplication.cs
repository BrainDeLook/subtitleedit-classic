// Interactive review host: production forms, isolated settings and generated media.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Dictionaries;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.Assa;
using Nikse.SubtitleEdit.Forms.AudioToText;
using Nikse.SubtitleEdit.Forms.BeautifyTimeCodes;
using Nikse.SubtitleEdit.Forms.Options;
using Nikse.SubtitleEdit.Forms.Translate;
using Nikse.SubtitleEdit.Forms.Tts;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;

internal static class InterfaceReviewApplication
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        var root = AppDomain.CurrentDomain.BaseDirectory;
        foreach (var name in new[] { "DataDirectory", "SettingsFileName", "DictionariesDirectory", "WaveformsDirectory", "AutoBackupDirectory" })
            typeof(Configuration).GetField(name).SetValue(null, name == "SettingsFileName" ? Path.Combine(root, "ReviewSettings.xml") : root);
        Configuration.Settings.General.Language = "ru-RU";
        Configuration.Settings.General.CheckForUpdates = false;
        Configuration.Settings.General.FFmpegLocation = Path.GetFullPath(Path.Combine(root, "../../upstream54/ffprobe/ffmpeg.exe"));
        LanguageSettings.Current = Language.Load(Path.Combine(root, "Languages/ru-RU.xml"));
        var video = Path.Combine(root, "review-video.mkv");
        var info = new VideoInfo { Width = 640, Height = 360, FramesPerSecond = 25, TotalSeconds = 12 };
        Func<Subtitle> sample = () => {
            var s = new Subtitle { Header = AdvancedSubStationAlpha.HeaderNoStyles, OriginalFormat = new AdvancedSubStationAlpha() };
            s.Paragraphs.Add(new Paragraph("Первая реплика: курсив и русский текст.", 1000, 3200) { Actor = "Алиса" });
            s.Paragraphs.Add(new Paragraph("Вторая реплика\\Nс переносом строки.", 3500, 6200) { Actor = "Борис" });
            s.Paragraphs.Add(new Paragraph("Третья реплика для проверки настроек.", 6800, 9500) { Actor = "Алиса" });
            s.Renumber(); return s;
        };
        var owner = new Form { Text = "Classic — изолированная проверка интерфейсов", Size = new Size(650, 760), StartPosition = FormStartPosition.CenterScreen };
        var list = new ListBox { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 11), IntegralHeight = false };
        var open = new Button { Text = "Открыть выбранное окно", Dock = DockStyle.Bottom, Height = 44 };
        var cases = new List<Func<Form>>();
        Action<string, Func<Form>> add = (name, create) => { list.Items.Add((cases.Count + 1) + ". " + name); cases.Add(create); };
        add("Выравнивание по речи", () => new ClassicImproveTimeCodes(sample(), video, 12, 25));
        add("Оптимизация тайм-кодов", () => new BeautifyTimeCodes(sample(), info, video, new List<double> { 3.4, 6.7 }));
        add("Синхронизация аудиодорожки", () => new ClassicSyncAudioTrack(video, 0, 2));
        add("Фоновая музыка", () => new ClassicBackgroundMusic(video, 12));
        add("OCR вшитых субтитров", () => new ClassicVideoOcr(video, sample()));
        add("Аудио в текст", () => new WhisperAudioToText(video, sample(), 0, owner, null));
        add("Дополнительно ASR", () => new ClassicSpeechSettings(ClassicSpeechCatalog.Get(ClassicSpeechCatalog.Crisp, "qwen3"), new ClassicSpeechOptions()));
        add("Текст в речь", () => new TextToSpeech(sample(), new AdvancedSubStationAlpha(), video, info));
        add("Менеджер голосов", () => new ClassicVoiceManager());
        add("Перевод выбранных строк вместе", () => new AutoTranslate(sample(), sample(), "Перевести выбранные строки вместе", Encoding.UTF8, new[] { 0, 2 }));
        add("Расширенный переводчик", () => new ClassicTranslationForm("compatible-advanced", sample()));
        add("Хардсаб", () => new GenerateVideoWithHardSubs(sample(), new AdvancedSubStationAlpha(), video, info, null, false));
        add("Дополнительно хардсаб", () => new ClassicBurnInAdvanced(new ClassicBurnInOptions(), true, video, 640, 360));
        add("Пакетная обработка", () => new BatchConvert(SystemIcons.Application));
        add("Двуязычный пакетный экспорт", () => new ClassicBatchBilingualForm(new ClassicBatchBilingualOptions()));
        add("Экспорт изображений", () => { var f = new ExportPngXml(); typeof(ExportPngXml).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(f, new object[] { sample(), new SubRip(), "BLURAYSUP", "review.srt", null, null }); return f; });
        add("Расширенные эффекты ASS", () => new ClassicAdvancedEffects(sample(), video, null));
        add("Редактор ASS Draw", () => { var s = sample(); return new ClassicAssaDraw(s.Paragraphs[0], 640, 360, s); });
        add("Сравнение субтитров", () => { var f = new Compare(); var s = sample(); s.Paragraphs[1].Text = "Исправленная вторая реплика."; f.Initialize(sample(), "", s, "reference.ass"); return f; });
        add("Правила OCR", () => new ClassicOcrRegexRulesForm(new OcrFixReplaceList(Path.Combine(root, "rus_OCRFixReplaceList.xml"))));
        add("Настройки редактора", () => new ClassicEditorPreferencesForm());
        add("Открыть видео по ссылке", () => new ClassicOpenVideoUrl());
        add("Видеоинструменты", () => new ClassicVideoToolsForm(video));
        add("Настройки Classic", () => new Nikse.SubtitleEdit.Forms.Options.Settings(new Nikse.SubtitleEdit.Forms.Main()));
        add("Основное окно", () => {
            var f = new Nikse.SubtitleEdit.Forms.Main();
            var file = Path.Combine(root, "interface-review.ass");
            File.WriteAllText(file, new AdvancedSubStationAlpha().ToText(sample(), "Review"), Encoding.UTF8);
            f.Shown += (sender, e) => typeof(Nikse.SubtitleEdit.Forms.Main).GetMethod("OpenSubtitle", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(string), typeof(Encoding) }, null).Invoke(f, new object[] { file, Encoding.UTF8 });
            return f;
        });
        owner.Controls.Add(list); owner.Controls.Add(open); owner.AcceptButton = open; list.SelectedIndex = 3;
        open.Click += (s, e) => {
            var index = list.SelectedIndex;
            File.AppendAllText(Path.Combine(root, "interactive-review.log"), "OPEN " + list.SelectedItem + Environment.NewLine);
            using (var form = cases[index]()) {
                form.ShowInTaskbar = true;
                var normal = form.Size;
                form.KeyPreview = true;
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

