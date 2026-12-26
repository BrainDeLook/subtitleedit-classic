using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Nikse.SubtitleEdit.Forms.AudioToText
{
    public sealed class ClassicAzureAsrForm : Form
    {
        public ClassicAzureAsrForm()
        {
            UiUtil.PreInitialize(this);
            Text = ClassicSpeechCatalog.AzureSpeech;
            ClientSize = new Size(640, 440);
            MinimumSize = new Size(580, 450);
            StartPosition = FormStartPosition.CenterParent;
            var settings = ClassicCloudAsrSettings.Load(ClassicAzureAsr.Backend);
            var table = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2 };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(table);

            var region = new TextBox { Name = "azureAsrRegion", Text = settings.Region };
            var key = new TextBox { Name = "azureAsrApiKey", Text = settings.Api.ApiKey, UseSystemPasswordChar = true };
            var model = new ComboBox { Name = "azureAsrModel", DropDownStyle = ComboBoxStyle.DropDown, Text = settings.Api.Model };
            model.Items.AddRange(new[] { ClassicAzureAsr.DefaultModel, "MAI-Transcribe-2", "standard" });
            var locale = new TextBox { Name = "azureAsrLocale", Text = settings.AzureLocale };
            var phrases = new TextBox
            {
                Name = "azureAsrPhraseList", Text = settings.AzurePhraseList,
                Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 82, AcceptsReturn = true,
            };
            var chunk = new NumericUpDown
            {
                Name = "azureAsrChunkSeconds", Minimum = 5, Maximum = 600,
                Value = Math.Max(5, Math.Min(600, settings.Api.ChunkSeconds)),
            };
            var timeout = new NumericUpDown
            {
                Name = "azureAsrTimeout", Minimum = 10, Maximum = 3600,
                Value = Math.Max(10, Math.Min(3600, settings.Api.TimeoutSeconds)),
            };
            var diarization = new CheckBox
            {
                Name = "azureAsrDiarization", Checked = settings.AzureDiarization, AutoSize = true,
                Text = ClassicSpeechSettings.L("Определять говорящих", "Detect speakers"),
            };
            var fields = new (string Label, Control Field)[]
            {
                (ClassicSpeechSettings.L("Регион или URL ресурса", "Resource region or URL"), region),
                (ClassicSpeechSettings.L("Ключ Azure Speech", "Azure Speech key"), key),
                (ClassicSpeechSettings.L("Модель", "Model"), model),
                (ClassicSpeechSettings.L("Код языка (необязательно)", "Language code (optional)"), locale),
                (ClassicSpeechSettings.L("Подсказки, по одной на строку", "Phrase hints, one per line"), phrases),
                (ClassicSpeechSettings.L("Длина части, секунд", "Chunk length, seconds"), chunk),
                (ClassicSpeechSettings.L("Таймаут, секунд", "Timeout, seconds"), timeout),
            };
            foreach (var (label, field) in fields)
            {
                var row = table.RowCount++;
                table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                table.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(3, 7, 8, 3) }, 0, row);
                field.Dock = DockStyle.Fill;
                table.Controls.Add(field, 1, row);
            }

            table.Controls.Add(diarization, 1, table.RowCount++);
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var details = new Label
            {
                Dock = DockStyle.Fill, AutoSize = true, MaximumSize = new Size(560, 0), Padding = new Padding(3, 7, 0, 7),
                Text = ClassicSpeechSettings.L(
                    "Аудио отправляется в Azure. Пустые поля региона и ключа используют настройки озвучки Azure. Номера говорящих считаются отдельно для каждой части.",
                    "Audio is sent to Azure. Blank region and key fields use the Azure text-to-speech settings. Speaker numbers are assigned separately for each chunk."),
            };
            table.Controls.Add(details, 0, table.RowCount++);
            table.SetColumnSpan(details, 2);
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
            var cancel = new Button { Text = LanguageSettings.Current.General.Cancel, DialogResult = DialogResult.Cancel, AutoSize = true };
            var ok = new Button { Name = "saveAzureAsr", Text = LanguageSettings.Current.General.Ok, AutoSize = true };
            buttons.Controls.AddRange(new Control[] { cancel, ok });
            table.Controls.Add(buttons, 0, table.RowCount++);
            table.SetColumnSpan(buttons, 2);
            AcceptButton = ok;
            CancelButton = cancel;
            ok.Click += (_, _) =>
            {
                settings.Region = region.Text.Trim();
                settings.Api.ApiKey = key.Text.Trim();
                settings.Api.Model = string.IsNullOrWhiteSpace(model.Text) ? ClassicAzureAsr.DefaultModel : model.Text.Trim();
                settings.AzureLocale = locale.Text.Trim();
                settings.AzurePhraseList = phrases.Text.Trim();
                settings.Api.ChunkSeconds = (int)chunk.Value;
                settings.Api.TimeoutSeconds = (int)timeout.Value;
                settings.AzureDiarization = diarization.Checked;
                try
                {
                    settings.Save(ClassicAzureAsr.Backend);
                    DialogResult = DialogResult.OK;
                }
                catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException)
                {
                    MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            UiUtil.FixFonts(this);
        }
    }
}
