using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms.AudioToText
{
    public sealed partial class PostProcessingSettings : Form
    {
        public bool AddPeriods { get; set; }
        public bool MergeLines { get; set; }
        public bool SplitLines { get; set; }
        public bool FixCasing { get; set; }
        public bool FixShortDuration { get; set; }
        public bool ApplyMultipleReplace { get; set; }
        private readonly CheckBox _multipleReplace;
        public bool FixCommonErrors { get; set; }
        public bool UseBuiltInFixes { get; set; }
        public string FixProfile { get; set; }
        public Dictionary<string, string> FixProfiles { get; } =
            new Dictionary<string, string>(Configuration.Settings.Tools.WhisperPostProcessingFixProfiles, StringComparer.OrdinalIgnoreCase);
        private readonly CheckBox _fixCommonErrors;
        private readonly ComboBox _fixCommonErrorsRules;

        public PostProcessingSettings()
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            ClientSize = new Size(448, 300);
            _fixCommonErrors = new CheckBox
            {
                Name = "checkBoxFixCommonErrors", Text = LanguageSettings.Current.FixCommonErrors.Title,
                AutoSize = true, Left = checkBoxAddPeriods.Left, Top = checkBoxAddPeriods.Bottom + 8, TabIndex = 5,
            };
            _fixCommonErrorsRules = new ComboBox
            {
                Name = "comboBoxFixCommonErrorsRules", DropDownStyle = ComboBoxStyle.DropDownList,
                Left = _fixCommonErrors.Left + 18, Top = _fixCommonErrors.Top + 23, Width = 350, TabIndex = 6,
            };
            _fixCommonErrorsRules.Items.AddRange(new[] {
                ClassicSpeechSettings.L("Сохранённые правила Classic", "Saved Classic rules"),
                ClassicSpeechSettings.L("Стандартные правила Classic", "Built-in Classic rules"),
            });
            var save = new Button { Text = ClassicSpeechSettings.L("Сохранить текущие правила как…", "Save current Classic rules as…"),
                AutoSize = true, Name = "saveFixProfile", Left = _fixCommonErrorsRules.Left, Top = _fixCommonErrorsRules.Bottom + 8 };
            var remove = new Button { Text = ClassicSpeechSettings.L("Удалить", "Delete"), AutoSize = true, Name = "removeFixProfile",
                Left = save.Left + save.PreferredSize.Width + 6, Top = save.Top };
            _fixCommonErrorsRules.SelectedIndexChanged += (_, _) => remove.Enabled = _fixCommonErrors.Checked && _fixCommonErrorsRules.SelectedIndex >= 2;
            _fixCommonErrors.CheckedChanged += (_, _) =>
            {
                _fixCommonErrorsRules.Enabled = save.Enabled = _fixCommonErrors.Checked;
                remove.Enabled = _fixCommonErrors.Checked && _fixCommonErrorsRules.SelectedIndex >= 2;
            };
            save.Click += (_, _) => SaveNamedProfile();
            remove.Click += (_, _) =>
            {
                var name = (string)_fixCommonErrorsRules.SelectedItem;
                FixProfiles.Remove(name);
                _fixCommonErrorsRules.Items.Remove(name);
                _fixCommonErrorsRules.SelectedIndex = 0;
            };
            _multipleReplace = new CheckBox
            {
                Name = "checkBoxMultipleReplace", Text = ClassicSpeechSettings.L("Применить правила множественной замены", "Apply Multiple Replace rules"),
                AutoSize = true, Left = _fixCommonErrors.Left, Top = save.Bottom + 8, TabIndex = 9,
            };
            var replaceSettings = new Button
            {
                Name = "multipleReplaceSettings",
                Text = ClassicSpeechSettings.L("Настроить замены…", "Configure replacements…"),
                AutoSize = true, Left = _multipleReplace.Left + 18, Top = _multipleReplace.Bottom + 3, TabIndex = 10,
            };
            ClientSize = new Size(ClientSize.Width, ClientSize.Height + replaceSettings.Height + 7);
            replaceSettings.Click += (_, _) =>
            {
                using var form = new MultipleReplace();
                form.Initialize(new Nikse.SubtitleEdit.Core.Common.Subtitle(), null);
                form.ShowDialog(this);
            };
            Controls.AddRange(new Control[] { _fixCommonErrors, _fixCommonErrorsRules, save, remove, _multipleReplace, replaceSettings });
            save.Enabled = false;
            remove.Enabled = false;
            save.TabIndex = 7;
            remove.TabIndex = 8;
            buttonOK.TabIndex = 11;
            buttonCancel.TabIndex = 12;
            UiUtil.FixFonts(this);

            Text = LanguageSettings.Current.Settings.Title;

            checkBoxMergeShortLines.Text = LanguageSettings.Current.MergedShortLines.Title;
            checkBoxFixCasing.Text = LanguageSettings.Current.AudioToText.FixCasing;
            checkBoxAddPeriods.Text = LanguageSettings.Current.AudioToText.AddPeriods;
            checkBoxFixShortDuration.Text = LanguageSettings.Current.AudioToText.FixShortDuration;
            checkBoxSplitLongLines.Text = LanguageSettings.Current.SplitLongLines.Title;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
        }

        private void SaveNamedProfile()
        {
            using var dialog = new Form
            {
                Text = ClassicSpeechSettings.L("Название профиля", "Profile name"),
                FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false, ClientSize = new Size(360, 92),
            };
            UiUtil.PreInitialize(dialog);
            var nameBox = new TextBox { Left = 12, Top = 12, Width = 336, MaxLength = 100, AccessibleName = dialog.Text,
                Text = _fixCommonErrorsRules.SelectedIndex >= 2 ? (string)_fixCommonErrorsRules.SelectedItem : string.Empty };
            var ok = new Button { Text = LanguageSettings.Current.General.Ok, Left = 192, Top = 50, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = LanguageSettings.Current.General.Cancel, Left = 273, Top = 50, DialogResult = DialogResult.Cancel };
            ok.Enabled = nameBox.Text.Trim().Length > 0;
            nameBox.TextChanged += (_, _) => ok.Enabled = nameBox.Text.Trim().Length > 0;
            dialog.Controls.AddRange(new Control[] { nameBox, ok, cancel });
            dialog.AcceptButton = ok;
            dialog.CancelButton = cancel;
            UiUtil.FixFonts(dialog);
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            var name = nameBox.Text.Trim();
            for (var index = 0; index < _fixCommonErrorsRules.Items.Count; index++)
            {
                if (!string.Equals((string)_fixCommonErrorsRules.Items[index], name, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (index < 2)
                {
                    MessageBox.Show(this, ClassicSpeechSettings.L("Выберите другое название профиля.", "Choose another profile name."), Text);
                    return;
                }

                if (MessageBox.Show(this, ClassicSpeechSettings.L("Перезаписать выбранный профиль?", "Replace this profile?"),
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    return;
                }

                name = (string)_fixCommonErrorsRules.Items[index];
                break;
            }

            var current = Configuration.Settings.CommonErrors;
            current.SaveUserDefaultFixes();
            FixProfiles[name] = current.DefaultFixes;
            if (!_fixCommonErrorsRules.Items.Contains(name))
            {
                _fixCommonErrorsRules.Items.Add(name);
            }

            _fixCommonErrorsRules.SelectedItem = name;
        }

        private void PostProcessingSettings_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void buttonOK_Click(object sender, System.EventArgs e)
        {
            AddPeriods = checkBoxAddPeriods.Checked;
            MergeLines = checkBoxMergeShortLines.Checked;
            SplitLines = checkBoxSplitLongLines.Checked;
            FixCasing = checkBoxFixCasing.Checked;
            FixShortDuration = checkBoxFixShortDuration.Checked;
            FixCommonErrors = _fixCommonErrors.Checked;
            ApplyMultipleReplace = _multipleReplace.Checked;
            UseBuiltInFixes = _fixCommonErrorsRules.SelectedIndex == 1;
            FixProfile = _fixCommonErrorsRules.SelectedIndex >= 2 ? (string)_fixCommonErrorsRules.SelectedItem : null;

            DialogResult = DialogResult.OK;
        }

        private void buttonCancel_Click(object sender, System.EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }

        private void PostProcessingSettings_Shown(object sender, System.EventArgs e)
        {
            checkBoxAddPeriods.Checked = AddPeriods;
            checkBoxMergeShortLines.Checked = MergeLines;
            checkBoxSplitLongLines.Checked = SplitLines;
            checkBoxFixCasing.Checked = FixCasing;
            checkBoxFixShortDuration.Checked = FixShortDuration;
            _fixCommonErrors.Checked = FixCommonErrors;
            _multipleReplace.Checked = ApplyMultipleReplace;
            _fixCommonErrorsRules.Enabled = FixCommonErrors;
            foreach (var profile in FixProfiles.Keys)
            {
                _fixCommonErrorsRules.Items.Add(profile);
            }

            var namedIndex = FixProfile == null ? -1 : _fixCommonErrorsRules.Items.IndexOf(FixProfile);
            _fixCommonErrorsRules.SelectedIndex = namedIndex >= 2 ? namedIndex : UseBuiltInFixes ? 1 : 0;
        }
    }
}
