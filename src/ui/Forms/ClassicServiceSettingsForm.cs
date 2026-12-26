using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Forms.AudioToText;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Translate;
using Newtonsoft.Json.Linq;

namespace Nikse.SubtitleEdit.Forms
{
    public class ClassicServiceSettingsForm : Form
    {
        protected readonly Dictionary<string, TextBox> Fields = new Dictionary<string, TextBox>();
        protected readonly TableLayoutPanel _table;
        protected readonly FlowLayoutPanel _footer;
        private readonly Button _save;
        private CancellationTokenSource _download;
        public ClassicServiceSettingsForm(string title)
        {
            Text = title; ClientSize = new Size(700, 470); MinimumSize = new Size(600, 400); StartPosition = FormStartPosition.CenterParent;
            _footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6), WrapContents = false };
            var cancel = new Button { Text = ClassicSpeechSettings.L("Отмена", "Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
            _save = new Button { Text = ClassicSpeechSettings.L("Сохранить", "Save"), AutoSize = true };
            _footer.Controls.AddRange(new Control[] { cancel, _save });
            _table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(12) };
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180)); _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true }; scroll.Controls.Add(_table);
            Controls.Add(scroll); Controls.Add(_footer); AcceptButton = _save; CancelButton = cancel;
            FormClosing += (s, e) => { if (_download != null) { _download.Cancel(); e.Cancel = true; } };
        }
        protected void Add(string key, string label, string value, bool secret = false, bool multiline = false)
        {
            var row = _table.RowCount++; _table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _table.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(3, 7, 3, 8) }, 0, row);
            var text = new TextBox { Name = key, Text = value, Dock = DockStyle.Fill, UseSystemPasswordChar = secret, Multiline = multiline, Height = multiline ? 100 : 23, ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None };
            Fields.Add(key, text); _table.Controls.Add(text, 1, row);
        }
        protected void SaveWith(Action save) => _save.Click += (s, e) => { try { save(); DialogResult = DialogResult.OK; } catch (Exception error) { MessageBox.Show(this, error.Message, Text); } };
        protected CheckBox AddCheck(string label,bool value)
        {
            var box=new CheckBox{Text=label,Checked=value,AutoSize=true};var row=_table.RowCount++;_table.RowStyles.Add(new RowStyle(SizeType.AutoSize));_table.Controls.Add(box,1,row);return box;
        }
        protected void DownloadWith(Func<CancellationToken, IProgress<SpeechProgress>, Task> action, string caption = null)
        {
            var button = new Button { Text = caption ?? ClassicSpeechSettings.L("Скачать движок и модели", "Download engine and models"), AutoSize = true };
            _footer.Controls.Add(button);
            button.Click += async (s, e) => {
                if (_download != null) return;
                var enabled = _footer.Controls.OfType<Button>().ToDictionary(b => b, b => b.Enabled);
                foreach (var item in enabled.Keys.Where(b => b.DialogResult != DialogResult.Cancel)) item.Enabled = false;
                _download = new CancellationTokenSource(); _save.Enabled = button.Enabled = false; _table.Enabled = false; var title = Text;
                try { await action(_download.Token, new Progress<SpeechProgress>(p => Text = title + " — " + p.Message)); MessageBox.Show(this, ClassicSpeechSettings.L("Готово", "Ready"), title); }
                catch (OperationCanceledException) { }
                catch (Exception error) { MessageBox.Show(this, error.Message, title); }
                finally { _download.Dispose(); _download = null; foreach (var item in enabled) item.Key.Enabled = item.Value; _table.Enabled = true; Text = title; }
            };
        }
    }
    public sealed class ClassicTranslationForm : ClassicServiceSettingsForm
    {
        private CancellationTokenSource _modelRefresh;
        private bool _modelRefreshClose;
        public ClassicTranslationForm(string id) : this(id, null) { }
        public ClassicTranslationForm(string id, Subtitle subtitle, TranslationPair source = null, TranslationPair target = null)
            : base(ClassicSpeechSettings.L("Настройки перевода", "Translation settings") + " — " + (id == "opencode-go" ? "OpenCode Go" : id))
        {
            FormClosing+=(sender,e)=>{if(_modelRefresh!=null){_modelRefreshClose=true;_modelRefresh.Cancel();e.Cancel=true;}};
            var settings = ClassicTranslationSettings.Load(id);
            var openCode = id == "opencode-go";
            var advanced = id.EndsWith("-advanced", StringComparison.Ordinal);
            var keepMusic=AddCheck(ClassicSpeechSettings.L("Не переводить реплики с музыкальными символами", "Keep music/lyric lines untranslated"), Configuration.Settings.Tools.AutoTranslateKeepMusicLines);
            CheckBox local=null;
            if(id=="llama" || id=="llama-advanced")
            {
                local=AddCheck(ClassicSpeechSettings.L("Запускать локальный llama.cpp автоматически","Start managed local llama.cpp automatically"),settings.UseLocalLlama);
                var manager=new Button{Text=ClassicSpeechSettings.L("Движок и AI-модели…","Engine and AI models…"),AutoSize=true};var row=_table.RowCount++;_table.Controls.Add(manager,1,row);manager.Click+=(o,e)=>{using(var form=new ClassicLlamaForm())form.ShowDialog(this);};
            }
            if (id != "madlad")
            {
                Add("url", "URL", openCode ? ClassicOnlineTranslationModels.OpenCodeGoChatUrl : settings.Api.Url);
                Fields["url"].ReadOnly = openCode;
                Add("key", id == "lara" ? "Lara secret" : ClassicSpeechSettings.L("Ключ API", "API key"), settings.Api.ApiKey, true);
            }
            if (id != "lara")
            {
                Add("model", ClassicSpeechSettings.L("Модель", "Model"), settings.Api.Model);
                var models = ClassicOnlineTranslationModels.ForEngine(id);
                if (models.Length > 0)
                {
                    Fields["model"].AutoCompleteCustomSource.AddRange(models);
                    Fields["model"].AutoCompleteSource = AutoCompleteSource.CustomSource;
                    Fields["model"].AutoCompleteMode = AutoCompleteMode.Suggest;
                }
            }
            if (advanced || openCode)
            {
                var choices = new ComboBox { Name="classicRemoteModels", Dock=DockStyle.Fill, DropDownStyle=ComboBoxStyle.DropDownList };
                var refresh = new Button { Name="classicRefreshRemoteModels", Text=ClassicSpeechSettings.L("Обновить список моделей", "Refresh model list"), AutoSize=false, Dock=DockStyle.Fill, Height=42 };
                var row=_table.RowCount++;_table.RowStyles.Add(new RowStyle(SizeType.AutoSize));_table.Controls.Add(refresh,0,row);_table.Controls.Add(choices,1,row);
                choices.SelectedIndexChanged+=(sender,e)=>{if(choices.SelectedItem!=null)Fields["model"].Text=choices.SelectedItem.ToString();};
                if(local!=null){refresh.Enabled=!local.Checked;local.CheckedChanged+=(sender,e)=>refresh.Enabled=!local.Checked;}
                refresh.Click+=async(sender,e)=>
                {
                    if(_modelRefresh!=null)return;
                    _modelRefresh=new CancellationTokenSource();refresh.Enabled=false;choices.Enabled=false;
                    try
                    {
                        var api = new ClassicCompatibleAsrSettings
                        {
                            Url = Fields["url"].Text.Trim(), ApiKey = openCode ? string.Empty : Fields["key"].Text.Trim(), TimeoutSeconds = 60,
                        };
                        using(var client=new ClassicAiClient(api))
                        {
                            var models = await client.GetModelsAsync(_modelRefresh.Token,
                                openCode ? ClassicOnlineTranslationModels.OpenCodeGoModelsUrl : null, openCode ? "chat" : null);
                            var current=Fields["model"].Text;choices.Items.Clear();choices.Items.AddRange(models.Cast<object>().ToArray());
                            choices.SelectedItem=models.FirstOrDefault(model=>model==current);
                            Fields["model"].AutoCompleteMode=AutoCompleteMode.SuggestAppend;Fields["model"].AutoCompleteSource=AutoCompleteSource.CustomSource;
                            Fields["model"].AutoCompleteCustomSource.Clear();Fields["model"].AutoCompleteCustomSource.AddRange(models.ToArray());
                            choices.DroppedDown=true;
                        }
                    }
                    catch(OperationCanceledException) { }
                    catch(Exception error){MessageBox.Show(this,error.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
                    finally{_modelRefresh.Dispose();_modelRefresh=null;refresh.Enabled=local==null || !local.Checked;choices.Enabled=true;if(_modelRefreshClose)Close();}
                };
            }
            if(local!=null){Action enabled=()=>{Fields["url"].Enabled=Fields["key"].Enabled=Fields["model"].Enabled=!local.Checked;};local.CheckedChanged+=(o,e)=>enabled();enabled();}
            if (id == "madlad")
            {
                Fields["model"].ReadOnly = true; Add("variant", "cpu / vulkan / cuda13", settings.Variant);
                Add("installed", ClassicSpeechSettings.L("Установка", "Installation"), ClassicNewTranslator.MadladReady(settings.Variant) ? ClassicSpeechSettings.L("Готово", "Ready") : ClassicSpeechSettings.L("Не установлено. Нажми «Скачать движок и модели» внизу. Загрузка модели — около 2 ГБ. После завершения нажми «Сохранить».", "Not installed. Click Download engine and models below (about 2 GB), then Save."), multiline: true);
                Fields["installed"].ReadOnly = true;
                Add("path", ClassicSpeechSettings.L("Файл модели", "Model file"), ClassicNewTranslator.MadladModel); Fields["path"].ReadOnly = true;
            }
            if (id == "lara") Add("accessId", "Lara access key ID", settings.AccessId);
            Add("context", ClassicSpeechSettings.L("Контекст: имена, термины", "Context: names, terms"), settings.Context, multiline: true);
            if (advanced && subtitle != null && subtitle.Paragraphs.Count > 0)
            {
                var snapshot = new Subtitle(subtitle);
                Add("contextLog", ClassicSpeechSettings.L("Журнал генерации контекста", "Context generation log"), "", multiline: true);
                Fields["contextLog"].ReadOnly = true;
                DownloadWith(async (cancel, progress) =>
                {
                    if (!string.IsNullOrWhiteSpace(Fields["context"].Text) && MessageBox.Show(this, ClassicSpeechSettings.L("Заменить текущий контекст черновиком от AI? Изменения сохранятся после нажатия «Сохранить».", "Replace the current context with an AI draft? Changes are kept only after Save."), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) throw new OperationCanceledException(cancel);
                    var api = new ClassicCompatibleAsrSettings { Url = Fields["url"].Text.Trim(), ApiKey = Fields["key"].Text.Trim(), Model = Fields["model"].Text.Trim(), TimeoutSeconds = settings.Api.TimeoutSeconds };
                    var lines = snapshot.Paragraphs.Select(p => new { Cue = p, Text = HtmlUtil.RemoveHtmlTags(p.Text, true).Replace(Environment.NewLine, " ").Replace('\n', ' ').Trim() }).Where(p => p.Text.Length > 0).Select(p => string.IsNullOrWhiteSpace(p.Cue.Actor) ? p.Text : "[" + p.Cue.Actor.Trim() + "] " + p.Text).ToList();
                    var language = LanguageAutoDetect.AutoDetectGoogleLanguage(snapshot);
                    var culture = System.Globalization.CultureInfo.GetCultures(System.Globalization.CultureTypes.NeutralCultures).FirstOrDefault(c => c.TwoLetterISOLanguageName == language); language = culture?.EnglishName ?? language;
                    using (var translator = new ClassicNewTranslator(id))
                    {
                        translator.Initialize(new ClassicTranslationSettings { Api = api, ContextSize = int.Parse(Fields["contextSize"].Text), UseLocalLlama = local?.Checked == true, RequestJson = Fields["requestJson"].Text });
                        Fields["contextLog"].Clear();
                        // Generation runs off the UI thread; only progress callbacks touch controls.
                        var generationLog = new Progress<string>(message => Fields["contextLog"].AppendText(message + Environment.NewLine));
                        var draft = await translator.GenerateContextAsync(lines, language, cancel, (part, total) => progress.Report(new SpeechProgress { Message = part == 0 ? ClassicSpeechSettings.L("Составление синопсиса…", "Writing synopsis…") : part + " / " + total }), message => ((IProgress<string>)generationLog).Report(message));
                        if (string.IsNullOrWhiteSpace(draft)) throw new InvalidOperationException(ClassicSpeechSettings.L("AI не вернул пригодный контекст.", "AI returned no usable reference context."));
                        cancel.ThrowIfCancellationRequested(); Fields["context"].Text = draft;
                    }
                }, ClassicSpeechSettings.L("Сгенерировать контекст с AI", "Generate context with AI"));
            }
            var breaks=AddCheck(ClassicSpeechSettings.L("Сохранять переносы строк","Keep line breaks"),settings.KeepLineBreaks);
            CheckBox wholeSubtitle = null;
            if(advanced)
            {
                Add("requestJson", ClassicSpeechSettings.L("Дополнительный JSON запроса", "Extra request body JSON"), settings.RequestJson, multiline: true);
                Add("contextSize", ClassicSpeechSettings.L("Контекст сервера (токены)", "Server context (tokens)"), settings.ContextSize.ToString());
                Add("batchSize",ClassicSpeechSettings.L("Реплик в запросе (1–32)","Cues per request (1–32)"),settings.BatchSize.ToString());
                Add("historyLines",ClassicSpeechSettings.L("Предыдущих реплик в контексте (0–100)","Previous context cues (0–100)"),settings.HistoryLines.ToString());
                Add("followingLines", ClassicSpeechSettings.L("Следующих реплик в контексте (0–50)", "Following context cues (0–50)"), settings.FollowingLines.ToString());
                Add("maxContextCharacters", ClassicSpeechSettings.L("Лимит символов контекста (0 — автоматически)", "Context character limit (0 for auto)"), settings.MaxContextCharacters.ToString());
                wholeSubtitle = AddCheck(ClassicSpeechSettings.L("Использовать все субтитры как контекст", "Use the whole subtitle as context"), settings.WholeSubtitleAsContext);
                wholeSubtitle.CheckedChanged += (_, _) => Fields["historyLines"].Enabled = Fields["followingLines"].Enabled = !wholeSubtitle.Checked;
                Fields["historyLines"].Enabled = Fields["followingLines"].Enabled = !wholeSubtitle.Checked;
            }
            if(id!="madlad" && id!="lara")
            {
                Add("prompt",ClassicSpeechSettings.L("Инструкция ({0} → {1})","Prompt ({0} → {1})"),settings.Prompt,multiline:true);
                Add("glossary",ClassicSpeechSettings.L("Термины: исходник = перевод","Glossary: source = target"),settings.Glossary,multiline:true);
                AddGlossaryTransfer(source?.TwoLetterIsoLanguageName, target?.TwoLetterIsoLanguageName);
                Add("formality", "default / formal / informal",settings.Formality);
            }
            SaveWith(() => {
                if (id != "madlad") { settings.Api.Url = Fields["url"].Text.Trim(); settings.Api.ApiKey = Fields["key"].Text.Trim(); }
                if (id != "lara") settings.Api.Model = Fields["model"].Text.Trim();
                if (id == "lara") settings.AccessId = Fields["accessId"].Text.Trim();
                settings.Context = Fields["context"].Text;
                settings.KeepLineBreaks=breaks.Checked;if(local!=null)settings.UseLocalLlama=local.Checked;
                if(Fields.ContainsKey("batchSize")){settings.BatchSize=int.Parse(Fields["batchSize"].Text);settings.HistoryLines=int.Parse(Fields["historyLines"].Text);if(settings.BatchSize<1 || settings.BatchSize>32 || settings.HistoryLines<0 || settings.HistoryLines>100)throw new ArgumentException("Use 1–32 cues per request and 0–100 history cues.");}
                if (wholeSubtitle != null)
                {
                    if (!wholeSubtitle.Checked) settings.FollowingLines = int.Parse(Fields["followingLines"].Text);
                    settings.MaxContextCharacters = int.Parse(Fields["maxContextCharacters"].Text);
                    settings.WholeSubtitleAsContext = wholeSubtitle.Checked;
                }
                if(Fields.ContainsKey("prompt")){settings.Prompt=Fields["prompt"].Text;settings.Glossary=Fields["glossary"].Text;settings.Formality=Fields["formality"].Text.Trim();if(!new[]{"default","formal","informal"}.Contains(settings.Formality))throw new ArgumentException("Select default, formal or informal.");}
                if (id == "madlad") settings.Variant = Fields["variant"].Text.Trim();
                if (id == "madlad" && !new[] { "cpu", "cpu-legacy", "vulkan", "cuda", "cuda13" }.Contains(settings.Variant)) throw new ArgumentException("Select cpu, vulkan or cuda13.");
                if (Fields.ContainsKey("requestJson")) { settings.RequestJson = Fields["requestJson"].Text; settings.ContextSize = int.Parse(Fields["contextSize"].Text); }
                settings.Save(id);
                Configuration.Settings.Tools.AutoTranslateKeepMusicLines=keepMusic.Checked;
            });
            if (id == "madlad") DownloadWith(async (cancel, progress) => {
                var variant = Fields["variant"].Text.Trim();
                if (!new[] { "cpu", "cpu-legacy", "vulkan", "cuda", "cuda13" }.Contains(variant)) throw new ArgumentException("Select cpu, vulkan or cuda13.");
                await ClassicNewTranslator.EnsureMadladAsync(variant, cancel, progress);
                Fields["installed"].Text = ClassicSpeechSettings.L("Готово. Нажми «Сохранить».", "Ready. Click Save.");
            });
        }

        private void AddGlossaryTransfer(string sourceLanguage, string targetLanguage)
        {
            var import = new Button { Name = "classicImportGlossary", Text = ClassicSpeechSettings.L("Импорт глоссария…", "Import glossary…"), AutoSize = true };
            var export = new Button { Name = "classicExportGlossary", Text = ClassicSpeechSettings.L("Экспорт глоссария…", "Export glossary…"), AutoSize = true };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            buttons.Controls.AddRange(new Control[] { import, export });
            var row = _table.RowCount++;
            _table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _table.Controls.Add(buttons, 1, row);
            var glossary = Fields["glossary"];

            import.Click += (_, _) =>
            {
                using var dialog = new OpenFileDialog
                {
                    Filter = ClassicSpeechSettings.L("Файлы глоссария", "Glossary files") + " (*.tsv;*.csv;*.txt;*.tbx)|*.tsv;*.csv;*.txt;*.tbx",
                };
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var imported = ClassicGlossaryFile.Read(dialog.FileName, sourceLanguage, targetLanguage);
                    if (imported.Count == 0)
                    {
                        MessageBox.Show(this, ClassicSpeechSettings.L("В файле нет пар терминов.", "No term pairs were found."), Text);
                        return;
                    }
                    if (!string.IsNullOrWhiteSpace(glossary.Text))
                    {
                        var answer = MessageBox.Show(this, ClassicSpeechSettings.L("Заменить текущий глоссарий?\n«Нет» — объединить, обновив совпавшие термины.",
                                "Replace the current glossary?\nChoose No to merge and update matching terms."),
                            Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                        if (answer == DialogResult.Cancel) return;
                        if (answer == DialogResult.No)
                        {
                            // Keep comments or unstructured notes in the existing editor content.
                            var current = ClassicGlossaryFile.ReadEditorText(glossary.Text, out var notes);
                            glossary.Text = string.Join(Environment.NewLine, notes.Concat(new[]
                            {
                                ClassicGlossaryFile.ToGlossaryText(ClassicGlossaryFile.Merge(current, imported)),
                            }));
                            return;
                        }
                    }
                    glossary.Text = ClassicGlossaryFile.ToGlossaryText(imported);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            export.Click += (_, _) =>
            {
                var terms = ClassicGlossaryFile.Parse(glossary.Text, ClassicGlossaryFile.Format.Text);
                if (terms.Count == 0)
                {
                    MessageBox.Show(this, ClassicSpeechSettings.L("Нет пар терминов для экспорта.", "There are no term pairs to export."), Text);
                    return;
                }
                using var dialog = new SaveFileDialog
                {
                    FileName = "glossary",
                    Filter = "TSV (*.tsv)|*.tsv|CSV (*.csv)|*.csv|" + ClassicSpeechSettings.L("Текст", "Text") + " (*.txt)|*.txt|TBX (*.tbx)|*.tbx",
                    AddExtension = true,
                };
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var format = ClassicGlossaryFile.GetFormat(dialog.FileName) ?? ClassicGlossaryFile.Extensions[dialog.FilterIndex - 1].Format;
                    ClassicGlossaryFile.Write(dialog.FileName, terms, format, sourceLanguage, targetLanguage);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
        }
    }
}
