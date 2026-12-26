using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Translate;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic.CommandLineConvert;
using Nikse.SubtitleEdit.Forms.Translate;
using Nikse.SubtitleEdit.Forms.AudioToText;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class BatchConvert
    {
        private Button _classicBatchTranslateSettings;
        private CheckBox _classicBatchBilingual;
        private ClassicBatchBilingualOptions _classicBatchBilingualOptions;
        private bool BilingualBatchActive => _classicBatchBilingual.Checked && IsActionEnabled(CommandLineConverter.BatchAction.AutoTranslate);
        private void InitializeClassicBatchTranslation()
        {
            _classicBatchTranslateSettings=new Button{Name="classicBatchTranslateSettings",Text=ClassicSpeechSettings.L("Настройки перевода…","Translation settings…"),Height=Math.Max(25,Font.Height+8),Visible=false,Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom};
            _classicBatchTranslateSettings.SetBounds(11,groupBoxAutoTranslate.ClientSize.Height-_classicBatchTranslateSettings.Height-4,groupBoxAutoTranslate.ClientSize.Width-22,_classicBatchTranslateSettings.Height);
            groupBoxAutoTranslate.Controls.Add(_classicBatchTranslateSettings);
            _classicBatchTranslateSettings.Click += (s, e) =>
            {
                var engine = GetCurrentEngine();
                if (engine is ClassicNewTranslator translator)
                {
                    using var form = new ClassicTranslationForm(translator.Id, null,
                        comboBoxSource.SelectedItem as TranslationPair, _batch53Target ?? comboBoxTarget.SelectedItem as TranslationPair);
                    form.ShowDialog(this);
                }
                else { using (var form = new AutoTranslateSettings(engine.GetType(), engine.Name)) form.ShowDialog(this); }
                SetAutoTranslatorEngine();
            };
            _classicBatchBilingualOptions = ClassicBatchBilingualOptions.Load();
            var top = _classicBatchTranslateSettings.Bottom + 8;
            _classicBatchBilingual = new CheckBox { Name = "classicBatchBilingual", Text = ClassicSpeechSettings.L("Оригинал и перевод в одном файле", "Original and translation in one file"), Checked = _classicBatchBilingualOptions.Enabled, AutoSize = true, MaximumSize = new Size(groupBoxAutoTranslate.ClientSize.Width - 22, 0) };
            _classicBatchBilingual.SetBounds(11, top, groupBoxAutoTranslate.ClientSize.Width - 22, 36);
            var styles = new Button { Name = "classicBatchBilingualStyles", Text = ClassicSpeechSettings.L("Стили оригинала и перевода…", "Original / translation styles…"), Height = 25, Width = groupBoxAutoTranslate.ClientSize.Width - 22, Left = 11, Top = top + 34, Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };
            styles.Click += (s, e) => { using (var form = new ClassicBatchBilingualForm(_classicBatchBilingualOptions)) if (form.ShowDialog(this) == DialogResult.OK) _classicBatchBilingualOptions = form.Options; };
            _classicBatchBilingual.CheckedChanged += (s, e) => { styles.Enabled = _classicBatchBilingual.Checked; _classicBatchBilingualOptions.Enabled = _classicBatchBilingual.Checked; };
            styles.Enabled = _classicBatchBilingual.Checked; groupBoxAutoTranslate.Controls.Add(_classicBatchBilingual); groupBoxAutoTranslate.Controls.Add(styles);
            // The action list determines the group's height. Keep the full settings page scrollable
            // instead of pulling bottom-anchored buttons over the bilingual checkbox.
            var display = groupBoxAutoTranslate.DisplayRectangle;
            var controls = groupBoxAutoTranslate.Controls.Cast<Control>().ToArray();
            var scroll = new Panel { Name = "classicBatchTranslationScroll", Dock = DockStyle.Fill, AutoScroll = true };
            var content = new Panel { Name = "classicBatchTranslationContent", Dock = DockStyle.Top, Width = display.Width, Height = styles.Bottom + 8 - display.Top };
            foreach (var control in controls)
            {
                var location = new Point(control.Left - display.Left, control.Top - display.Top);
                control.Anchor = (control.Anchor & ~AnchorStyles.Bottom) | AnchorStyles.Top;
                content.Controls.Add(control); control.Location = location;
            }
            scroll.Controls.Add(content); groupBoxAutoTranslate.Controls.Add(scroll);
            void ResizeTranslationPage(object sender, EventArgs e)
            {
                var width = Math.Max(80, content.ClientSize.Width - _classicBatchBilingual.Left - 8);
                _classicBatchBilingual.MaximumSize = new Size(width, 0);
                styles.SetBounds(_classicBatchBilingual.Left, _classicBatchBilingual.Bottom + 6, width, styles.Height);
                content.Height = styles.Bottom + 8;
            }
            content.Resize += ResizeTranslationPage;
            ResizeTranslationPage(null, EventArgs.Empty);
            FormClosed+=(s,e)=>{foreach(var engine in _autoTranslatorEngines.OfType<IDisposable>())engine.Dispose();};
        }
        private bool PrepareClassicBatchTranslation()
        {
            try
            {
                _classicBatchBilingualOptions.Enabled = _classicBatchBilingual.Checked; _classicBatchBilingualOptions.Save();
                if (BilingualBatchActive && !(GetCurrentSubtitleFormat() is AdvancedSubStationAlpha))
                {
                    var text = ClassicSpeechSettings.L("Для двух независимых стилей нужен формат Advanced Sub Station Alpha (.ass). Переключить формат вывода?", "Two independent styles require Advanced Sub Station Alpha (.ass). Switch the output format?");
                    if (MessageBox.Show(this, text, Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return false;
                    comboBoxSubtitleFormats.SelectedItem = AdvancedSubStationAlpha.NameOfFormat;
                }
                if(!(GetCurrentEngine() is ClassicNewTranslator translator))return true;
                var settings=ClassicTranslationSettings.Load(translator.Id);
                if((translator.Id=="llama" || translator.Id=="llama-advanced") && settings.UseLocalLlama && !ClassicLlamaServer.Installed(ClassicLlamaSettings.Load()))
                {using(var form=new ClassicLlamaForm())form.ShowDialog(this);if(!ClassicLlamaServer.Installed(ClassicLlamaSettings.Load()))return false;}
                if(translator.Id=="madlad" && !ClassicNewTranslator.MadladReady(settings.Variant))
                {using(var form=new ClassicTranslationForm(translator.Id))form.ShowDialog(this);if(!ClassicNewTranslator.MadladReady(ClassicTranslationSettings.Load(translator.Id).Variant))return false;}
                return true;
            }
            catch(Exception error){MessageBox.Show(this,error.Message,Text);return false;}
        }
        private Subtitle RunClassicBatchTranslation(Subtitle source,ClassicNewTranslator translator,string sourceLanguage,string targetLanguage)
        {
            var cancel=_cancellationTokenSource?.Token??CancellationToken.None;
            // Initialize per file: translation context from another queued file must not leak in.
            translator.Initialize();
            var task=Task.Run(async()=>
            {
                var tools = Configuration.Settings.Tools;
                using var retryPolicy = Nikse.SubtitleEdit.Core.Http.ClassicHttpRetry.Configure(
                    tools.AutoTranslateRetryCount, tools.AutoTranslateRetryDelaySeconds);
                var result=new Subtitle(source);
                for(var at=0;at<source.Paragraphs.Count;)
                {
                    cancel.ThrowIfCancellationRequested();
                    if(Nikse.SubtitleEdit.Core.Translate.TranslationMusic.IsKeptUntranslated(source.Paragraphs[at].Text)){at++;continue;}
                    if(translator.IsAdvanced)
                    {
                        var count = TranslationBatchBoundary.ChooseCount(source.Paragraphs, at, translator.AdvancedBatchSize);
                        var output = await translator.TranslateDocumentBatchAsync(source, result, Enumerable.Range(at, count).ToArray(),
                            sourceLanguage, targetLanguage, cancel).ConfigureAwait(false);
                        cancel.ThrowIfCancellationRequested();
                        for(var i=0;i<count;i++)result.Paragraphs[at+i].Text=output[i];
                        at+=count;
                    }
                    else
                    {
                        var formatting=new Formatting();var input=formatting.SetTagsAndReturnTrimmed(source.Paragraphs[at].Text,sourceLanguage);
                        var output=await translator.Translate(input,sourceLanguage,targetLanguage,cancel).ConfigureAwait(false);
                        cancel.ThrowIfCancellationRequested();
                        var restored=formatting.ReAddFormatting(output.Replace("<br />",Environment.NewLine).Replace("<br/>",Environment.NewLine));
                        var original = source.Paragraphs[at].Text;
                        result.Paragraphs[at++].Text = translator.KeepLineBreaks
                            ? TranslationLineBreaks.PreserveDialogue(original, restored)
                            : TranslationLineBreaks.BreakTranslation(original, restored, TranslationLineBreaks.LanguageCode(targetLanguage));
                    }
                }
                return result;
            },cancel);
            // The classic conversion loop is synchronous; pump while its owned task runs so
            // Cancel can reach the request. Inputs remain disabled by the existing job state.
            while(!task.IsCompleted){Application.DoEvents();Thread.Sleep(15);}
            return task.GetAwaiter().GetResult(); // Never return a partial file on error/cancel.
        }
    }
}
