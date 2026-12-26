using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms.Options
{
    public sealed partial class Settings
    {
        private sealed class ClassicSettingSearchHit
        {
            public Control Control;
            public int Section;
            public string Caption;
            public string Search;
            public TreeNode Node;
            public override string ToString() => Caption;
        }
        private readonly List<ClassicSettingSearchHit> _classicSearchItems = new List<ClassicSettingSearchHit>();
        private CheckBox _classicActorEdit, _classicCopyBlank, _classicThemeIcons;
        private CheckBox _showTranslationDictionary;
        private CheckBox _showQualityPanel;
        private Panel _waveformOriginalTextColor;
        private ClassicEditor55Settings _classic55Settings;
        private string _classic55Original;
        private Control _classicHighlighted;
        private Color _classicHighlightColor;
        private TextBox _classicSettingsSearch;
        private NikseComboBox _saveAsLanguageCode;

        internal void SearchClassicSettings(string query)
        {
            Shown += (_, _) =>
            {
                _classicSettingsSearch.Text = query;
                _classicSettingsSearch.Select(query.Length, 0);
                _classicSettingsSearch.Focus();
            };
        }

        private void InitializeClassic55Settings()
        {
            _classic55Settings = ClassicEditor55Settings.Load();
            _classic55Original = Newtonsoft.Json.JsonConvert.SerializeObject(_classic55Settings);
            var languageLabel = new Label
            {
                AutoSize = true, Left = 416, Top = groupBoxMiscellaneous.Controls.Cast<Control>().Max(control => control.Bottom) + 8,
                Text = ClassicLocalization.Text("Добавлять язык в имени при «Сохранить как»", "Append language on Save as"),
            };
            _saveAsLanguageCode = new NikseComboBox
            {
                Name = "saveAsLanguageCode", Left = comboBoxSaveAsFileNameFrom.Left, Top = languageLabel.Bottom + 3,
                Width = comboBoxSaveAsFileNameFrom.Width, DropDownStyle = ComboBoxStyle.DropDownList,
            };
            _saveAsLanguageCode.Items.AddRange(new object[]
            {
                ClassicLocalization.Text("Не добавлять", "None"),
                "ISO 639-1 (en)",
                "ISO 639-2/T (deu)",
                "ISO 639-2/B (ger)",
                ClassicLocalization.Text("Полное название (German)", "Full language name (German)"),
            });
            _saveAsLanguageCode.SelectedIndex = (int)Core.Common.Configuration.Settings.General.SaveAsAppendLanguageCode;
            groupBoxMiscellaneous.Controls.AddRange(new Control[] { languageLabel, _saveAsLanguageCode });
            groupBoxMiscellaneous.Height = _saveAsLanguageCode.Bottom + 10;
            panelGeneral.AutoScroll = true;

            groupBoxSpellCheck.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            var group = new GroupBox { Text = ClassicEditor55Settings.L("Редактирование и оформление Classic", "Classic editing and appearance"), Name = "classicEditor55Options", Left = 8, Top = panelTools.Controls.Cast<Control>().Max(c => c.Bottom) + 8, Width = panelTools.ClientSize.Width - 24, Height = 378, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            _classicActorEdit = new CheckBox { AutoSize = true, Left = 12, Top = 23, Checked = _classic55Settings.ActorEditBox, Text = ClassicEditor55Settings.L("Показывать редактируемое поле «Актёр» (ASS/SSA)", "Show editable Actor box (ASS/SSA)"), Name = "showActorEditBox" };
            _classicCopyBlank = new CheckBox { AutoSize = true, Left = 12, Top = 49, Checked = _classic55Settings.CopyTextBlankLine, Text = ClassicEditor55Settings.L("Пустая строка между репликами при копировании текста", "Blank line between cues when copying text"), Name = "copyTextBlankLine" };
            _classicThemeIcons = new CheckBox { AutoSize = true, Left = 12, Top = 75, Checked = _classic55Settings.ThemeForegroundIcons, Text = ClassicEditor55Settings.L("Цвет значков панели — как у текста темы", "Use theme foreground for toolbar icons"), Name = "themeForegroundIcons" };
            group.Controls.AddRange(new Control[] { _classicActorEdit, _classicCopyBlank, _classicThemeIcons });
            for (var index = 0; index < _classic55Settings.BookmarkColors.Length; index++)
            {
                var colorIndex = index;
                var button = new Button { AutoSize = true, Left = 12 + index % 3 * 145, Top = 103 + index / 3 * 28, BackColor = Color.FromArgb(_classic55Settings.BookmarkColors[index]), Text = ClassicEditor55Settings.L("Цвет закладки ", "Bookmark color ") + (index + 1), Name = "bookmarkColor" + index };
                button.Click += (s, e) => { using (var chooser = new ColorChooser { Color = button.BackColor }) if (chooser.ShowDialog(this) == DialogResult.OK) { _classic55Settings.BookmarkColors[colorIndex] = chooser.Color.ToArgb(); button.BackColor = chooser.Color; } };
                group.Controls.Add(button);
            }
            AddClassicTextEditorSettings(group);
            var ignoreFontSize = new CheckBox
            {
                Name = "ignoreGridFormattingFontSize", AutoSize = true, Left = 12, Top = 276,
                Checked = _classic55Settings.IgnoreGridFormattingFontSize,
                Text = ClassicEditor55Settings.L("Игнорировать размер шрифта при показе оформления в таблице", "Ignore font size when showing formatting in the grid"),
            };
            ignoreFontSize.CheckedChanged += (_, _) => _classic55Settings.IgnoreGridFormattingFontSize = ignoreFontSize.Checked;
            var flagAsterisk = new CheckBox
            {
                Name = "flagAsterisk", AutoSize = true, Left = 12, Top = 301,
                Checked = _classic55Settings.FlagAsterisk,
                Text = ClassicEditor55Settings.L("Отмечать звёздочку в тексте как ошибку", "Flag asterisks in text as errors"),
            };
            flagAsterisk.CheckedChanged += (_, _) => _classic55Settings.FlagAsterisk = flagAsterisk.Checked;
            _showQualityPanel = new CheckBox
            {
                Name = "showQualityPanel", AutoSize = true, Left = 12, Top = 326,
                Checked = _main?.ClassicQualityPanelEnabled == true,
                Text = ClassicEditor55Settings.L("Показывать панель ошибок и закладок", "Show errors and bookmarks panel"),
            };
            var warnAboutEncoding = new CheckBox
            {
                Name = "warnAboutEncodingLoss", AutoSize = true, Left = 12, Top = 351,
                Checked = _classic55Settings.WarnAboutEncodingLoss,
                Text = ClassicEditor55Settings.L("Предупреждать о потере символов при сохранении", "Warn about characters lost when saving"),
            };
            warnAboutEncoding.CheckedChanged += (_, _) => _classic55Settings.WarnAboutEncodingLoss = warnAboutEncoding.Checked;
            group.Controls.AddRange(new Control[] { ignoreFontSize, flagAsterisk, _showQualityPanel, warnAboutEncoding });
            panelTools.AutoScroll = true;
            panelTools.Controls.Add(group);
            _showTranslationDictionary = new CheckBox
            {
                Name = "showTranslationDictionary", AutoSize = true, Left = 12,
                Top = panelAutoTranslate.Controls.Cast<Control>().Max(control => control.Bottom) + 8,
                Checked = Core.Common.Configuration.Settings.Tools.AutoTranslateShowDictionary,
                Text = ClassicEditor55Settings.L("Показывать словарь обработки в окне перевода", "Show post-processing dictionary in Auto Translate"),
            };
            panelAutoTranslate.AutoScroll = true;
            panelAutoTranslate.Controls.Add(_showTranslationDictionary);

            var originalColor = new Button
            {
                Name = "waveformOriginalTextColor", AutoSize = true, Left = 524, Top = 244,
                Text = ClassicEditor55Settings.L("Цвет исходного текста…", "Original text color…"),
            };
            _waveformOriginalTextColor = new Panel
            {
                BorderStyle = BorderStyle.FixedSingle, Size = panelWaveformTextColor.Size,
                Left = originalColor.Left + originalColor.PreferredSize.Width + 10, Top = originalColor.Top + 2,
                BackColor = Core.Common.Configuration.Settings.VideoControls.WaveformOriginalTextColor,
            };
            void ChooseOriginalColor(object sender, EventArgs args)
            {
                using var chooser = new ColorChooser { Color = _waveformOriginalTextColor.BackColor, ShowAlpha = false };
                if (chooser.ShowDialog(this) == DialogResult.OK) _waveformOriginalTextColor.BackColor = chooser.Color;
            }
            originalColor.Click += ChooseOriginalColor;
            _waveformOriginalTextColor.Click += ChooseOriginalColor;
            originalColor.SizeChanged += (_, _) => _waveformOriginalTextColor.Left = originalColor.Right + 10;
            groupBoxWaveformAppearence.Controls.AddRange(new Control[] { originalColor, _waveformOriginalTextColor });
            var timeline = new FlowLayoutPanel
            {
                Name = "timelineAppearance", AutoSize = true, WrapContents = false,
                Left = 8, Top = panelWaveform.Controls.Cast<Control>().Max(control => control.Bottom) + 8,
            };
            var timelineColor = new Button
            {
                AutoSize = true, BackColor = Color.FromArgb(_classic55Settings.TimelineBarColor),
                Text = ClassicEditor55Settings.L("Цвет реплик на дорожках…", "Timeline cue color…"),
            };
            timelineColor.Click += (_, _) =>
            {
                using var chooser = new ColorChooser { Color = timelineColor.BackColor, ShowAlpha = false };
                if (chooser.ShowDialog(this) != DialogResult.OK) return;
                timelineColor.BackColor = chooser.Color;
                _classic55Settings.TimelineBarColor = chooser.Color.ToArgb();
            };
            var timelineFontLabel = new Label
            {
                AutoSize = true, Margin = new Padding(14, 7, 3, 0),
                Text = ClassicEditor55Settings.L("Размер текста на дорожках", "Timeline cue font size"),
            };
            var timelineFont = new NumericUpDown { Minimum = 7, Maximum = 22, Value = _classic55Settings.TimelineFontSize, Width = 52, AccessibleName = timelineFontLabel.Text };
            timelineFont.ValueChanged += (_, _) => _classic55Settings.TimelineFontSize = (int)timelineFont.Value;
            timeline.Controls.AddRange(new Control[] { timelineColor, timelineFontLabel, timelineFont });
            panelWaveform.AutoScroll = true;
            panelWaveform.Controls.Add(timeline);
            var panels = new[] { panelGeneral, panelSubtitleFormats, panelShortcuts, panelSyntaxColoring, panelVideoPlayer, panelWaveform, panelTools, panelAutoTranslate, panelToolBar, panelFont, panelNetwork, panelFileTypeAssociations };
            var search = new TextBox { Name = "classicSettingsSearch", Left = listBoxSection.Left, Top = listBoxSection.Top, Width = listBoxSection.Width, AccessibleName = ClassicEditor55Settings.L("Поиск настроек", "Search settings") };
            _classicSettingsSearch = search;
            var tip = new ToolTip(components); tip.SetToolTip(search, ClassicEditor55Settings.L("Поиск по названиям, группам и вариантам. Enter: перейти; Esc: очистить.", "Search labels, groups and choices. Enter: open; Esc: clear."));
            listBoxSection.Top += search.Height + 6; listBoxSection.Height -= search.Height + 6;
            var results = new ListBox { Name = "classicSettingsSearchResults", Bounds = listBoxSection.Bounds, Anchor = listBoxSection.Anchor, Visible = false, HorizontalScrollbar = true, AccessibleName = ClassicEditor55Settings.L("Результаты поиска настроек", "Settings search results") };
            Controls.Add(search); Controls.Add(results);
            search.TextChanged += (s, e) =>
            {
                var query = search.Text.Trim(); results.Items.Clear(); results.Visible = query.Length > 0;
                if (query.Length == 0) return;
                if (_classicSearchItems.Count == 0)
                    for (var index = 0; index < panels.Length; index++) IndexClassicSettings(panels[index], index, listBoxSection.Items[index].ToString());
                var words = SearchQuery.Tokenize(query);
                var hits = _classicSearchItems.Where(hit => SearchQuery.Matches(hit.Search, words)).ToList();
                if (hits.Count == 0) hits = _classicSearchItems.Where(hit => SearchQuery.Matches(hit.Search, words, allowTypos: true)).ToList();
                results.Items.AddRange(hits.Cast<object>().ToArray());
                if (hits.Count == 0) results.Items.Add(ClassicEditor55Settings.L("Нет подходящих настроек", "No matching settings"));
                else results.SelectedIndex = 0;
                results.BringToFront();
            };
            Action activate = () =>
            {
                if (!(results.SelectedItem is ClassicSettingSearchHit hit)) return;
                listBoxSection.SelectedIndex = hit.Section;
                results.Visible = false;
                if (_classicHighlighted != null) _classicHighlighted.BackColor = _classicHighlightColor;
                _classicHighlighted = hit.Control; _classicHighlightColor = hit.Control.BackColor;
                hit.Control.BackColor = SystemColors.Info;
                for (Control parent = hit.Control.Parent; parent != null; parent = parent.Parent)
                {
                    if (parent is TabPage page && page.Parent is TabControl tabs) tabs.SelectedTab = page;
                    if (parent is ScrollableControl scroll) scroll.ScrollControlIntoView(hit.Control);
                }
                hit.Control.Focus();
                if (hit.Node != null && hit.Control is TreeView tree) { tree.SelectedNode = hit.Node; hit.Node.EnsureVisible(); }
            };
            results.DoubleClick += (s, e) => activate();
            results.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { activate(); e.SuppressKeyPress = true; } };
            search.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { activate(); e.SuppressKeyPress = true; } else if (e.KeyCode == Keys.Down && results.Visible) { results.Focus(); e.SuppressKeyPress = true; } else if (e.KeyCode == Keys.Escape && search.TextLength > 0) { search.Clear(); e.SuppressKeyPress = true; } };
            FormClosing += (s, e) =>
            {
                if (DialogResult != DialogResult.OK || e.Cancel) return;
                _classic55Settings.ActorEditBox = _classicActorEdit.Checked; _classic55Settings.CopyTextBlankLine = _classicCopyBlank.Checked; _classic55Settings.ThemeForegroundIcons = _classicThemeIcons.Checked;
                try
                {
                    _classic55Settings.Save();
                    if (_main != null) _main.ClassicQualityPanelEnabled = _showQualityPanel.Checked;
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { MessageBox.Show(this, error.Message, Text); e.Cancel = true; }
            };
        }

        private bool Classic55SettingsChanged()
        {
            _classic55Settings.ActorEditBox = _classicActorEdit.Checked;
            _classic55Settings.CopyTextBlankLine = _classicCopyBlank.Checked;
            _classic55Settings.ThemeForegroundIcons = _classicThemeIcons.Checked;
            return _classic55Original != Newtonsoft.Json.JsonConvert.SerializeObject(_classic55Settings) ||
                   _showQualityPanel.Checked != (_main?.ClassicQualityPanelEnabled == true);
        }

        private void IndexClassicSettings(Control control, int section, string ancestry)
        {
            var ownText = control.Text.Replace("&", "");
            var groupText = control is GroupBox || control is TabPage ? ancestry + " / " + ownText : ancestry;
            var combo = control as ComboBox;
            var nikseCombo = control as NikseComboBox;
            if (control is TreeView tree)
                foreach (TreeNode node in tree.Nodes) IndexClassicSettingsNode(tree, node, section, ancestry);
            if (!(control is Panel) && !(control is TextBoxBase) && (ownText.Length > 0 || combo != null || nikseCombo != null))
            {
                var englishName = Regex.Replace(control.Name, "([a-z])([A-Z])", "$1 $2");
                var choices = combo != null ? string.Join(" ", combo.Items.Cast<object>()) : nikseCombo != null ? string.Join(" ", nikseCombo.Items.Cast<object>()) : "";
                var caption = ownText;
                if (combo != null || nikseCombo != null)
                {
                    var label = control.Parent.Controls.Cast<Control>().Where(c => c is Label && c.Top <= control.Bottom && c.Bottom >= control.Top && c.Left < control.Left).OrderBy(c => control.Left - c.Right).FirstOrDefault();
                    caption = label == null ? englishName : label.Text.Replace("&", "");
                }
                _classicSearchItems.Add(new ClassicSettingSearchHit { Control = control, Section = section, Caption = ancestry + " → " + caption, Search = groupText + " " + caption + " " + ownText + " " + englishName + " " + choices });
            }
            foreach (Control child in control.Controls) IndexClassicSettings(child, section, groupText);
        }

        private void IndexClassicSettingsNode(TreeView tree, TreeNode node, int section, string ancestry)
        {
            var caption = node.Text.Replace("&", "");
            var path = ancestry + " / " + caption;
            _classicSearchItems.Add(new ClassicSettingSearchHit { Control = tree, Node = node, Section = section, Caption = path, Search = path });
            foreach (TreeNode child in node.Nodes) IndexClassicSettingsNode(tree, child, section, path);
        }
    }
}
