using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.AssistedEditing;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class Main
    {
        private readonly List<(ToolStripButton Button, ToolStripMenuItem Command, ToolStripMenuItem Toggle, int Role, string RussianLabel, string EnglishLabel)> _classicQuickButtons
            = new List<(ToolStripButton, ToolStripMenuItem, ToolStripMenuItem, int, string, string)>();
        private ToolStripMenuItem _formatWithoutToolbar;
        private bool _layingOutClassicToolbar;
        private ToolStripButton _currentPropertiesButton;

        private void UpdateClassicToolbarVisibility()
        {
            if (_layingOutClassicToolbar) return;
            _layingOutClassicToolbar = true;
            toolStrip1.SuspendLayout();
            try
            {
                LayoutClassicToolbar();
            }
            finally
            {
                toolStrip1.ResumeLayout();
                _layingOutClassicToolbar = false;
            }
        }

        private void LayoutClassicToolbar()
        {
            var general = Configuration.Settings.General;
            bool format = general.ShowToolbarFormat;
            bool encoding = general.ShowToolbarEncoding;
            bool frameRate = general.ShowFrameRate;
            var properties = _currentPropertiesButton;
            bool shown = toolStrip1.Items.OfType<ToolStripButton>().Any(button =>
                button != toolStripButtonGetFrameRate &&
                button != toolStripButtonXProperties && button != toolStripButtonAssProperties && button.Available)
                || properties == toolStripButtonAssProperties || format || encoding || HasPluginToolbarButtons() || frameRate;
            toolStrip1.Visible = shown;

            int WidthOf(ToolStripItem item) => item.Margin.Horizontal +
                (item.AutoSize ? item.GetPreferredSize(Size.Empty).Width : item.Width);
            var fixedWidth = 0;
            foreach (ToolStripItem item in toolStrip1.Items)
            {
                if (item == toolStripSeparatorSubtitleFormat) break;
                if (item.Available && item != toolStripButtonXProperties && item != toolStripButtonAssProperties)
                    fixedWidth += WidthOf(item);
            }
            int space = toolStrip1.DisplayRectangle.Width - fixedWidth;
            int formatWidth = format ? WidthOf(toolStripSeparatorSubtitleFormat) + WidthOf(comboBoxSubtitleFormats) : 0;
            int propertiesWidth = properties != null ? WidthOf(properties) : 0;
            int encodingWidth = encoding ? WidthOf(toolStripSeparatorEncoding) + WidthOf(comboBoxEncoding) : 0;
            int rateWidth = frameRate ? WidthOf(toolStripSeparatorFrameRate) + WidthOf(toolStripComboBoxFrameRate) + WidthOf(toolStripButtonGetFrameRate) : 0;
            int labelsWidth = (format ? WidthOf(toolStripLabelSubtitleFormat) : 0) +
                (encoding ? WidthOf(toolStripLabelEncoding) : 0) + (frameRate ? WidthOf(toolStripLabelFrameRate) : 0);
            if (properties == toolStripButtonAssProperties) space -= propertiesWidth;
            format &= (space -= formatWidth) >= 0;
            bool showProperties = properties == toolStripButtonAssProperties ||
                (properties != null && format && (space -= propertiesWidth) >= 0);
            encoding &= (space -= encodingWidth) >= 0;
            frameRate &= (space -= rateWidth) >= 0;
            bool labels = space >= labelsWidth;
            comboBoxSubtitleFormats.Available = toolStripSeparatorSubtitleFormat.Available = format;
            toolStripLabelSubtitleFormat.Available = format && labels;
            toolStripButtonXProperties.Available = showProperties && properties == toolStripButtonXProperties;
            toolStripButtonAssProperties.Available = showProperties && properties == toolStripButtonAssProperties;
            comboBoxEncoding.Available = toolStripSeparatorEncoding.Available = encoding;
            toolStripLabelEncoding.Available = encoding && labels;
            toolStripComboBoxFrameRate.Available = toolStripButtonGetFrameRate.Available = toolStripSeparatorFrameRate.Available = frameRate;
            toolStripLabelFrameRate.Available = frameRate && labels;
            if (_formatWithoutToolbar == null)
            {
                toolStrip1.SizeChanged += (_, _) => UpdateClassicToolbarVisibility();
                _formatWithoutToolbar = new ToolStripMenuItem { Name = "classicSubtitleFormat" };
                _formatWithoutToolbar.DropDownOpening += (s, e) =>
                {
                    var items = _formatWithoutToolbar.DropDownItems;
                    var formats = comboBoxSubtitleFormats.Items;
                    var dropdown = _formatWithoutToolbar.DropDown;
                    dropdown.SuspendLayout();
                    try
                    {
                        while (items.Count > formats.Count)
                            items[items.Count - 1].Dispose();
                        for (var i = 0; i < formats.Count; i++)
                        {
                            if (i == items.Count)
                            {
                                var index = i;
                                var option = new ToolStripMenuItem();
                                option.Click += (_, _) => comboBoxSubtitleFormats.SelectedIndex = index;
                                items.Add(option);
                            }
                            var item = (ToolStripMenuItem)items[i];
                            item.Text = formats[i].ToString();
                            item.Checked = i == comboBoxSubtitleFormats.SelectedIndex;
                        }
                    }
                    finally
                    {
                        dropdown.ResumeLayout();
                    }
                };
                var first = new ToolStripMenuItem("…");
                first.Click += (_, _) => comboBoxSubtitleFormats.SelectedIndex = 0;
                _formatWithoutToolbar.DropDownItems.Add(first);
                fileToolStripMenuItem.DropDownItems.Insert(fileToolStripMenuItem.DropDownItems.IndexOf(saveAsToolStripMenuItem)+1, _formatWithoutToolbar);
            }
            _formatWithoutToolbar.Text = ClassicLocalization.Text("Формат субтитров", "Subtitle format");
            _formatWithoutToolbar.Available = !format;
        }

        private ToolStripSeparator _classicQuickSeparator;
        private ToolStripMenuItem _classicQuickVisibility;

        private readonly ToolStripButton _replaceMany = new ToolStripButton { Name = "classicMultipleReplace", DisplayStyle = ToolStripItemDisplayStyle.Image, ImageScaling = ToolStripItemImageScaling.None };
        private readonly ToolStripButton _syncPoints = new ToolStripButton { Name = "classicPointSync", DisplayStyle = ToolStripItemDisplayStyle.Image, ImageScaling = ToolStripItemImageScaling.None };

        internal IEnumerable<(ToolStripButton Button, string Label, bool Visible, Action<bool> Save)> ClassicOptionalButtons()
        {
            var g = Configuration.Settings.General;
            yield return (toolStripButtonLayout, ClassicLocalization.Text("Макет", "Layout"), g.ShowToolbarLayout, value => g.ShowToolbarLayout = value);
            yield return (_replaceMany, ClassicLocalization.Text("Множественная замена", "Multiple replace"), g.ShowToolbarMultipleReplace, value => g.ShowToolbarMultipleReplace = value);
            yield return (_syncPoints, ClassicLocalization.Text("Точечная синхронизация", "Point sync"), g.ShowToolbarPointSync, value => g.ShowToolbarPointSync = value);
            yield return (toolStripButtonAssStyleManager, ClassicLocalization.Text("Стили ASS / SSA / WebVTT", "ASS / SSA / WebVTT styles"), g.ShowToolbarStyleManager, value => g.ShowToolbarStyleManager = value);
            yield return (toolStripButtonAssProperties, ClassicLocalization.Text("Свойства ASS / SSA", "ASS / SSA properties"), g.ShowToolbarAssProperties, value => g.ShowToolbarAssProperties = value);
            yield return (toolStripButtonAssAttachments, ClassicLocalization.Text("Вложения ASS / SSA", "ASS / SSA attachments"), g.ShowToolbarAttachments, value => g.ShowToolbarAttachments = value);
        }

        private void InitializeClassicQuickToolbar()
        {
            if (_classicQuickSeparator == null)
            {
                if (!_classicEditorPreferences.QuickToolbarBurnInMigrated)
                {
                    if (!_classicEditorPreferences.HiddenQuickToolbarCommands.Contains(generateVideoWithHardcodedSubtitleToolStripMenuItem.Name))
                    {
                        Configuration.Settings.General.ShowToolbarBurnIn = true;
                        Configuration.Settings.Save();
                    }
                    _classicEditorPreferences.QuickToolbarBurnInMigrated = true;
                    _classicEditorPreferences.Save();
                }
                _replaceMany.Click += MultipleReplaceToolStripMenuItemClick;
                _syncPoints.Click += PointSyncViaOtherSubtitleToolStripMenuItemClick;
                toolStrip1.Items.Insert(toolStrip1.Items.IndexOf(toolStripButtonReplace) + 1, _replaceMany);
                toolStrip1.Items.Insert(toolStrip1.Items.IndexOf(toolStripButtonVisualSync) + 1, _syncPoints);
                FormClosed += (_, _) =>
                {
                    _replaceMany.Image?.Dispose();
                    _syncPoints.Image?.Dispose();
                };
                var commands = new (ToolStripMenuItem Command, string RussianLabel, string EnglishLabel)[]
                {
                    (_classicVideoOcrMenu, "OCR вшитых", "Burned-in OCR"),
                    (audioToTextWhisperTolStripMenuItem, "Аудио в текст", "Audio to text"),
                    (textToSpeechAndAddToVideoToolStripMenuItem, "Текст в речь", "Text to speech"),
                    (toolStripMenuItemAutoTranslate, "Автоперевод", "Auto-translate"),
                    (_classicImproveTimeCodesMenu, "Тайминги по речи", "Speech timing"),
                    (_classicDraw, "ASS Draw", "ASS Draw"),
                    (generateVideoWithHardcodedSubtitleToolStripMenuItem, "Хардсаб", "Burn-in"),
                    (toolStripMenuItemBatchConvert, "Пакетный режим", "Batch convert"),
                    (toolStripMenuItemAdjustAllTimes, "Сдвинуть тайм-коды", "Adjust all times"),
                    (colorToolStripMenuItem, "Цвет текста", "Text color"),
                };
                var at = toolStrip1.Items.IndexOf(toolStripSeparatorSubtitleFormat);
                _classicQuickSeparator = new ToolStripSeparator { Name = "classicQuickFunctionsSeparator" };
                toolStrip1.Items.Insert(at++, _classicQuickSeparator);
                if (toolStrip1.ContextMenuStrip == null) toolStrip1.ContextMenuStrip = new ContextMenuStrip(components);
                _classicQuickVisibility = new ToolStripMenuItem { Name = "classicQuickToolbarVisibility" };
                toolStrip1.ContextMenuStrip.Items.Add(_classicQuickVisibility);
                toolStrip1.ContextMenuStrip.Opening += (sender, args) => RefreshClassicQuickToolbarState();
                for (var role = 0; role < commands.Length; role++)
                {
                    if (role == 6) continue; // The native hard-sub button already provides this action.
                    var (command, russianLabel, englishLabel) = commands[role];
                    var button = new ToolStripButton { Name = "classicQuick_" + command.Name,
                        DisplayStyle = ToolStripItemDisplayStyle.Image, ImageScaling = ToolStripItemImageScaling.None,
                        Overflow = ToolStripItemOverflow.AsNeeded, Tag = command };
                    button.Click += (sender, args) =>
                    {
                        if (command == toolStripMenuItemAutoTranslate) MakeAutoTranslate(SubtitleListview1.SelectedIndices.Count > 1);
                        else if (command == audioToTextWhisperTolStripMenuItem && SubtitleListview1.SelectedIndices.Count > 1) AudioToTextWhisperSelectedLines();
                        else if (command == colorToolStripMenuItem)
                        {
                            var textBox = GetFocusedTextBox();
                            if (SubtitleListview1.SelectedIndices.Count == 1 && FirstSelectedIndex == _subtitleListViewIndex &&
                                textBox.Visible && textBox.Enabled && !textBox.ReadOnly && textBox.SelectionLength > 0)
                            {
                                PickClassicTextColor(textBox);
                            }
                            else
                            {
                                ColorToolStripMenuItemClick(command, EventArgs.Empty);
                            }
                        }
                        else command.PerformClick();
                    };
                    var toggle = new ToolStripMenuItem { Name = button.Name + "Visible", CheckOnClick = true };
                    toggle.Click += (sender, args) =>
                    {
                        if (command == toolStripMenuItemAdjustAllTimes)
                        {
                            _classicEditorPreferences.ShowAdjustTimesToolbarButton = toggle.Checked;
                        }
                        else
                        {
                            var hidden = _classicEditorPreferences.HiddenQuickToolbarCommands.ToList();
                            hidden.Remove(command.Name);
                            if (!toggle.Checked) hidden.Add(command.Name);
                            _classicEditorPreferences.HiddenQuickToolbarCommands = hidden.ToArray();
                        }
                        try { _classicEditorPreferences.Save(); }
                        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                        { MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
                        RefreshClassicQuickToolbarState();
                    };
                    command.EnabledChanged += (sender, args) => RefreshClassicQuickToolbarState();
                    _classicQuickButtons.Add((button, command, toggle, role, russianLabel, englishLabel));
                    _classicQuickVisibility.DropDownItems.Add(toggle);
                    toolStrip1.Items.Insert(at++, button);
                }
                FormClosed += (sender, args) => { foreach (var entry in _classicQuickButtons) entry.Button.Image?.Dispose(); };
            }
            _classicQuickVisibility.Text = ClassicAssistedText.L("Быстрые кнопки функций", "Quick function buttons");
            var size = toolStripButtonSave.Image?.Width ?? 24;
            var ink = _classicEditor55.ThemeForegroundIcons ? UiUtil.ForeColor : Color.FromArgb(0, 120, 215);
            void ReplaceIcon(ToolStripButton button, int role)
            {
                var old = button.Image;
                button.Image = DrawClassicQuickIcon(role, size, ink);
                old?.Dispose();
            }

            ReplaceIcon(_replaceMany, 10);
            ReplaceIcon(_syncPoints, 11);
            _replaceMany.Text = _replaceMany.AccessibleName = multipleReplaceToolStripMenuItem.Text.Replace("&", "");
            _syncPoints.Text = _syncPoints.AccessibleName = pointSyncViaOtherSubtitleToolStripMenuItem.Text.Replace("&", "");
            _replaceMany.Available = Configuration.Settings.General.ShowToolbarMultipleReplace;
            _syncPoints.Available = Configuration.Settings.General.ShowToolbarPointSync;
            foreach (var entry in _classicQuickButtons)
            {
                entry.Button.Text = entry.Command.Text.Replace("&", "");
                entry.Button.ToolTipText = entry.Button.Text;
                entry.Button.AccessibleName = entry.Button.Text;
                entry.Toggle.Text = entry.Command.Text;
                ReplaceIcon(entry.Button, entry.Role);
            }
            RefreshClassicQuickToolbarState();
            RefreshClassicToolbarIconColors55();
            RefreshClassicExternalToolbarButtons();
        }

        internal IEnumerable<(ToolStripButton Button, string Label, bool Visible)> ClassicQuickToolbarSettings =>
            _classicQuickButtons.Select(entry => (entry.Button, ClassicAssistedText.L(entry.RussianLabel, entry.EnglishLabel), IsClassicQuickToolbarCommandVisible(entry.Command)));

        private bool IsClassicQuickToolbarCommandVisible(ToolStripMenuItem command) => command == toolStripMenuItemAdjustAllTimes
            ? _classicEditorPreferences.ShowAdjustTimesToolbarButton
            : !_classicEditorPreferences.HiddenQuickToolbarCommands.Contains(command.Name);

        internal bool SaveClassicQuickToolbarSettings(IReadOnlyList<bool> visibility)
        {
            var adjustTimesIndex = _classicQuickButtons.FindIndex(entry => entry.Command == toolStripMenuItemAdjustAllTimes);
            var showAdjustTimes = adjustTimesIndex >= 0 && visibility[adjustTimesIndex];
            var hidden = _classicQuickButtons.Where((entry, index) => index != adjustTimesIndex && !visibility[index]).Select(entry => entry.Command.Name).ToArray();
            if (_classicEditorPreferences.HiddenQuickToolbarCommands.SequenceEqual(hidden) &&
                _classicEditorPreferences.ShowAdjustTimesToolbarButton == showAdjustTimes) return false;
            _classicEditorPreferences.HiddenQuickToolbarCommands = hidden;
            _classicEditorPreferences.ShowAdjustTimesToolbarButton = showAdjustTimes;
            _classicEditorPreferences.Save();
            RefreshClassicQuickToolbarState();
            return true;
        }

        private bool _hasClassicDrawPlugin;

        private void RefreshClassicQuickToolbarState() => RefreshClassicQuickToolbarForFormat(_currentSubtitleFormat);

        private void RefreshClassicQuickToolbarForFormat(SubtitleFormat format)
        {
            var hasCues = _subtitle.Paragraphs.Count > 0;
            foreach (var entry in _classicQuickButtons)
            {
                var shown = IsClassicQuickToolbarCommandVisible(entry.Command);
                entry.Toggle.Checked = shown;
                entry.Button.Available = shown && (entry.Command != _classicDraw || format is AdvancedSubStationAlpha);
                if (entry.Command == _classicDraw)
                    toolStripButtonAssaDraw.Available = entry.Button.Available && _hasClassicDrawPlugin;
                var ready = entry.Role == 0 || entry.Role == 1 || entry.Role == 7 || hasCues;
                if (entry.Role == 4) ready &= _videoInfo != null && !string.IsNullOrEmpty(_videoFileName);
                if (entry.Command == _classicDraw) ready &= format is AdvancedSubStationAlpha;
                entry.Button.Enabled = ready && entry.Command.Enabled;
            }
            if (_classicQuickSeparator != null) _classicQuickSeparator.Available = _classicQuickButtons.Any(x => x.Button.Available);
            UpdateClassicToolbarVisibility();
        }

        private static Bitmap DrawClassicQuickIcon(int role, int size, Color color)
        {
            var image = new Bitmap(size, size);
            using (var g = Graphics.FromImage(image))
            using (var pen = new Pen(color, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var font = new Font("Segoe UI", 12, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(pen.Color))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(size / 32f, size / 32f);
                switch (role)
                {
                    case 0: // video frame and subtitle scan
                        g.DrawRectangle(pen, 3, 5, 26, 21);
                        g.DrawLine(pen, 6, 9, 9, 9); g.DrawLine(pen, 23, 9, 26, 9);
                        g.DrawLine(pen, 8, 20, 15, 20); g.DrawLine(pen, 18, 20, 24, 20);
                        g.DrawLine(pen, 7, 16, 7, 13); g.DrawLine(pen, 7, 13, 10, 13);
                        g.DrawLine(pen, 25, 16, 25, 13); g.DrawLine(pen, 25, 13, 22, 13);
                        break;
                    case 1: // speech recognition
                        g.DrawArc(pen, 11, 3, 10, 17, 180, 180); g.DrawLine(pen, 11, 11, 11, 15);
                        g.DrawLine(pen, 21, 11, 21, 15); g.DrawArc(pen, 11, 10, 10, 10, 0, 180);
                        g.DrawArc(pen, 7, 8, 18, 16, 0, 180); g.DrawLine(pen, 16, 24, 16, 28); g.DrawLine(pen, 11, 28, 21, 28);
                        break;
                    case 2: // speech synthesis
                        g.DrawPolygon(pen, new[] { new Point(4, 12), new Point(9, 12), new Point(15, 7), new Point(15, 25), new Point(9, 20), new Point(4, 20) });
                        g.DrawArc(pen, 12, 10, 11, 12, -60, 120); g.DrawArc(pen, 10, 5, 20, 22, -55, 110);
                        break;
                    case 3: // translation
                        g.DrawArc(pen, 3, 4, 19, 16, 135, 280); g.DrawLine(pen, 7, 18, 5, 22); g.DrawLine(pen, 5, 22, 11, 20);
                        g.DrawString("A", font, brush, 8, 5);
                        g.DrawArc(pen, 13, 11, 16, 14, 300, 200); g.DrawLine(pen, 25, 23, 27, 27); g.DrawLine(pen, 27, 27, 22, 25);
                        break;
                    case 4:
                        g.DrawEllipse(pen, 4, 4, 24, 24); g.DrawLine(pen, 16, 8, 16, 16); g.DrawLine(pen, 16, 16, 22, 20); break;
                    case 5:
                        g.DrawPolygon(pen, new[] { new Point(5, 26), new Point(8, 18), new Point(23, 3), new Point(29, 9), new Point(14, 24) }); g.DrawLine(pen, 8, 18, 14, 24); break;
                    case 6:
                        g.DrawRectangle(pen, 3, 5, 26, 22); g.DrawLine(pen, 8, 20, 24, 20); break;
                    case 7: // multiple files
                        g.DrawLines(pen, new[] { new Point(6, 21), new Point(4, 21), new Point(4, 3), new Point(18, 3), new Point(22, 7), new Point(22, 9) });
                        g.DrawLines(pen, new[] { new Point(9, 25), new Point(8, 25), new Point(8, 7), new Point(22, 7) });
                        g.DrawRectangle(pen, 12, 11, 16, 18); g.DrawLine(pen, 16, 17, 24, 17); g.DrawLine(pen, 16, 21, 24, 21); g.DrawLine(pen, 16, 25, 22, 25);
                        break;
                    case 8:
                        g.DrawEllipse(pen, 6, 2, 20, 20);
                        g.DrawLines(pen, new[] { new Point(16, 6), new Point(16, 12), new Point(21, 15) });
                        g.DrawLine(pen, 4, 27, 28, 27);
                        g.DrawLines(pen, new[] { new Point(8, 24), new Point(4, 27), new Point(8, 30) });
                        g.DrawLines(pen, new[] { new Point(24, 24), new Point(28, 27), new Point(24, 30) });
                        break;
                    case 10: // multiple replace
                        foreach (var y in new[] { 6, 14, 22 })
                        {
                            g.DrawLine(pen, 3, y, 13, y);
                            g.DrawLine(pen, 3, y + 3, 10, y + 3);
                        }
                        g.DrawLines(pen, new[] { new Point(18, 8), new Point(25, 8), new Point(25, 23), new Point(18, 23) });
                        g.DrawLines(pen, new[] { new Point(21, 19), new Point(17, 23), new Point(21, 27) });
                        break;
                    case 11: // point sync
                        g.DrawLine(pen, 3, 8, 29, 8);
                        g.DrawLine(pen, 3, 24, 29, 24);
                        g.DrawLine(pen, 9, 8, 22, 24);
                        g.FillEllipse(brush, 6, 5, 6, 6);
                        g.FillEllipse(brush, 19, 21, 6, 6);
                        g.DrawLine(pen, 9, 3, 9, 13);
                        g.DrawLine(pen, 22, 19, 22, 29);
                        break;
                    case 9: // text color
                        g.DrawLines(pen, new[] { new Point(7, 21), new Point(16, 4), new Point(25, 21) });
                        g.DrawLine(pen, 11, 15, 21, 15);
                        g.DrawLine(pen, 5, 27, 27, 27);
                        break;
                }
            }
            return image;
        }
    }
}
