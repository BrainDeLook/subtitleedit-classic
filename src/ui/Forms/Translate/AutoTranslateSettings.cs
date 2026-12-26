using Nikse.SubtitleEdit.Core.AutoTranslate;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms.Translate
{
    public sealed partial class AutoTranslateSettings : Form
    {
        private readonly Type _engineType;
        private readonly TextBox _microsoftRegion = new TextBox();
        private readonly CheckBox _keepMusic = new CheckBox();
        private TextBox _localUrl, _localKey, _localModel;
        private CancellationTokenSource _modelRefresh;
        private bool _closeAfterModelRefresh;

        public AutoTranslateSettings(Type engineType, string engineName)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);

            Load += (_, _) =>
            {
                var available = Screen.FromControl(this).WorkingArea;
                MaximumSize = available.Size;
                if (Right > available.Right || Bottom > available.Bottom)
                {
                    Location = new System.Drawing.Point(Math.Max(available.Left, available.Right - Width),
                        Math.Max(available.Top, available.Bottom - Height));
                }
            };
            _engineType = engineType;
            var oldHeight=ClientSize.Height;ClientSize=new System.Drawing.Size(ClientSize.Width,oldHeight+30);
            nikseTextBoxPrompt.Height-=30;
            _keepMusic.Text=Nikse.SubtitleEdit.Logic.AssistedEditing.ClassicAssistedText.L("Не переводить реплики с музыкальными символами", "Keep music/lyric lines untranslated");
            _keepMusic.Name="classicKeepMusicLines";_keepMusic.AutoSize=true;_keepMusic.Left=12;_keepMusic.Top=buttonOk.Top-27;_keepMusic.Anchor=AnchorStyles.Left|AnchorStyles.Bottom;
            _keepMusic.Checked=Configuration.Settings.Tools.AutoTranslateKeepMusicLines;Controls.Add(_keepMusic);_keepMusic.BringToFront();

            if (engineType == typeof(OllamaTranslate) || engineType == typeof(LmStudioTranslate) || engineType == typeof(KoboldCppTranslate) ||
                engineType == typeof(LibreTranslate) || engineType == typeof(NoLanguageLeftBehindServe) || engineType == typeof(NoLanguageLeftBehindApi) || engineType == typeof(DeepLTranslate))
            {
                var tools = Configuration.Settings.Tools;
                var isOllama = engineType == typeof(OllamaTranslate); var isStudio = engineType == typeof(LmStudioTranslate);
                var isKobold = engineType == typeof(KoboldCppTranslate);
                var isLibre = engineType == typeof(LibreTranslate);
                var isServe = engineType == typeof(NoLanguageLeftBehindServe);
                var isNllb = isServe || engineType == typeof(NoLanguageLeftBehindApi);
                var url = isOllama ? tools.OllamaApiUrl : isStudio ? tools.LmStudioApiUrl : isKobold ? tools.KoboldCppUrl :
                    isLibre ? tools.AutoTranslateLibreUrl : isServe ? tools.AutoTranslateNllbServeUrl : isNllb ? tools.AutoTranslateNllbApiUrl : tools.AutoTranslateDeepLUrl;
                var key = isOllama ? tools.OllamaApiKey : isStudio ? tools.LmStudioApiKey : isKobold ? tools.KoboldCppApiKey : isLibre ? tools.AutoTranslateLibreApiKey : isNllb ? "" : tools.AutoTranslateDeepLApiKey;
                var top = nikseTextBoxPrompt.Top; const int extra = 90;
                nikseTextBoxPrompt.Top += extra; nikseTextBoxPrompt.Height -= extra;
                _localUrl = new TextBox { Name = "classicLocalTranslateUrl", Text = url, Left = nikseTextBoxPrompt.Left + 70, Top = top, Width = nikseTextBoxPrompt.Width - 70, Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
                _localKey = new TextBox { Name = "classicLocalTranslateKey", Text = key, UseSystemPasswordChar = true, Left = _localUrl.Left, Top = top + 28, Width = _localUrl.Width, Visible = !isNllb, Anchor = _localUrl.Anchor };
                _localModel = new TextBox { Name = "classicLocalTranslateModel", Text = isOllama ? tools.OllamaModel : isStudio ? tools.LmStudioModel : "", Left = _localUrl.Left, Top = top + 56, Width = _localUrl.Width, Visible = isOllama || isStudio, Anchor = _localUrl.Anchor };
                Controls.AddRange(new Control[] { _localUrl, _localKey, _localModel,
                    new Label { Text = "URL", AutoSize = true, Left = nikseTextBoxPrompt.Left, Top = top + 4 },
                    new Label { Text = "API key", AutoSize = true, Left = nikseTextBoxPrompt.Left, Top = top + 32, Visible = !isNllb },
                    new Label { Text = "Model", AutoSize = true, Left = nikseTextBoxPrompt.Left, Top = top + 60, Visible = isOllama || isStudio } });
                if (isStudio || isOllama)
                {
                    var browse = new Button { Name = "classicLocalTranslateBrowse", Text = Nikse.SubtitleEdit.Forms.AudioToText.ClassicSpeechSettings.L("Обзор…", "Browse…"), Width = 90, Height = _localModel.Height + 2, Left = _localModel.Right - 90, Top = _localModel.Top - 1, Anchor = AnchorStyles.Top | AnchorStyles.Right };
                    _localModel.Width -= browse.Width + 5;
                    Controls.Add(browse);
                    browse.Click += async (sender, e) =>
                    {
                        if (_modelRefresh != null) return;
                        _modelRefresh = new CancellationTokenSource(); browse.Enabled = false;
                        try
                        {
                            var api = new Nikse.SubtitleEdit.Logic.SpeechToText.ClassicCompatibleAsrSettings { Url = _localUrl.Text.Trim(), ApiKey = _localKey.Text.Trim(), TimeoutSeconds = 60 };
                            using (var client = new ClassicAiClient(api))
                            {
                                var models = await client.GetModelsAsync(_modelRefresh.Token);
                                var menu = new ContextMenuStrip();
                                foreach (var model in models) menu.Items.Add(model, null, (item, args) => _localModel.Text = model);
                                menu.Closed += (item, args) => menu.Dispose();
                                menu.Show(browse, 0, browse.Height);
                            }
                        }
                        catch (OperationCanceledException) { }
                        catch (Exception error) { MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
                        finally { _modelRefresh.Dispose(); _modelRefresh = null; browse.Enabled = true; if (_closeAfterModelRefresh) Close(); }
                    };
                    FormClosing += (sender, e) => { if (_modelRefresh != null) { _closeAfterModelRefresh = true; _modelRefresh.Cancel(); e.Cancel = true; } };
                }
            }
            Text = LanguageSettings.Current.General.Advanced;
            labelDelay.Text = LanguageSettings.Current.GoogleTranslate.Delay;
            labelMaxBytes.Text = LanguageSettings.Current.GoogleTranslate.MaxBytes;
            labelParagraphHandling.Text = LanguageSettings.Current.GoogleTranslate.LineMergeHandling;
            labelPrompt.Text = string.Format(LanguageSettings.Current.GoogleTranslate.PromptX, engineName);
            buttonOk.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;

            nikseUpDownDelay.Value = Configuration.Settings.Tools.AutoTranslateDelaySeconds;

            if (Configuration.Settings.Tools.AutoTranslateMaxBytes <= 0)
            {
                Configuration.Settings.Tools.AutoTranslateMaxBytes = new ToolsSettings().AutoTranslateMaxBytes;
            }
            nikseUpDownMaxBytes.Value = Configuration.Settings.Tools.AutoTranslateMaxBytes;

            comboBoxParagraphHandling.Left = labelParagraphHandling.Right + 4;
            nikseUpDownDelay.Left = labelDelay.Right + 4;
            nikseUpDownMaxBytes.Left = labelMaxBytes.Right + 4;

            labelTemperature.Visible = false;
            nikseUpDownTemperature.Visible = false;
            nikseUpDownTemperature.Left = labelTemperature.Right + 4;

            if (_engineType == typeof(ChatGptTranslate))
            {
                nikseTextBoxPrompt.Text = Configuration.Settings.Tools.ChatGptPrompt;
                if (string.IsNullOrWhiteSpace(nikseTextBoxPrompt.Text))
                {
                    nikseTextBoxPrompt.Text = new ToolsSettings().ChatGptPrompt;
                }
            }
            else if (_engineType == typeof(OllamaTranslate))
            {
                nikseTextBoxPrompt.Text = Configuration.Settings.Tools.OllamaPrompt;
                if (string.IsNullOrWhiteSpace(nikseTextBoxPrompt.Text))
                {
                    nikseTextBoxPrompt.Text = new ToolsSettings().OllamaPrompt;
                }
            }
            else if (_engineType == typeof(LmStudioTranslate))
            {
                nikseTextBoxPrompt.Text = Configuration.Settings.Tools.LmStudioPrompt;
                if (string.IsNullOrWhiteSpace(nikseTextBoxPrompt.Text))
                {
                    nikseTextBoxPrompt.Text = new ToolsSettings().LmStudioPrompt;
                }
            }
            else if (_engineType == typeof(KoboldCppTranslate))
            {
                nikseTextBoxPrompt.Text = Configuration.Settings.Tools.KoboldCppPrompt;
                if (string.IsNullOrWhiteSpace(nikseTextBoxPrompt.Text))
                {
                    nikseTextBoxPrompt.Text = new ToolsSettings().KoboldCppPrompt;
                }

                labelTemperature.Visible = true;
                nikseUpDownTemperature.Visible = true;
                if (Configuration.Settings.Tools.KoboldCppTemperature < 0.0m || Configuration.Settings.Tools.KoboldCppTemperature > 1.5m)
                {
                    Configuration.Settings.Tools.KoboldCppTemperature = new ToolsSettings().KoboldCppTemperature;
                }
                nikseUpDownTemperature.Value = Configuration.Settings.Tools.KoboldCppTemperature;
            }
            else if (_engineType == typeof(AnthropicTranslate))
            {
                nikseTextBoxPrompt.Text = Configuration.Settings.Tools.AnthropicPrompt;
                if (string.IsNullOrWhiteSpace(nikseTextBoxPrompt.Text))
                {
                    nikseTextBoxPrompt.Text = new ToolsSettings().AnthropicPrompt;
                }
            }
            else if (_engineType == typeof(GroqTranslate))
            {
                nikseTextBoxPrompt.Text = Configuration.Settings.Tools.GroqPrompt;
                if (string.IsNullOrWhiteSpace(nikseTextBoxPrompt.Text))
                {
                    nikseTextBoxPrompt.Text = new ToolsSettings().GroqPrompt;
                }
            }
            else if (_engineType == typeof(DeepSeekTranslate))
            {
                nikseTextBoxPrompt.Text = Configuration.Settings.Tools.DeepSeekPrompt;
                if (string.IsNullOrWhiteSpace(nikseTextBoxPrompt.Text))
                {
                    nikseTextBoxPrompt.Text = new ToolsSettings().DeepSeekPrompt;
                }
            }
            else if (_engineType == typeof(AvalAi))
            {
                nikseTextBoxPrompt.Text = Configuration.Settings.Tools.AvalAiPrompt;
                if (string.IsNullOrWhiteSpace(nikseTextBoxPrompt.Text))
                {
                    nikseTextBoxPrompt.Text = new ToolsSettings().AvalAiPrompt;
                }
            }
            else if (_engineType == typeof(OpenRouterTranslate))
            {
                nikseTextBoxPrompt.Text = Configuration.Settings.Tools.OpenRouterPrompt;
                if (string.IsNullOrWhiteSpace(nikseTextBoxPrompt.Text))
                {
                    nikseTextBoxPrompt.Text = new ToolsSettings().OpenRouterPrompt;
                }
            }
            else if (_engineType == typeof(MistralTranslate))
            {
                nikseTextBoxPrompt.Text = Configuration.Settings.Tools.AutoTranslateMistralPrompt;
                if (string.IsNullOrWhiteSpace(nikseTextBoxPrompt.Text))
                {
                    nikseTextBoxPrompt.Text = new ToolsSettings().AutoTranslateMistralPrompt;
                }
            }
            else if (_engineType == typeof(GeminiTranslate))
            {
                nikseTextBoxPrompt.Text = Configuration.Settings.Tools.GeminiPrompt;
                if (string.IsNullOrWhiteSpace(nikseTextBoxPrompt.Text))
                {
                    nikseTextBoxPrompt.Text = new ToolsSettings().GeminiPrompt;
                }
            }
            else if (_engineType == typeof(MicrosoftTranslator))
            {
                labelPrompt.Text = Nikse.SubtitleEdit.Logic.AssistedEditing.ClassicAssistedText.L("Регион Azure Translator", "Azure Translator region");
                nikseTextBoxPrompt.Visible = false;
                _microsoftRegion.Text = Configuration.Settings.Tools.MicrosoftTranslatorRegion;
                _microsoftRegion.SetBounds(nikseTextBoxPrompt.Left, nikseTextBoxPrompt.Top, 350, 25); Controls.Add(_microsoftRegion);
                Controls.Add(new Label { Text = Nikse.SubtitleEdit.Logic.AssistedEditing.ClassicAssistedText.L("Например westus2. Пустое поле или global используют общий endpoint.", "For example westus2. Empty or global uses the configured global endpoint."), AutoSize = true, MaximumSize = new System.Drawing.Size(730, 0), Left = nikseTextBoxPrompt.Left, Top = nikseTextBoxPrompt.Top + 35 });
                MinimumSize = new System.Drawing.Size(MinimumSize.Width, MinimumSize.Height - 130); Height -= 130;
            }
            else
            {
                labelPrompt.Visible = false;
                nikseTextBoxPrompt.Visible = false;
                MinimumSize = new System.Drawing.Size(MinimumSize.Width, MinimumSize.Height - nikseTextBoxPrompt.Height);
                Height -= nikseTextBoxPrompt.Height;
                this.FormBorderStyle = FormBorderStyle.FixedSingle;
            }

            comboBoxParagraphHandling.Items.Clear();
            comboBoxParagraphHandling.Items.Add(LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.Default);
            comboBoxParagraphHandling.Items.Add(LanguageSettings.Current.GoogleTranslate.TranslateLinesSeparately);
            comboBoxParagraphHandling.SelectedIndex = 0;
            if (Enum.TryParse<TranslateStrategy>(Configuration.Settings.Tools.AutoTranslateStrategy, out var ts) &&
                ts == TranslateStrategy.TranslateEachLineSeparately)
            {
                comboBoxParagraphHandling.SelectedIndex = 1;
            }
        }

        private void buttonOk_Click(object sender, EventArgs e)
        {
            if (_localUrl != null)
            {
                // An empty URL keeps the stored endpoint; an empty optional key/model clears it.
                var url = _localUrl.Text.Trim();
                if (url.Length > 0 && (!Uri.TryCreate(url, UriKind.Absolute, out var endpoint) || endpoint.Scheme != "http" && endpoint.Scheme != "https" || endpoint.UserInfo.Length > 0 || endpoint.Query.Length > 0 || endpoint.Fragment.Length > 0)) { MessageBox.Show(this, "Enter an HTTP(S) server URL without credentials, query or fragment.", Text); return; }
                var tools = Configuration.Settings.Tools;
                if (_engineType == typeof(OllamaTranslate)) { if (url.Length > 0) tools.OllamaApiUrl = url; tools.OllamaApiKey = _localKey.Text.Trim(); tools.OllamaModel = _localModel.Text.Trim(); }
                else if (_engineType == typeof(LmStudioTranslate)) { if (url.Length > 0) tools.LmStudioApiUrl = url; tools.LmStudioApiKey = _localKey.Text.Trim(); tools.LmStudioModel = _localModel.Text.Trim(); }
                else if (_engineType == typeof(KoboldCppTranslate)) { if (url.Length > 0) tools.KoboldCppUrl = url; tools.KoboldCppApiKey = _localKey.Text.Trim(); }
                else if (_engineType == typeof(LibreTranslate)) { if (url.Length > 0) tools.AutoTranslateLibreUrl = url; tools.AutoTranslateLibreApiKey = _localKey.Text.Trim(); }
                else if (_engineType == typeof(NoLanguageLeftBehindServe)) { if (url.Length > 0) tools.AutoTranslateNllbServeUrl = url; }
                else if (_engineType == typeof(NoLanguageLeftBehindApi)) { if (url.Length > 0) tools.AutoTranslateNllbApiUrl = url; }
                else if (_engineType == typeof(DeepLTranslate)) { if (url.Length > 0) tools.AutoTranslateDeepLUrl = url; tools.AutoTranslateDeepLApiKey = _localKey.Text.Trim(); }
            }

            Configuration.Settings.Tools.AutoTranslateKeepMusicLines = _keepMusic.Checked;
            if (_engineType == typeof(MicrosoftTranslator))
            {
                try { MicrosoftTranslator.GetTokenEndpoint(Configuration.Settings.Tools.MicrosoftTranslatorTokenEndpoint, _microsoftRegion.Text); }
                catch (ArgumentException ex) { MessageBox.Show(this, ex.Message, Text); return; }
                Configuration.Settings.Tools.MicrosoftTranslatorRegion = _microsoftRegion.Text.Trim();
            }

            if (nikseTextBoxPrompt.Text.Replace("{0}", string.Empty).Replace("{1}", string.Empty).Contains('{'))
            {
                MessageBox.Show("Character not allowed in prompt: '{' (besides '{0}' and '{1}')");
                return;
            }

            if (nikseTextBoxPrompt.Text.Replace("{0}", string.Empty).Replace("{1}", string.Empty).Contains('}'))
            {
                MessageBox.Show("Character not allowed in prompt: '}' (besides '{0}' and '{1}')");
                return;
            }

            if (nikseTextBoxPrompt.Text.Length > 4000)
            {
                MessageBox.Show("Warning: Prompt may be too long for some translation engines.");
            }

            Configuration.Settings.Tools.AutoTranslateDelaySeconds = (int)nikseUpDownDelay.Value;
            Configuration.Settings.Tools.AutoTranslateMaxBytes = (int)nikseUpDownMaxBytes.Value;

            if (_engineType == typeof(ChatGptTranslate))
            {
                Configuration.Settings.Tools.ChatGptPrompt = nikseTextBoxPrompt.Text;
            }
            else if (_engineType == typeof(OllamaTranslate))
            {
                Configuration.Settings.Tools.OllamaPrompt = nikseTextBoxPrompt.Text;
            }
            else if (_engineType == typeof(LmStudioTranslate))
            {
                Configuration.Settings.Tools.LmStudioPrompt = nikseTextBoxPrompt.Text;
            }
            else if (_engineType == typeof(KoboldCppTranslate))
            {
                Configuration.Settings.Tools.KoboldCppPrompt = nikseTextBoxPrompt.Text;
                Configuration.Settings.Tools.KoboldCppTemperature = (decimal)nikseUpDownTemperature.Value;
            }
            else if (_engineType == typeof(AnthropicTranslate))
            {
                Configuration.Settings.Tools.AnthropicPrompt = nikseTextBoxPrompt.Text;
            }
            else if (_engineType == typeof(GroqTranslate))
            {
                Configuration.Settings.Tools.GroqPrompt = nikseTextBoxPrompt.Text;
            }
            else if (_engineType == typeof(DeepSeekTranslate))
            {
                Configuration.Settings.Tools.DeepSeekPrompt = nikseTextBoxPrompt.Text;
            }
            else if (_engineType == typeof(AvalAi))
            {
                Configuration.Settings.Tools.AvalAiPrompt = nikseTextBoxPrompt.Text;
            }
            else if (_engineType == typeof(OpenRouterTranslate))
            {
                Configuration.Settings.Tools.OpenRouterPrompt = nikseTextBoxPrompt.Text;
            }
            else if (_engineType == typeof(MistralTranslate))
            {
                Configuration.Settings.Tools.AutoTranslateMistralPrompt = nikseTextBoxPrompt.Text;
            }
            else if (_engineType == typeof(GeminiTranslate))
            {
                Configuration.Settings.Tools.GeminiPrompt = nikseTextBoxPrompt.Text;
            }

            if (comboBoxParagraphHandling.SelectedIndex == 1)
            {
                Configuration.Settings.Tools.AutoTranslateStrategy = TranslateStrategy.TranslateEachLineSeparately.ToString();
            }
            else
            {
                Configuration.Settings.Tools.AutoTranslateStrategy = TranslateStrategy.Default.ToString();
            }

            DialogResult = DialogResult.OK;
        }

        private void buttonCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }

        private void buttonCancel_KeyDown(object sender, KeyEventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }

        private void AutoTranslateSettings_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
            else if (e.KeyData == UiUtil.HelpKeys)
            {
                UiUtil.ShowHelp("#translation");
            }
        }
    }
}
