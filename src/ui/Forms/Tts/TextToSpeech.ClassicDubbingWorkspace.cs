using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms.Tts
{
    public sealed partial class TextToSpeech
    {
        private string _dubbingWorkspaceFolder;
        private readonly Dictionary<string, DubbingTake> _dubbingWorkspaceTakes = new Dictionary<string, DubbingTake>();

        public void OpenDubbingWorkspace()
        {
            if (SpeechWorkIsActive || !EnsureCurrentSpeechVideo()) return;
            SynchronizeMainSubtitle();
            if (_dubbingWorkspaceFolder == null)
            {
                _dubbingWorkspaceFolder = Path.Combine(Path.GetTempPath(), "se-dubbing-" + Guid.NewGuid().ToString("N"));
                FormClosed += (_, _) =>
                {
                    if (Directory.Exists(_dubbingWorkspaceFolder)) Directory.Delete(_dubbingWorkspaceFolder, true);
                };
            }

            PersistClassicCast();
            using var form = new ClassicDubbingWorkspace(this);
            form.ShowDialog(this);
        }

        internal sealed record DubbingTake(string Signature, FileNameAndSpeedFactor Audio, bool Approved);
        internal sealed record DubbingRow(int Index, Paragraph Cue, string Voice, string Signature, string SpokenText, bool Speakable, DubbingTake Take)
        {
            internal bool Current => Take != null && Take.Signature == Signature && File.Exists(Take.Audio.Filename);
        }

        internal IReadOnlyList<DubbingRow> GetDubbingRows()
        {
            var speaking = SpeakingSubtitle(_subtitle, false);
            var checkedActors = listViewActors.Visible && _actorAndVoices.Count > 0;
            var rows = new List<DubbingRow>(_subtitle.Paragraphs.Count);
            for (var index = 0; index < _subtitle.Paragraphs.Count; index++)
            {
                var cue = _subtitle.Paragraphs[index];
                var voice = GetParagraphAudio(cue);
                var cast = SpeechCastRow(cue);
                var spokenText = HtmlUtil.RemoveHtmlTags(speaking.Paragraphs[index].Text, true);
                var signature = JsonConvert.SerializeObject(new
                {
                    spokenText, cue.Actor, Start = cue.StartTime.TotalMilliseconds, End = cue.EndTime.TotalMilliseconds,
                    Next = _subtitle.GetParagraphOrDefault(index + 1)?.StartTime.TotalMilliseconds,
                    Voice = voice, Engine = GetParagraphEngine(cue).Name, Model = cast?.Model,
                    Language = cast?.Language, Instructions = cast?.Instructions, GlobalModel = nikseComboBoxRegion.Text,
                    GlobalLanguage = nikseComboBoxLanguage.Text,
                });
                var speakable = !cue.IsComment && cue.EndTime.TotalMilliseconds > cue.StartTime.TotalMilliseconds &&
                    !string.IsNullOrWhiteSpace(spokenText) && (!checkedActors || _checkedSpeechActors.Contains(cue.Actor ?? ""));
                _dubbingWorkspaceTakes.TryGetValue(cue.Id, out var take);
                rows.Add(new DubbingRow(index, cue, voice, signature, spokenText, speakable, take));
            }

            return rows;
        }

        internal void DeleteDubbingTakes(IEnumerable<DubbingRow> rows)
        {
            foreach (var row in rows)
            {
                if (_dubbingWorkspaceTakes.TryGetValue(row.Cue.Id, out var take))
                {
                    SafeFileDelete(take.Audio.Filename);
                    _dubbingWorkspaceTakes.Remove(row.Cue.Id);
                }
            }
        }

        internal void EditDubbingCast()
        {
            PersistClassicCast();
            EditClassicCast();
        }

        internal string DubbingProgressText => labelProgress.Text;
        internal (int Current, int Total) DubbingProgress => (progressBar1.Value, progressBar1.Maximum);

        internal async Task GenerateDubbingRowsAsync(IReadOnlyList<DubbingRow> rows, CancellationToken token)
        {
            if (rows.Count == 0 || !CaptureSpeechActors()) return;
            SaveConfiguration();
            PersistClassicCast();
            var previousFolder = _waveFolder;
            _waveFolder = Directory.CreateDirectory(Path.Combine(_dubbingWorkspaceFolder, Guid.NewGuid().ToString("N"))).FullName;
            _converting = true;
            progressBar1.Value = 0;
            var generated = false;
            try
            {
                using var stop = token.Register(() =>
                {
                    _abort = true;
                    _castCancellation?.Cancel();
                    _qwenCancellation?.Cancel();
                    _localCancellation?.Cancel();
                    _compatibleCancellation?.Cancel();
                });
                token.ThrowIfCancellationRequested();
                var ids = new HashSet<string>(rows.Select(row => row.Cue.Id), StringComparer.Ordinal);
                var source = new Subtitle(_subtitle, false);
                if (!await GenerateParagraphAudioAsync(source, true, null, ids))
                {
                    token.ThrowIfCancellationRequested();
                    return;
                }

                token.ThrowIfCancellationRequested();
                var clips = await FixParagraphAudioSpeedAsync(source, null);
                token.ThrowIfCancellationRequested();
                foreach (var row in rows.Where(row => row.Index < clips.Count && File.Exists(clips[row.Index]?.Filename)))
                {
                    var replacement = clips[row.Index];
                    if (_dubbingWorkspaceTakes.TryGetValue(row.Cue.Id, out var previous) && previous.Audio.Filename != replacement.Filename)
                    {
                        SafeFileDelete(previous.Audio.Filename);
                    }

                    _dubbingWorkspaceTakes[row.Cue.Id] = new DubbingTake(row.Signature, replacement, false);
                    generated = true;
                }

                if (!generated) throw new InvalidDataException(CL("Движок не создал аудиоклипы.", "The speech engine produced no audio clips."));
                var retained = new HashSet<string>(_dubbingWorkspaceTakes.Values.Select(take => take.Audio.Filename), StringComparer.OrdinalIgnoreCase);
                foreach (var file in Directory.EnumerateFiles(_waveFolder))
                {
                    if (!retained.Contains(file)) SafeFileDelete(file);
                }
            }
            finally
            {
                if (!generated && Directory.Exists(_waveFolder)) Directory.Delete(_waveFolder, true);
                _waveFolder = previousFolder;
                _abort = false;
                _converting = false;
                labelProgress.Text = "";
                progressBar1.Visible = false;
            }
        }

        internal void SetDubbingApproval(DubbingRow row, bool approved)
        {
            if (row.Current) _dubbingWorkspaceTakes[row.Cue.Id] = row.Take with { Approved = approved };
        }

        internal void ReviewDubbingRows(IReadOnlyList<DubbingRow> rows)
        {
            var current = rows.Where(row => row.Speakable && row.Current).ToList();
            if (current.Count == 0) return;
            var preview = new Subtitle();
            preview.Paragraphs.AddRange(current.Select(row => new Paragraph(row.Cue, false)));
            var audio = current.Select(row => new FileNameAndSpeedFactor
            {
                Filename = row.Take.Audio.Filename, Factor = row.Take.Audio.Factor,
            }).ToList();
            var previousFolder = _waveFolder;
            _waveFolder = Directory.CreateDirectory(Path.Combine(_dubbingWorkspaceFolder, "review-" + Guid.NewGuid().ToString("N"))).FullName;
            var engine = _engines.First(item => item.Index == nikseComboBoxEngine.SelectedIndex);
            try
            {
                using var review = new ReviewAudioClips(this, preview, audio, engine);
                review.SetDubbingReviewApproval(current.Select(row => row.Take.Approved).ToList());
                if (review.ShowDialog(this) != DialogResult.OK) return;
                for (var i = 0; i < current.Count; i++)
                {
                    _subtitle.Paragraphs[current[i].Index] = preview.Paragraphs[i];
                }

                var mapped = GetDubbingRows().ToDictionary(row => row.Cue.Id);
                for (var i = 0; i < current.Count; i++)
                {
                    var refreshed = mapped[current[i].Cue.Id];
                    _dubbingWorkspaceTakes[refreshed.Cue.Id] = new DubbingTake(refreshed.Signature, audio[i], !review.SkipIndices.Contains(i));
                }
            }
            finally { _waveFolder = previousFolder; }
        }
    }
}
