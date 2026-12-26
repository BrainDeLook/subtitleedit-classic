using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.SeMsgBox;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests;

public sealed class Classic55Rc3FollowupEditorTests : IDisposable
{
    private readonly string _defaultFormat = Configuration.Settings.General.DefaultSubtitleFormat;
    private readonly bool _autoSave = Configuration.Settings.General.AutoSave;
    private readonly bool _startLoadLastFile = Configuration.Settings.General.StartLoadLastFile;
    private readonly bool _onlineNames = Configuration.Settings.WordLists.UseOnlineNames;
    private readonly string _languageCode = Configuration.Settings.General.Language;
    private readonly Language _language = LanguageSettings.Current;
    private readonly double _timeInputLimit = NikseTimeUpDown.MaxInputTotalMilliseconds;
    private readonly Timer _dialogWatchdog = new Timer { Interval = 200 };
    private readonly List<string> _unexpectedDialogs = new List<string>();

    public Classic55Rc3FollowupEditorTests()
    {
        Configuration.Settings.General.DefaultSubtitleFormat = new SubRip().Name;
        Configuration.Settings.General.AutoSave = false;
        Configuration.Settings.General.StartLoadLastFile = false;
        Configuration.Settings.WordLists.UseOnlineNames = false;
        Configuration.Settings.General.Language = "en-US";
        LanguageSettings.Current = new Language();
        _dialogWatchdog.Tick += (_, _) =>
        {
            foreach (var dialog in Application.OpenForms.OfType<MessageBoxForm>().ToArray())
            {
                var message = (string)typeof(MessageBoxForm).GetField("_text", Instance).GetValue(dialog);
                _unexpectedDialogs.Add(message);
                Console.Error.WriteLine(message);
                dialog.DialogResult = DialogResult.Cancel;
                dialog.Close();
            }
        };
        _dialogWatchdog.Start();
    }

