using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms.AudioToText
{
    public sealed class ClassicSpeechSettings : Form
    {
        internal static string L(string ru, string en) => ClassicLocalization.Text(ru, en);
        public ClassicSpeechSettings(SpeechEngine engine, ClassicSpeechOptions options, bool allowSingleWords = true)
        {
            Text = L("Параметры распознавания речи", "Speech-to-text settings");
            var manageRuntime = engine.Family == "whisperx" || engine.Family == "qwen";
            var runtimeHeight = manageRuntime ? 86 : 0;
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(680, 530 + runtimeHeight);
            ClientSize = new Size(700, 500 + runtimeHeight);
            UiUtil.PreInitialize(this);
            var label = new Label { Text = L("Режим вычислений", "Compute backend"), AutoSize = true, Left = 15, Top = 20 };
            var variant = new ComboBox { Left = 230, Top = 16, Width = 250, DropDownStyle = ComboBoxStyle.DropDownList };
            var variants = engine.Family == "crisp" ? new[] { "cpu", "cpu-legacy", "vulkan", "cuda", "cuda13" } :
                engine.Family == "qwen" ? new[] { "cpu", "vulkan" } : engine.Family == "cpp" ? new[] { "vulkan" } : new[] { "cpu" };
            variant.Items.AddRange(variants); variant.SelectedItem = variants.Contains(options.Variant) ? options.Variant : variants[0];
            var alignerLabel = new Label { Text = L("Выравнивание таймингов", "Forced aligner"), AutoSize = true, Left = 15, Top = 55 };
            var aligner = new ComboBox { Name = "comboForcedAligner", Left = 230, Top = 51, Width = 410, DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            var alignerModels = engine.Family == "crisp" && engine.Backend != "jais-asr"
                ? ClassicSpeechExtras.RankedAligners(options.Language).Where(a => ClassicSpeechExtras.SupportsAligner(a, options.Language)).Select(a => a.Model)
                : engine.Models.Where(m => m.Aligner);
            aligner.Items.Add(engine.Backend == "jais-asr"
                ? L("По участкам речи (VAD)", "From speech segments (VAD)")
                : L("Встроенное (native timings)", "Built-in (native timings)"));
            foreach (var model in alignerModels) aligner.Items.Add(model);
            aligner.SelectedIndex = 0;
            for (var i = 1; i < aligner.Items.Count; i++) if (((SpeechModel)aligner.Items[i]).Name == options.Aligner) aligner.SelectedIndex = i;
            if (!engine.NativeTimings && aligner.Items.Count > 1 && aligner.SelectedIndex == 0) aligner.SelectedIndex = 1;
            aligner.Enabled = engine.Family == "qwen" || engine.Family == "crisp" && engine.Backend != "jais-asr";
            var requiresVad = ClassicSpeechExtras.RequiresVad(engine);
            var vad = new CheckBox { Name = "checkUseVad", Text = L("VAD — обнаружение участков речи", "VAD — voice activity detection"), Checked = ClassicSpeechExtras.VadEnabled(engine, options), Left = 15, Top = 90, AutoSize = true, Enabled = engine.Family == "crisp" };
            vad.Visible = engine.Family != "whisperx";
            if (ClassicSpeechExtras.NeedsVad(engine)) {vad.Checked = true; vad.Enabled = false;}
            var vadModel = new ComboBox {Name = "comboVadModel", Left = 420, Top = 86, Width = 220, DropDownStyle = ComboBoxStyle.DropDownList, Visible = engine.Family != "whisperx", Enabled = engine.Family == "crisp" && engine.Backend != "index-echo"};
            vadModel.Items.AddRange(ClassicSpeechExtras.VadNames); var vadChoice = engine.Backend == "index-echo" ? "silero" : options.Vad; vadModel.SelectedIndex = Math.Max(0, Array.IndexOf(ClassicSpeechExtras.VadChoices, vadChoice));
            var isolate = new CheckBox {Name = "checkIsolateSpeech", Text = L("Выделить речь перед распознаванием (Mel-Band RoFormer)", "Isolate speech before recognition (Mel-Band RoFormer)"), Checked = options.IsolateSpeech, Left = 15, Top = 150, AutoSize = true, Enabled = engine.Family == "crisp"};
            var speakers = new CheckBox {Name = "checkDetectSpeakers", Text = L("Определить говорящих (Sortformer)", "Detect speakers (Sortformer)"), Checked = options.DetectSpeakers, Left = 15, Top = 180, AutoSize = true, Enabled = ClassicSpeechExtras.CanDiarize(engine)};
            var alignWords = new CheckBox { Text = L("WhisperX: уточнять тайминги по словам (нужна модель выравнивания)", "WhisperX: align word timings (requires an alignment model)"), Checked = options.WhisperXAlignWords,
                Left = 15, Top = 90, AutoSize = true, Visible = engine.Family == "whisperx" };
            var retry = new CheckBox { Name = "checkRetryWithoutVad", Text = L("Повторить без VAD, если результат пустой", "Retry without VAD when the result is empty"), Checked = !requiresVad && options.RetryWithoutVad, Left = 15, Top = 120, AutoSize = true, Enabled = engine.Family == "crisp" && !requiresVad };
            var sounds = new CheckBox { Text = L("Удалять строки, содержащие только звуки/музыку", "Remove sound/music-only lines"), Checked = options.RemoveNonSpeech, Left = 15, Top = 210, AutoSize = true };
            var repeats = new CheckBox { Text = L("Удалять подряд повторяющиеся строки", "Remove consecutive repeated lines"), Checked = options.RemoveRepeats, Left = 15, Top = 240, AutoSize = true };
            var wordModes = ClassicSpeechRunner.SupportsWordModes(engine);
            var highlight = new CheckBox { Name="checkHighlightWords", Text=L("Подчёркивать произносимое слово", "Underline the active word"), Checked=options.HighlightWords && !options.SingleWords,
                Left=15,Top=270,AutoSize=true,Enabled=wordModes };
            var singleWords = new CheckBox { Name = "checkSingleWords", Text = L("По одному слову в строке", "One word per subtitle"), Checked = options.SingleWords,
                Left = 335, Top = 270, AutoSize = true, Visible = wordModes && allowSingleWords };
            highlight.CheckedChanged += (_, _) => { if (highlight.Checked) singleWords.Checked = false; };
            singleWords.CheckedChanged += (_, _) => { if (singleWords.Checked) highlight.Checked = false; };
            var argumentsLabel = new Label { Text = L("Дополнительные параметры этого движка", "Extra arguments for this engine"), Left = 15, Top = 305 + runtimeHeight, AutoSize = true };
            var arguments = new TextBox { Left = 15, Top = 330 + runtimeHeight, Width = 660, Height = 85, Multiline = true, ScrollBars = ScrollBars.Vertical,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                Text = options.ExtraArguments.TryGetValue(engine.Name, out var extra) ? extra : "" };
            TextBox customModel=null;
            if(engine.Family=="qwen")
            {
                customModel=new TextBox{Left=230,Top=87,Width=300,ReadOnly=true,Text=options.CustomQwenModel};
                var pick=new Button{Left=536,Top=85,Width=52,Text="GGUF…"};var clear=new Button{Left=592,Top=85,Width=48,Text="×"};
                pick.Click+=(sender,args)=>{using(var file=new OpenFileDialog{Filter="Qwen3 ASR GGUF|*.gguf"})if(file.ShowDialog(this)==DialogResult.OK){try{var reason=Qwen3AsrCppModelValidator.GetIncompatibilityReason(file.FileName);if(reason!=null)throw new System.IO.InvalidDataException(reason);customModel.Text=file.FileName;}catch(System.IO.IOException error){MessageBox.Show(this,error.Message,Text);}}};
                clear.Click+=(sender,args)=>customModel.Text="";
                Controls.AddRange(new Control[]{new Label{Text=L("Свой GGUF (без копии)","Custom GGUF (no copy)"),Left=15,Top=91,AutoSize=true},customModel,pick,clear});
            }
            var gpuHint = new Label { Name="labelGpuRecommendation", Left=15,Top=422 + runtimeHeight,Width=660,Height=23,AutoEllipsis=true,Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom };
            var gpuDetails = new Button { Name="buttonGpuRecommendation", Left=490,Top=14,Width=150,Text=L("Видеокарты…","GPU details…") };
            var gpuTooltip = new ToolTip();
            string hint = "";
            async System.Threading.Tasks.Task UpdateGpuHint()
            {
                var capability = await GpuCapabilityHelper.DetectWithCudaAsync();
                if (IsDisposed) return;
                var offered = variants.Select(v => v=="cuda13" ? GpuBuild.Cuda13 : v=="cuda" ? GpuBuild.Cuda12 : v=="vulkan" ? GpuBuild.Vulkan : GpuBuild.Cpu).Distinct().ToArray();
                var recommended = GpuBuildHint.Recommend(capability,offered);
                hint = GpuBuildHint.GetHintText(capability,recommended,offered);
                gpuHint.Text = hint.Replace(Environment.NewLine," · ");
                gpuTooltip.SetToolTip(gpuHint,hint);
            }
            Shown += async (sender,args) => await UpdateGpuHint();
            gpuDetails.Click += async (sender,args) => { await UpdateGpuHint(); if(!IsDisposed)MessageBox.Show(this,hint,Text,MessageBoxButtons.OK,MessageBoxIcon.Information); };
            FormClosed += (sender,args) => gpuTooltip.Dispose();
            Controls.AddRange(new Control[] {gpuHint,gpuDetails});
            var ok = new Button { Text = "OK", Width = 110, Left = 440, Top = 450 + runtimeHeight, Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
            var cancel = new Button { Text = L("Отмена", "Cancel"), Width = 110, Left = 565, Top = 450 + runtimeHeight, Anchor = AnchorStyles.Bottom | AnchorStyles.Right, DialogResult = DialogResult.Cancel };
            if (manageRuntime)
            {
                AddRuntimeSettings(engine, variant, ok);
            }
            ok.Click += (s, e) =>
            {
                if(customModel!=null)options.CustomQwenModel=customModel.Text;
                options.Variant = (string)variant.SelectedItem;
                if (engine.Backend != "jais-asr") options.Aligner = aligner.SelectedItem is SpeechModel selected ? selected.Name : "";
                if (!requiresVad)
                {
                    options.UseVad = vad.Checked; options.VadEnabledByEngine[engine.Family + ":" + engine.Backend] = vad.Checked; options.RetryWithoutVad = retry.Checked;
                }
                options.Vad = ClassicSpeechExtras.VadChoices[vadModel.SelectedIndex]; options.IsolateSpeech = isolate.Checked; options.DetectSpeakers = speakers.Checked;
                options.WhisperXAlignWords = alignWords.Checked;
                if (wordModes)
                {
                    options.HighlightWords = highlight.Checked;
                    if (allowSingleWords || highlight.Checked) options.SingleWords = singleWords.Checked;
                }
                options.RemoveNonSpeech = sounds.Checked; options.RemoveRepeats = repeats.Checked;
                options.ExtraArguments[engine.Name] = arguments.Text.Trim();
                options.Save(); DialogResult = DialogResult.OK;
            };
            Controls.AddRange(new Control[] { label, variant, alignerLabel, aligner, vad, vadModel, alignWords, retry, isolate, speakers, sounds, repeats, highlight, singleWords, argumentsLabel, arguments, ok, cancel });
            AcceptButton = ok; CancelButton = cancel; UiUtil.FixFonts(this);
        }

        private void AddRuntimeSettings(SpeechEngine engine, ComboBox variant, Button ok)
        {
            var group = new GroupBox
            {
                Name = "classicSpeechRuntime", Text = L("Установка движка", "Engine installation"),
                Left = 15, Top = 302, Width = 660, Height = 78,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };
            var status = new Label
            {
                Name = "classicSpeechInstalledVersion", Left = 12, Top = 21, Width = 632, Height = 18, AutoEllipsis = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };
            var download = new Button { Name = "classicSpeechDownloadRuntime", Left = 12, Top = 43, Width = 200 };
            var folder = new Button { Name = "classicSpeechOpenRuntimeFolder", Text = L("Открыть папку", "Open folder"), Left = 218, Top = 43, Width = 135 };
            var requiredVersion = ClassicSpeechCatalog.PinnedVersion(engine);
            CancellationTokenSource pending = null;
            var closeRequested = false;
            string installedExecutable = null;

            void RefreshRuntime()
            {
                var build = (string)variant.SelectedItem;
                var executable = ClassicSpeechCatalog.Executable(engine, build);
                var ready = File.Exists(executable);
                installedExecutable = ready ? executable : null;
                var versionsFolder = Path.GetDirectoryName(Path.GetDirectoryName(ClassicSpeechCatalog.EngineDirectory(engine, build)));
                if (!ready && Directory.Exists(versionsFolder))
                {
                    installedExecutable = Directory.EnumerateDirectories(versionsFolder)
                        .Where(directory => Path.GetFileName(directory) != requiredVersion)
                        .Select(directory => ClassicSpeechCatalog.ExecutableInDirectory(engine, Path.Combine(directory, build)))
                        .FirstOrDefault(File.Exists);
                }

                status.Text = ready
                    ? string.Format(L("{0} · версия {1} установлена", "{0} · version {1} installed"), build, requiredVersion)
                    : string.Format(L("{0} · требуется версия {1}", "{0} · version {1} required"), build, requiredVersion);
                if (!ready && installedExecutable != null)
                {
                    status.Text += L(" · найдена предыдущая версия", " · an older version is installed");
                }

                download.Text = !ready && installedExecutable != null
                    ? L("Обновить движок…", "Update engine…")
                    : L("Скачать движок…", "Download engine…");
                download.Enabled = !ready;
                folder.Enabled = installedExecutable != null;
            }

            variant.SelectedIndexChanged += (sender, args) => RefreshRuntime();
            folder.Click += (sender, args) => UiUtil.OpenFolder(Path.GetDirectoryName(installedExecutable));
            download.Click += async (sender, args) =>
            {
                if (pending != null)
                {
                    pending.Cancel();
                    download.Enabled = false;
                    return;
                }

                var build = (string)variant.SelectedItem;
                var operation = new CancellationTokenSource();
                pending = operation;
                ok.Enabled = variant.Enabled = folder.Enabled = false;
                status.Text = L("Подготовка загрузки…", "Preparing download…");
                download.Text = L("Отменить загрузку", "Cancel download");
                var progress = new Progress<SpeechProgress>(value =>
                {
                    if (pending == operation)
                    {
                        status.Text = value.Percent < 0 ? value.Message : $"{value.Message} · {value.Percent}%";
                    }
                });
                try
                {
                    await ClassicSpeechDownload.EnsureRuntimeAsync(engine, build, operation.Token, progress);
                }
                catch (OperationCanceledException) when (operation.IsCancellationRequested)
                {
                }
                catch (Exception error) when (error is IOException || error is HttpRequestException || error is UnauthorizedAccessException ||
                                              error is OperationCanceledException || error is SevenZipExtractor.SevenZipException)
                {
                    MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    pending = null;
                    operation.Dispose();
                    if (closeRequested)
                    {
                        DialogResult = DialogResult.Cancel;
                        Close();
                    }
                    else
                    {
                        ok.Enabled = variant.Enabled = true;
                        RefreshRuntime();
                    }
                }
            };
            FormClosing += (sender, args) =>
            {
                if (pending != null)
                {
                    args.Cancel = true;
                    closeRequested = true;
                    pending.Cancel();
                }
            };
            group.Controls.AddRange(new Control[] { status, download, folder });
            Controls.Add(group);
            RefreshRuntime();
        }
    }

    public sealed class ClassicSpeechQualityForm : Form
    {
        private ReportExportData _report;

        public ClassicSpeechQualityForm(SpeechToTextQualityReport report)
        {
            Text = ClassicSpeechSettings.L("Качество распознавания речи", "Transcription quality");
            StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(850, 460); MinimumSize = new Size(680, 330);
            UiUtil.PreInitialize(this);
            var summary = new Label { Left = 12, Top = 12, Width = 820, Height = 42, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Text = ClassicSpeechSettings.L("Всего строк: ", "Total lines: ") + report.TotalLines + Environment.NewLine + report.ToLogString() };
            var grid = new DataGridView { Left = 12, Top = 60, Width = 826, Height = 340, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
            grid.Columns.Add("number", "#"); grid.Columns[0].Width = 45;
            grid.Columns.Add("time", ClassicSpeechSettings.L("Начало", "Start")); grid.Columns[1].Width = 100;
            string L(string ru, string en) => ClassicSpeechSettings.L(ru, en);
            grid.Columns.Add("end", L("Конец", "End")); grid.Columns[2].Width = 100;
            grid.Columns.Add("issue", L("Проверка", "Issue")); grid.Columns[3].Width = 155;
            grid.Columns.Add("detail", L("Подробности", "Details")); grid.Columns[4].Width = 105;
            grid.Columns.Add("text", L("Текст", "Text")); grid.Columns[5].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            var filter = new ComboBox { Name = "qualityFilter", DropDownStyle = ComboBoxStyle.DropDownList, Left = 335, Top = 423, Width = 180, Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            var copy = new Button { Left = 180, Top = 423, Width = 147, Text = L("Копировать", "Copy"), Anchor = filter.Anchor };
            var export = new Button { Text = L("Сохранить отчёт…", "Export report…"), Left = 12, Top = 423, Width = 160, Anchor = filter.Anchor };
            var rows = report.Removed.Select(i => MakeRow(i, true)).Concat(report.Issues.Select(i => MakeRow(i, false))).ToList();
            var groups = rows.GroupBy(row => row.ChipId).Select(group => new ReportExportChip
            {
                Id = group.Key, Count = group.Count(), Color = group.First().Color,
                Label = group.Key == "removed" ? L("Удалены", "Removed") : group.First().Category
            }).ToArray();
            filter.Items.Add(L("Все", "All") + $" ({rows.Count})");
            foreach (var group in groups) filter.Items.Add($"{group.Label} ({group.Count})");
            filter.SelectedIndexChanged += (_, _) =>
            {
                var id = filter.SelectedIndex == 0 ? null : groups[filter.SelectedIndex - 1].Id;
                var visible = rows.Where(row => id == null || row.ChipId == id).ToArray();
                _report = new ReportExportData
                {
                    Title = Text, Summary = summary.Text, CategoryHeader = grid.Columns[3].HeaderText,
                    DetailHeader = grid.Columns[4].HeaderText, AllLabel = L("Все", "All"), AllColor = "#2276bc",
                    Rows = visible, Chips = groups.Where(g => id == null || g.Id == id).ToArray()
                };
                grid.Rows.Clear();
                foreach (var row in visible) grid.Rows.Add(row.Number, row.Show, row.Hide, row.Category, row.Detail, row.Text);
                export.Enabled = copy.Enabled = visible.Length > 0;
            };
            filter.SelectedIndex = 0;
            copy.Click += (_, _) => Clipboard.SetText(ReportExport.ToTabSeparated(_report));
            export.Click += (_, _) =>
            {
                using var save = new SaveFileDialog { Filter = "Text|*.txt|Excel|*.xlsx|HTML|*.html", FileName = "transcription-quality", AddExtension = true };
                if (save.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    switch (Path.GetExtension(save.FileName).ToLowerInvariant())
                    {
                        case ".xlsx": File.WriteAllBytes(save.FileName, ReportExport.ToXlsx(_report)); break;
                        case ".html": File.WriteAllText(save.FileName, ReportExport.ToHtml(_report)); break;
                        default: File.WriteAllText(save.FileName, ReportExport.ToPlainText(_report)); break;
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            Controls.AddRange(new Control[] { filter, copy });

            ReportExportRow MakeRow(SpeechToTextQualityIssue issue, bool removed)
            {
                var label = issue.Type switch
                {
                    SpeechToTextQualityIssueType.TooShort => L("Слишком короткая", "Too short"),
                    SpeechToTextQualityIssueType.TooLong => L("Слишком длинная", "Too long"),
                    SpeechToTextQualityIssueType.Overlap => L("Перекрытие", "Overlap"),
                    SpeechToTextQualityIssueType.NonSpeech => L("Без речи", "Non-speech"),
                    _ => L("Повтор", "Repeated")
                };
                return new ReportExportRow
                {
                    Number = issue.Number, Show = issue.StartTime.ToDisplayString(), Hide = issue.EndTime.ToDisplayString(),
                    Text = issue.Text, Detail = issue.Detail, Category = removed ? L("Удалено — ", "Removed — ") + label : label,
                    ChipId = removed ? "removed" : issue.Type.ToString(), Color = removed ? "#697586" : "#b55316"
                };
            }

            var close = new Button { Text = ClassicSpeechSettings.L("Продолжить", "Continue"), Left = 718, Top = 423, Width = 120, Anchor = AnchorStyles.Bottom | AnchorStyles.Right, DialogResult = DialogResult.OK };
            Controls.AddRange(new Control[] { summary, grid, export, close }); AcceptButton = close; UiUtil.FixFonts(this);
        }
    }
}
