using System;
using System.Drawing;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.ClassicTiming;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class ClassicImproveTimeCodes : Form
    {
        private readonly Subtitle _source;
        private readonly int[] _indices;
        private readonly string _video;
        private readonly double _seconds,_fps;
        private readonly int _audioTrack;
        private readonly IReadOnlyList<double> _shotChanges;
        private readonly DataGridView _grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false};
        private readonly ComboBox _compute=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=100};
        private readonly ComboBox _model=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=210};
        private readonly ComboBox _language=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=105};
        private readonly CheckBox _isolateSpeech = new CheckBox { AutoSize = true, Name = "classicTimingIsolateSpeech" };
        private readonly ComboBox _isolationModel = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 235, Name = "classicTimingIsolationModel" };
        private readonly NumericUpDown _shift=new NumericUpDown{Minimum=0.1m,Maximum=10,DecimalPlaces=2,Value=0.5m,Increment=0.1m,Width=65};
        private readonly CheckBox _check=new CheckBox{AutoSize=true,Checked=true},_starts=new CheckBox{AutoSize=true,Checked=true},_ends=new CheckBox{AutoSize=true,Checked=true},_snap=new CheckBox{AutoSize=true};
        private readonly CheckBox _refine=new CheckBox{AutoSize=true,Checked=true},_shotSnap=new CheckBox{AutoSize=true,Checked=true};
        private readonly Label _status=new Label{Dock=DockStyle.Fill,AutoEllipsis=true};
        private readonly ProgressBar _progress=new ProgressBar{Dock=DockStyle.Fill};
        private readonly Button _run=new Button{AutoSize=true},_apply=new Button{AutoSize=true,Enabled=false},_cancel=new Button{AutoSize=true};
        private readonly Action<double> _preview;
        private CancellationTokenSource _operation;
        private SubtitleRetimer.LineResult[] _results;
        private SubtitleRetimer.LineResult[] _proposals;
        private readonly Button _undoEdit = new Button { AutoSize = true, Enabled = false, Name = "timingUndoEdit" };
        public Subtitle EditedSubtitle { get; private set; }
        private static string L(string ru,string en)=>ClassicLocalization.Text(ru,en);
        public ClassicImproveTimeCodes(Subtitle source,string video,double seconds,double fps,Action<double> preview=null,int audioTrack=0,IReadOnlyList<double> shotChanges=null,WavePeakData existingPeaks=null)
        {
            UiUtil.PreInitialize(this);_source=new Subtitle(source);_video=video;_seconds=seconds;_fps=fps;_preview=preview;_audioTrack=audioTrack;_shotChanges=shotChanges ?? Array.Empty<double>();
            _indices=Enumerable.Range(0,source.Paragraphs.Count).OrderBy(i=>source.Paragraphs[i].StartTime.TotalMilliseconds).ToArray();
            Text=L("Улучшить тайминги — выравнивание по речи","Improve time codes — forced alignment");ClientSize=new Size(1080,740);MinimumSize=new Size(940,600);StartPosition=FormStartPosition.CenterParent;
            _compute.Items.AddRange(new object[]{"cpu","cpu-legacy","vulkan","cuda","cuda13"});_compute.SelectedIndex=0;
            _model.Items.AddRange(ClassicSpeechExtras.RankedAligners("auto").Cast<object>().ToArray());_model.SelectedIndex=0;
            _language.Items.AddRange(new object[]{"auto","ru","en","de","fr","es","it","pt","uk","ja","zh","nl","ar","cs"});_language.SelectedIndex=0;
            _language.SelectedIndexChanged+=(s,e)=>{var selected=_model.SelectedItem as ClassicSpeechAssetOption;var ranked=ClassicSpeechExtras.RankedAligners(_language.Text).ToArray();_model.Items.Clear();_model.Items.AddRange(ranked.Cast<object>().ToArray());_model.SelectedItem=selected!=null && ClassicSpeechExtras.SupportsAligner(selected,_language.Text) ? selected : ranked[0];_check.Enabled=ClassicSpeechExtras.CanCheckSpeech(_language.Text);if(!_check.Enabled)_check.Checked=false;};
            _check.Text=L("Проверять распознаванием речи","Check with speech-to-text");_starts.Text=L("Начало","Start times");_ends.Text=L("Конец","End times");_snap.Text=L("Привязать к кадрам","Snap to frames");
            _refine.Text=L("Уточнять начало по звуку","Refine starts from audio");_shotSnap.Text=L("Привязать к сменам плана","Snap to shot changes");_shotSnap.Enabled=_shotChanges.Count>0;
            var preferences = ClassicEditorPreferences.Load();
            _isolateSpeech.Text = L("Выделять речь", "Isolate speech");
            _isolateSpeech.Checked = preferences.TimingIsolateSpeech;
            _isolationModel.AccessibleName = L("Модель выделения речи", "Speech isolation model");
            _isolationModel.Items.AddRange(ClassicSpeechExtras.IsolationModels.Cast<object>().ToArray());
            _isolationModel.SelectedItem = ClassicSpeechExtras.IsolationModels
                .FirstOrDefault(option => option.Model.Name == preferences.TimingSpeechIsolationModel) ?? ClassicSpeechExtras.IsolationModels[0];
            _isolationModel.Visible = _isolateSpeech.Checked;
            _isolateSpeech.CheckedChanged += (s, e) => _isolationModel.Visible = _isolateSpeech.Checked;
            var options=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true,Padding=new Padding(5)};
            foreach(var c in new Control[]{Caption(L("Движок","Compute")),_compute,Caption(L("Модель","Model")),_model,Caption(L("Язык","Language")),_language,Caption(L("Макс. сдвиг, с","Max shift, s")),_shift,_starts,_ends,_snap,_refine,_shotSnap,_check,_isolateSpeech,_isolationModel})options.Controls.Add(c);
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(8)};
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));root.RowStyles.Add(new RowStyle(SizeType.Absolute,220));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,8));root.RowStyles.Add(new RowStyle(SizeType.Absolute,28));root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(options,0,0);root.Controls.Add(BuildWaveformArea(),0,1);root.Controls.Add(_grid,0,2);root.Controls.Add(_progress,0,3);root.Controls.Add(_status,0,4);
            var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,FlowDirection=FlowDirection.RightToLeft};_run.Text=L("Рассчитать","Analyze");_apply.Text=L("Применить выбранные","Apply selected");_cancel.Text=L("Отмена","Cancel");buttons.Controls.AddRange(new Control[]{_cancel,_apply,_run});
            var nextReview = new Button { Text=L("Следующая проверка (Shift+F8)","Next review (Shift+F8)"), AutoSize=true };
            var previousReview = new Button { Text=L("Предыдущая проверка (Shift+F7)","Previous review (Shift+F7)"), AutoSize=true };
            nextReview.Click += (s,e) => NavigateResult(1, true);
            previousReview.Click += (s,e) => NavigateResult(-1, true);
            var nextChange = new Button { Text = L("Изменение → (F8)", "Next change (F8)"), AutoSize = true };
            var previousChange = new Button { Text = L("← Изменение (F7)", "Previous change (F7)"), AutoSize = true };
            nextChange.Click += (s,e) => NavigateResult(1, false);
            previousChange.Click += (s,e) => NavigateResult(-1, false);
            buttons.Controls.AddRange(new Control[] { nextChange, previousChange });
            buttons.Controls.Add(nextReview);buttons.Controls.Add(previousReview);root.Controls.Add(buttons,0,5);Controls.Add(root);
            _grid.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText=L("Применить","Apply"),Width=82});
            foreach(var name in new[]{L("Старое начало","Old start"),L("Старый конец","Old end"),L("Новое начало","New start"),L("Новый конец","New end"),L("Результат","Result"),L("Текст","Text")})_grid.Columns.Add(name,name);
            for(int i=1;i<_grid.Columns.Count;i++){_grid.Columns[i].ReadOnly=i!=3 && i!=4;_grid.Columns[i].Width=i==5 ? 160 : 100;}
            _grid.Columns[6].AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;
            foreach(var index in _indices){var p=_source.Paragraphs[index];_grid.Rows.Add(false,p.StartTime.ToString(),p.EndTime.ToString(),p.StartTime.ToString(),p.EndTime.ToString(),"",p.Text);}
            _run.Click+=async(s,e)=>await Analyze();_apply.Click+=(s,e)=>Apply();_cancel.Click+=(s,e)=>{if(_operation!=null)_operation.Cancel();else Close();};
            void PreviewCell(int row, int column)
            {
                if (row < 0 || column < 0 || _operation != null || _preview == null) return;
                if (column < 1 || column > 4) column = 3;
                if (TrySeconds(Convert.ToString(_grid.Rows[row].Cells[column].Value), out var at))
                    _preview(column == 2 || column == 4 ? Math.Max(0, at - 1) : at);
            }
            _grid.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (_grid.IsCurrentCellDirty && _grid.CurrentCell is DataGridViewCheckBoxCell)
                    _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            _grid.CellValueChanged += (s, e) =>
            {
                if (e.ColumnIndex == 0 && _results != null && _operation == null)
                    _apply.Enabled = _grid.Rows.Cast<DataGridViewRow>().Any(row => Equals(row.Cells[0].Value, true));
            };
            _grid.CellDoubleClick += (s, e) => PreviewCell(e.RowIndex, e.ColumnIndex);
            _grid.KeyDown += (s, e) =>
            {
                if (e.KeyData != Keys.Enter || _grid.IsCurrentCellInEditMode || _grid.CurrentCell == null) return;
                e.SuppressKeyPress = true;
                PreviewCell(_grid.CurrentCell.RowIndex, _grid.CurrentCell.ColumnIndex);
            };
            _grid.CellEndEdit+=(s,e)=>{if(e.RowIndex>=0 && (e.ColumnIndex==3 || e.ColumnIndex==4)){MarkManual(e.RowIndex);RefreshWaveform();}};
            _grid.SelectionChanged += (s,e) =>
            {
                _undoEdit.Enabled = _results != null && _grid.CurrentRow != null &&
                    _results[_grid.CurrentRow.Index].Status == SubtitleRetimer.LineStatus.AdjustedByHand;
                if (!_syncWave) FocusWaveformRow();
            };
            FormClosing+=(s,e)=>{if(_operation!=null || _waveOperation!=null){_waveCloseRequested=true;_operation?.Cancel();_waveOperation?.Cancel();e.Cancel=true;}};
            Shown += async (s, e) =>
            {
                if (existingPeaks == null)
                {
                    await LoadWaveformAsync();
                    return;
                }

                _waveOriginal.WavePeaks = existingPeaks;
                UpdateAnalysisWaveform();
                FocusWaveformRow();
                _loadWave.Enabled = false;
                _waveStatus.Text = L("Границы можно двигать мышью", "Drag cue boundaries");
            };
            _status.Text=L("Перетаскивай границы на нижней осциллограмме. Исходные тайминги не изменятся до применения.","Drag boundaries on the lower waveform. Original time codes remain unchanged until Apply.");UiUtil.FixFonts(this);
        }
        private static Label Caption(string text)=>new Label{Text=text,AutoSize=true,Margin=new Padding(5,6,3,3)};
        private async Task Analyze()
        {
            if(_operation!=null)return;
            ClassicRetimingJob.Preparation preparation;
            try
            {
                preparation=ClassicRetimingJob.Prepare(_compute.Text,((ClassicSpeechAssetOption)_model.SelectedItem).Choice,_check.Checked,_language.Text);
                var isolation = (ClassicSpeechExtras.SpeechIsolationModel)_isolationModel.SelectedItem;
                preparation.Isolation = _isolateSpeech.Checked ? isolation : null;
                var missing=preparation.MissingAssets();
                if(missing.Length>0 && MessageBox.Show(this,L("Для выбранной конфигурации нужно скачать:\n\n", "The selected configuration requires these downloads:\n\n")+string.Join("\n",missing)+L("\n\nСкачать и начать выравнивание?", "\n\nDownload and start alignment?"),Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                var preferences = ClassicEditorPreferences.Load();
                preferences.TimingIsolateSpeech = _isolateSpeech.Checked;
                preferences.TimingSpeechIsolationModel = isolation.Model.Name;
                preferences.Save();
            }
            catch(Exception error){MessageBox.Show(this,error.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);return;}
            _operation=new CancellationTokenSource();_results=null;_proposals=null;_undoEdit.Enabled=false;_run.Enabled=_apply.Enabled=false;_grid.Enabled=false;_waveAligned.Locked=true;
            foreach(var control in new Control[]{_compute,_model,_language,_check,_isolateSpeech,_isolationModel})control.Enabled=false;
            try
            {
                var source=new Subtitle(_source);source.Paragraphs.Clear();source.Paragraphs.AddRange(_indices.Select(i=>new Paragraph(_source.Paragraphs[i],false)));
                var general=Configuration.Settings.General;
                var options=new SubtitleRetimer.Options{RefineStartsWithAudioLevel=_refine.Checked,MaxShiftSeconds=(double)_shift.Value,AdjustStart=_starts.Checked,AdjustEnd=_ends.Checked,MinDurationSeconds=general.SubtitleMinimumDisplayMilliseconds/1000.0,MaxDurationSeconds=general.SubtitleMaximumDisplayMilliseconds/1000.0,ReadingCharsPerSecond=(double)general.SubtitleOptimalCharactersPerSeconds,MaxCharsPerSecond=(double)general.SubtitleMaximumCharactersPerSeconds,MinGapSeconds=general.MinimumMillisecondsBetweenLines/1000.0};
                var job = new ClassicRetimingJob();
                _results=await job.RunAsync(source,_video,_seconds,_compute.Text,((ClassicSpeechAssetOption)_model.SelectedItem).Choice,_check.Checked,_language.Text,options,_operation.Token,new Progress<SpeechProgress>(p=>{_status.Text=p.Message;if(p.Percent>=0)_progress.Value=Math.Max(0,Math.Min(100,p.Percent));}),_audioTrack,preparation);
                _proposals = _results.ToArray();
                for (var i = 0; i < _results.Length; i++) DisplayResult(i);
                _apply.Enabled=true;_status.Text=L("Проверь изменения и выбери реплики для применения. Исходные тайминги пока не изменены. Shift+F7/F8 — переход к проверке.","Review and select the proposed changes. Original time codes have not changed. Shift+F7/F8: previous/next line to review.");
                _isolatedPeaks = job.SpeechPeaks;
                _showIsolatedWave.Enabled = _isolatedPeaks != null;
                _showIsolatedWave.Checked = _showIsolatedWave.Enabled;
                UpdateAnalysisWaveform();
                RefreshWaveform();FocusWaveformRow();
                var words=0;var heard=0.0;
                for(int i=0;i<_results.Length;i++)if(_results[i].HeardRatio.HasValue){var count=SubtitleRetimer.GetSpokenText(source.Paragraphs[i].Text).Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Length;words+=count;heard+=count*_results[i].HeardRatio.Value;}
                if(words>0 && heard/words<0.3)_status.Text=L("В аудио найдено мало слов из субтитров. Проверь, что текст соответствует речи и выбрана нужная аудиодорожка.","Few subtitle words were heard. Check that the text matches the speech and the correct audio track is selected.");
                if (job.SpeechIsolationFailed)
                    _status.Text = L("Не удалось выделить речь. Тайминги рассчитаны по исходной аудиодорожке.", "Speech isolation failed. Time codes were analyzed with the original audio track.");
            }
            catch(OperationCanceledException){_status.Text=L("Отменено","Cancelled");}
            catch(ForcedAlignerException ex){_status.Text=ex.Message;MessageBox.Show(this,ex.Message+(string.IsNullOrWhiteSpace(ex.Details) || ex.Message.Contains(ex.Details) ? "" : Environment.NewLine+ex.Details),Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
            catch(Exception ex){_status.Text=ex.Message;MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
            finally{_operation.Dispose();_operation=null;_run.Enabled=_grid.Enabled=true;foreach(var control in new Control[]{_compute,_model,_language,_check,_isolateSpeech,_isolationModel})control.Enabled=true;_check.Enabled=ClassicSpeechExtras.CanCheckSpeech(_language.Text);_apply.Enabled=_results!=null && _grid.Rows.Cast<DataGridViewRow>().Any(row => Equals(row.Cells[0].Value, true));_waveAligned.Locked=false;if(_waveCloseRequested && _waveOperation==null)Close();}
        }
        private void Apply()
        {
            if(_results==null)return;_grid.EndEdit();
            var original=_indices.Select(i=>new SubtitleRetimer.Line(_source.Paragraphs[i].Text,_source.Paragraphs[i].StartTime.TotalSeconds,_source.Paragraphs[i].EndTime.TotalSeconds)).ToArray();
            var placed=new SubtitleRetimer.Placement[original.Length];
            for(int i=0;i<placed.Length;i++)
            {
                var selected=(bool?)_grid.Rows[i].Cells[0].Value==true;
                if(selected)
                {
                    if(!TrySeconds(Convert.ToString(_grid.Rows[i].Cells[3].Value),out var start) || !TrySeconds(Convert.ToString(_grid.Rows[i].Cells[4].Value),out var end) || start<0 || end<=start || end>_seconds+0.1)
                    {MessageBox.Show(this,L("Проверь время в строке ","Check time codes in row ")+(i+1));return;}
                    placed[i]=new SubtitleRetimer.Placement(start,end,_results[i].Status!=SubtitleRetimer.LineStatus.AdjustedByHand);
                }
                else placed[i]=new SubtitleRetimer.Placement(original[i].StartSeconds,original[i].EndSeconds,false);
            }
            if(_shotSnap.Enabled && _shotSnap.Checked)SubtitleRetimer.SnapToShotChanges(original,placed,_shotChanges,Configuration.Settings.General.MinimumMillisecondsBetweenLines/1000.0);
            SubtitleRetimer.Settle(original,placed,Configuration.Settings.General.MinimumMillisecondsBetweenLines/1000.0);
            if (_snap.Checked)
            {
                SubtitleRetimer.SnapToFrames(original, placed, _fps,
                    Configuration.Settings.General.MinimumMillisecondsBetweenLines / 1000.0, MediaTimeline.ForFile(_video).OffsetSeconds);
            }
            EditedSubtitle=new Subtitle(_source);
            for(int i=0;i<placed.Length;i++){var p=EditedSubtitle.Paragraphs[_indices[i]];p.StartTime.TotalMilliseconds=placed[i].StartSeconds*1000;p.EndTime.TotalMilliseconds=placed[i].EndSeconds*1000;}
            DialogResult=DialogResult.OK;
        }
        private static string Format(double seconds)=>TimeSpan.FromSeconds(seconds).ToString(@"hh\:mm\:ss\,fff",CultureInfo.InvariantCulture);
        private static string StatusText(SubtitleRetimer.LineStatus status)
        {
            switch(status)
            {
                case SubtitleRetimer.LineStatus.Retimed:return L("Выровнено","Retimed");
                case SubtitleRetimer.LineStatus.MovedWithNeighbours:return L("Сдвинуто с соседними","Moved with neighbours");
                case SubtitleRetimer.LineStatus.LargeMoveUnconfirmed:return L("Проверь большой сдвиг","Check large shift");
                case SubtitleRetimer.LineStatus.NoSpeech:return L("Неречевая строка","No speech");
                case SubtitleRetimer.LineStatus.ShiftTooLarge:return L("Слишком большой сдвиг","Shift too large");
                case SubtitleRetimer.LineStatus.Failed:return L("Ошибка выравнивания","Alignment failed");
                case SubtitleRetimer.LineStatus.ConfirmedBySpeech:return L("Подтверждено речью","Confirmed by speech");
                case SubtitleRetimer.LineStatus.DisputedBySpeech:return L("Спорный результат","Disputed by speech");
                case SubtitleRetimer.LineStatus.PlacedBySpeech:return L("Сдвинуто по речи","Moved to where it was heard");
                case SubtitleRetimer.LineStatus.MovedWithSync:return L("Синхронизировано","Synced first");
                case SubtitleRetimer.LineStatus.AdjustedByHand:return L("Изменено вручную","Adjusted by hand");
                default:return L("Без изменений","Unchanged");
            }
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            var key = keyData & ~Keys.Shift;
            if (key == Keys.F7 || key == Keys.F8 || key == (Keys.Alt | Keys.Up) || key == (Keys.Alt | Keys.Down))
            {
                NavigateResult(key == Keys.F7 || key == (Keys.Alt | Keys.Up) ? -1 : 1, (keyData & Keys.Shift) != 0);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void DisplayResult(int index)
        {
            var result = _results[index];
            var cells = _grid.Rows[index].Cells;
            cells[0].Value = SubtitleRetimer.IsMove(result.Status) && !SubtitleRetimer.IsUnconfirmed(result.Status);
            cells[3].Value = Format(result.StartSeconds);
            cells[4].Value = Format(result.EndSeconds);
            cells[5].Value = _proposals == null ? "" : StatusText(result.Status) +
                (result.HeardRatio.HasValue ? " · " + result.HeardRatio.Value.ToString("P0") : "");
        }

        private void NavigateResult(int direction, bool reviewOnly)
        {
            if (_operation != null || _results == null || !_grid.EndEdit()) return;
            var current = _grid.CurrentRow?.Index ?? (direction > 0 ? -1 : _results.Length);
            for (var row = current + direction; row >= 0 && row < _results.Length; row += direction)
            {
                var matches = reviewOnly
                    ? _proposals != null && SubtitleRetimer.IsUnconfirmed(_proposals[row].Status)
                    : SubtitleRetimer.IsMove(_results[row].Status);
                if (!matches) continue;
                _grid.ClearSelection();
                _grid.CurrentCell = _grid.Rows[row].Cells[3];
                _grid.Rows[row].Selected = true;
                _grid.FirstDisplayedScrollingRowIndex = row;
                return;
            }
        }

        private static bool TrySeconds(string text,out double seconds){seconds=0;if(!TimeSpan.TryParseExact(text,@"hh\:mm\:ss\,fff",CultureInfo.InvariantCulture,out var span))return false;seconds=span.TotalSeconds;return true;}
    }
}