    public void Dispose()
    {
        _dialogWatchdog.Dispose();
        Configuration.Settings.General.DefaultSubtitleFormat = _defaultFormat;
        Configuration.Settings.General.AutoSave = _autoSave;
        Configuration.Settings.General.StartLoadLastFile = _startLoadLastFile;
        Configuration.Settings.WordLists.UseOnlineNames = _onlineNames;
        Configuration.Settings.General.Language = _languageCode;
        NikseTimeUpDown.MaxInputTotalMilliseconds = _timeInputLimit;
        LanguageSettings.Current = _language;
    }

    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void AutosaveLogsEncodingLossForBothFilesWithoutOpeningADialog()
    {
        var settings = Configuration.Settings.General;
        var oldAllowEdit = settings.AllowEditOfOriginalSubtitle;
        var oldOffset = settings.CurrentVideoOffsetInMs;
        settings.AllowEditOfOriginalSubtitle = true;
        settings.CurrentVideoOffsetInMs = 0;
        var directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "autosave-loss-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            using var main = new Main();
            var format = new SubRip();
            var current = new Subtitle { OriginalFormat = format };
            var original = new Subtitle { OriginalFormat = format };
            current.Paragraphs.Add(new Paragraph("Current Ж", 1000, 2000) { Number = 1 });
            original.Paragraphs.Add(new Paragraph("Original 字", 1000, 2000) { Number = 1 });
            var currentFile = Path.Combine(directory, "current.srt");
            var originalFile = Path.Combine(directory, "original.srt");
            Set(main, "_subtitle", current);
            Set(main, "_subtitleOriginal", original);
            Set(main, "_fileName", currentFile);
            Set(main, "_subtitleOriginalFileName", originalFile);
            var preferences = Get<object>(main, "_classicEditor55");
            preferences.GetType().GetProperty("WarnAboutEncodingLoss").SetValue(preferences, true);
            var encoding = Encoding.GetEncoding(1252);
            typeof(Main).GetMethod("SetEncoding", Instance, null, new[] { typeof(Encoding) }, null).Invoke(main, new object[] { encoding });
            var messages = Get<List<string>>(main, "_statusLog");
            Call(main, "DoAutoSave");
            Assert.Empty(_unexpectedDialogs);
            Assert.Contains("Current ?", File.ReadAllText(currentFile, encoding));
            Assert.Contains("Original ?", File.ReadAllText(originalFile, encoding));
            var warning = messages.Last();
            Assert.Contains("current.srt", warning);
            Assert.Contains("original.srt", warning);
            Assert.Contains("Ж", warning);
            Assert.Contains("字", warning);

            var start = messages.Count;
            current.Paragraphs[0].Text = "Current caf\u00e9";
            original.Paragraphs[0].Text = "Original caf\u00e9";
            Call(main, "DoAutoSave");
            Assert.Empty(_unexpectedDialogs);
            Assert.Contains("Current caf\u00e9", File.ReadAllText(currentFile, encoding));
            Assert.Contains("Original caf\u00e9", File.ReadAllText(originalFile, encoding));
            Assert.DoesNotContain(messages.Skip(start), message => message.Contains("Auto-save") || message.Contains("Автосохранение"));
        }
        finally
        {
            settings.AllowEditOfOriginalSubtitle = oldAllowEdit;
            settings.CurrentVideoOffsetInMs = oldOffset;
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void VideoOffsetUndoRedoPreservesExactFileTimesAndOriginalCues()
    {
        var settings = Configuration.Settings.General;
        var tools = Configuration.Settings.Tools;
        var oldOffset = settings.CurrentVideoOffsetInMs;
        var oldDefault = settings.DefaultVideoOffsetInMs;
        var oldRelative = tools.VideoOffsetRelativeToCurrentVideoPosition;
        var oldKeep = tools.VideoOffsetKeepTimeCodes;
        var oldFrameMode = settings.UseTimeFormatHHMMSSFF;
        var oldSnap = settings.StoreTimesOnVideoFrames;
        try
        {
            settings.CurrentVideoOffsetInMs = 0;
            settings.UseTimeFormatHHMMSSFF = true;
            settings.StoreTimesOnVideoFrames = true;
            using var main = new Main();
            using var dialog = new SetVideoOffset();
            var current = new Subtitle { OriginalFormat = new SubRip() };
            var original = new Subtitle { OriginalFormat = new SubRip() };
            current.Paragraphs.Add(new Paragraph("Current", 1000, 2000) { Number = 1 });
            original.Paragraphs.Add(new Paragraph("Original", 1200, 2300) { Number = 1 });
            Set(main, "_subtitle", current);
            Set(main, "_subtitleOriginal", original);
            Set(main, "_subtitleOriginalFileName", "original.srt");
            var currentHash = (int)Call(main, "GetFastSubtitleHash");
            var originalHash = (int)Call(main, "GetFastSubtitleOriginalHash");
            string Describe(Subtitle subtitle)
            {
                var cue = subtitle.Paragraphs[0];
                return $"n={cue.Number} from={cue.StartTime.TotalMilliseconds:R} to={cue.EndTime.TotalMilliseconds:R} layer={cue.Layer} style=<{cue.Style ?? "(null)"}> extra=<{cue.Extra ?? "(null)"}> actor=<{cue.Actor ?? "(null)"}> header=<{subtitle.Header ?? "(null)"}> footer=<{subtitle.Footer ?? "(null)"}>";
            }
            var originalBefore = Describe(original);
            dialog.VideoOffset = new TimeCode(137);
            typeof(SetVideoOffset).GetProperty(nameof(SetVideoOffset.DoNotaddVideoOffsetToTimeCodes)).SetValue(dialog, true);
            Call(main, "ApplyVideoOffset", dialog);
            CheckOffset(137L, 863.0, 1063.0);

            Call(main, "UndoToIndex", true);
            CheckOffset(0L, 1000.0, 1200.0);

            Call(main, "UndoToIndex", false);
            CheckOffset(137L, 863.0, 1063.0);

            void CheckOffset(long offset, double currentStart, double originalStart)
            {
                Assert.Equal(offset, settings.CurrentVideoOffsetInMs);
                Assert.Equal(currentStart, Get<Subtitle>(main, "_subtitle").Paragraphs[0].StartTime.TotalMilliseconds);
                Assert.Equal(originalStart, Get<Subtitle>(main, "_subtitleOriginal").Paragraphs[0].StartTime.TotalMilliseconds);
                Assert.Equal("Current", Get<Subtitle>(main, "_subtitle").Paragraphs[0].Text);
                Assert.True(currentHash == (int)Call(main, "GetFastSubtitleHash"), $"Current file hash changed at offset {offset}, filename '{Get<string>(main, "_fileName")}'");
                Assert.Equal("Original", Get<Subtitle>(main, "_subtitleOriginal").Paragraphs[0].Text);
                Assert.True(originalHash == (int)Call(main, "GetFastSubtitleOriginalHash"), $"Original file hash changed at offset {offset}: before {originalBefore}, after {Describe(Get<Subtitle>(main, "_subtitleOriginal"))}");
            }

            var relative = (CheckBox)dialog.Controls.Find("checkBoxFromCurrentPosition", true).Single();
            relative.Checked = true;
            Call(dialog, "SetVideoOffset_FormClosing", dialog, new FormClosingEventArgs(CloseReason.UserClosing, false));
            using var reopened = new SetVideoOffset();
            Assert.True(((CheckBox)reopened.Controls.Find("checkBoxFromCurrentPosition", true).Single()).Checked);
        }
        finally
        {
            settings.CurrentVideoOffsetInMs = oldOffset;
            settings.DefaultVideoOffsetInMs = oldDefault;
            settings.UseTimeFormatHHMMSSFF = oldFrameMode;
            settings.StoreTimesOnVideoFrames = oldSnap;
            tools.VideoOffsetRelativeToCurrentVideoPosition = oldRelative;
            tools.VideoOffsetKeepTimeCodes = oldKeep;
        }
    }

    private static object Call(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, Instance).Invoke(target, args);

    private static T Get<T>(Main main, string name) =>
        (T)typeof(Main).GetField(name, Instance).GetValue(main);

    private static void Set(Main main, string name, object value) =>
        typeof(Main).GetField(name, Instance).SetValue(main, value);
}
