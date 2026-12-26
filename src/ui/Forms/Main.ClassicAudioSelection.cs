using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.ContainerFormats.Matroska;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;
using Nikse.SubtitleEdit.Logic.VideoPlayers;

namespace Nikse.SubtitleEdit.Forms
{
 public sealed partial class Main
 {
  private int? _classicPendingAudioIndex;
  private CancellationTokenSource _classicWaveformCancellation;
  private Task _classicWaveformTask=Task.CompletedTask;
  private bool ChooseClassicOpeningAudio(string file,ref int index)
  {
   try{
    if(!File.Exists(Configuration.Settings.General.FFmpegLocation))return true;
    var tracks=ClassicAudioTrackLabels.Read(file);
    if(tracks.Count<=1){index=tracks.Count==1?0:index;return true;}
    var ru=Configuration.Settings.General.Language.StartsWith("ru",StringComparison.OrdinalIgnoreCase);
    using(var dialog=new ChooseAudioTrack(tracks.Select((t,i)=>t.Display(i,ru)).ToList(),Math.Max(0,Math.Min(index,tracks.Count-1)))){
     if(dialog.ShowDialog(this)!=System.Windows.Forms.DialogResult.OK)return false;index=dialog.SelectedTrack;return true;
    }
   }catch(Exception error){SeLogger.Error(error,"Reading audio tracks before opening video");return true;}
  }
  private void ApplyClassicOpeningAudio(int attempt = 0)
  {
   var player = mediaPlayer.VideoPlayer;
   if (!_classicPendingAudioIndex.HasValue && !(player is LibMpvDynamic && Configuration.Settings.General.FFmpegUseCenterChannelOnly)) return;
   var index = _classicPendingAudioIndex ?? (player is LibMpvDynamic currentMpv ? Math.Max(0, currentMpv.AudioTrackNumber) : 0);
   if (player is ClassicFfmpegPlayer ffmpeg)
   {
    ffmpeg.AudioTrackNumber = index;
    _videoAudioTrackNumber = index;
   }
   else if (player is LibMpvDynamic mpv)
   {
    var tracks = mpv.AudioTracks;
    if (tracks.Count == 0 && attempt < 20)
    {
     var file = _videoFileName;
     TaskDelayHelper.RunDelayed(TimeSpan.FromMilliseconds(500), () =>
     {
      if (!IsDisposed && !Disposing && ReferenceEquals(mediaPlayer.VideoPlayer, player) &&
          string.Equals(_videoFileName, file, StringComparison.OrdinalIgnoreCase))
      {
       ApplyClassicOpeningAudio(attempt + 1);
      }
     });
     return;
    }

    if (index < tracks.Count)
    {
     if (_classicPendingAudioIndex.HasValue)
     {
      mpv.SetFrontCenterOnly(false);
      mpv.AudioTrackNumber = index;
      _videoAudioTrackNumber = mpv.AudioTrackNumber;
     }
     UpdateClassicFrontCenterAudio(mpv, index);
    }
   }
   else if (player is LibVlcDynamic vlc)
   {
    var tracks = vlc.GetAudioTracks().Where(track => track.TrackNumber >= 0).ToList();
    if (index < tracks.Count)
    {
     vlc.AudioTrackNumber = tracks[index].TrackNumber;
     _videoAudioTrackNumber = tracks[index].TrackNumber;
    }
   }

   _classicPendingAudioIndex = null;
  }
  private void UpdateClassicFrontCenterAudio(LibMpvDynamic player, int index)
  {
   var useCenter = Configuration.Settings.General.FFmpegUseCenterChannelOnly &&
       !VideoFileNameIsUrl && File.Exists(_videoFileName) && FfmpegMediaInfo.Parse(_videoFileName).HasFrontCenterAudio(index);
   mediaPlayer.UsingFrontCenterAudioChannelOnly = player.SetFrontCenterOnly(useCenter) && useCenter;
  }
  private void RequestCachedWaveform(string file, int track, bool force)
  {
   _classicWaveformCancellation?.Cancel();
   _speechWaveJob?.Cancel();
   var request = new CancellationTokenSource();
   _classicWaveformCancellation = request;
   audioVisualizer.WavePeaks = null;
   audioVisualizer.SetSpectrogram(null);
   audioVisualizer.ShotChanges = new System.Collections.Generic.List<double>();
   audioVisualizer.Chapters = Array.Empty<MatroskaChapter>();
   var generate = force || Configuration.Settings.General.WaveformAutoGenWhenOpeningVideo;
   _classicWaveformTask = ReadCachedWaveform(file, Math.Max(0, track), request, _classicWaveformTask, generate);
  }

  private async Task ReadCachedWaveform(string file, int track, CancellationTokenSource request, Task previous, bool generate)
  {
   var token = request.Token;
   var center = Configuration.Settings.General.FFmpegUseCenterChannelOnly;
   var appearance = Configuration.Settings.VideoControls.SpectrogramAppearance;
   SpectrogramData tiles = null;
   try
   {
    // Let the previous writer release its peak file before inspecting the cache.
    await Task.Yield();
    await previous;
    token.ThrowIfCancellationRequested();
    var cached = await Task.Run(() =>
    {
     var peak = WavePeakGenerator.GetPeakWaveFileName(file, track);
     token.ThrowIfCancellationRequested();
     var folder = WavePeakGenerator.SpectrogramDrawer.GetSpectrogramFolder(file, track, appearance);
     var peaks = File.Exists(peak) ? WavePeakData.FromDisk(peak) : null;
     token.ThrowIfCancellationRequested();
     if (peaks != null && Configuration.Settings.VideoControls.GenerateSpectrogram) tiles = SpectrogramData.FromDisk(folder);
     return (peaks, shots: ShotChangeHelper.FromDisk(file, track), hasTiles: WavePeakGenerator.SpectrogramDrawer.HasCachedSpectrogram(folder));
    }, token);
    if (token.IsCancellationRequested || IsDisposed || Disposing || request != _classicWaveformCancellation ||
        !string.Equals(file, _videoFileName, StringComparison.OrdinalIgnoreCase) ||
        center != Configuration.Settings.General.FFmpegUseCenterChannelOnly) return;
    if (audioVisualizer.ShotChanges.Count == 0) audioVisualizer.ShotChanges = cached.shots;
    if (cached.peaks == null)
    {
     if (_classicTimelineOptions != null && _classicTimelineOptions.ForProject(_fileName, file).EmptyWaveform)
      UseClassicEmptyWaveform(false);
     else if (generate) BeginClassicWaveform(file, track);
     return;
    }
    audioVisualizer.ZoomFactor = 1.0;
    audioVisualizer.VerticalZoomFactor = 1.0;
    SelectZoomTextInComboBox();
    audioVisualizer.WavePeaks = cached.peaks;
    if (Configuration.Settings.VideoControls.GenerateSpectrogram)
    {
     audioVisualizer.SetSpectrogram(tiles);
     tiles = null;
    }
    SetWaveformPosition(0, 0, 0);
    timerWaveform.Start();
    if (smpteTimeModedropFrameToolStripMenuItem.Checked) audioVisualizer.UseSmpteDropFrameTime();
    if (audioVisualizer.ShowSpectrogram && Configuration.Settings.VideoControls.GenerateSpectrogram && !cached.hasTiles)
     RefreshClassicSpectrogramAppearance(promptForFfmpeg: false);
   }
   catch (OperationCanceledException) when (token.IsCancellationRequested) { }
   catch (Exception error)
   {
    SeLogger.Error(error, "Reading waveform cache");
    if (!IsDisposed && !Disposing && !token.IsCancellationRequested) SetWaveFormNotLoadedText(LanguageSettings.Current.Waveform);
   }
   finally
   {
    tiles?.Dispose();
    if (_classicWaveformCancellation == request) _classicWaveformCancellation = null;
    request.Dispose();
   }
  }

  private void BeginClassicWaveform(string file,int index,bool refreshSpectrogram=false)
  {
   _classicWaveformCancellation?.Cancel();var cancellation=new CancellationTokenSource();_classicWaveformCancellation=cancellation;
   _classicWaveformTask=GenerateClassicWaveform(file,Math.Max(0,index),cancellation,_classicWaveformTask,refreshSpectrogram);
  }
  private async Task GenerateClassicWaveform(string file,int index,CancellationTokenSource cancellation,Task previous,bool refreshSpectrogram)
  {
   var token=cancellation.Token;var job=Path.Combine(Path.GetTempPath(),"se-wave-track-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(job);
   try{
    await previous;
    token.ThrowIfCancellationRequested();
    audioVisualizer.WaveformNotLoadedText=_language.GeneratingWaveformInBackground;audioVisualizer.Invalidate();
    var target=Path.Combine(job,"source.wav");var peakFile=WavePeakGenerator.GetPeakWaveFileName(file,index);
    var appearance=Configuration.Settings.VideoControls.SpectrogramAppearance;
    var spectrum=WavePeakGenerator.SpectrogramDrawer.GetSpectrogramFolder(file,index,appearance);
    using(var process=AddWaveform.GetCommandLineProcess(file,index,target,Configuration.Settings.General.VlcWaveTranscodeSettings,out var encoder))
     await ClassicSpeechRunner.RunProcessAsync(process.StartInfo,token,null);
    var generateSpectrum=Configuration.Settings.VideoControls.GenerateSpectrogram;
    var loaded = await Task.Run(()=>{
     token.ThrowIfCancellationRequested();var delay=0;
     if(FileUtil.IsMatroskaFile(file))using(var mkv=new MatroskaFile(file)){var tracks=mkv.GetTracks().Where(t=>t.IsAudio).ToList();if(index<tracks.Count)delay=(int)mkv.GetAudioTrackDelayMilliseconds(tracks[index].TrackNumber);}
     delay += MediaTimeline.ForFile(file).OffsetMilliseconds;
     using(var wave=new WavePeakGenerator(target)){
      if(!refreshSpectrogram || !File.Exists(peakFile))wave.GeneratePeaks(delay,peakFile);
      token.ThrowIfCancellationRequested();
      if(generateSpectrum)
       using(wave.GenerateSpectrogram(delay,spectrum,appearance,token)){}
     }
     token.ThrowIfCancellationRequested();
     return (peaks: WavePeakData.FromDisk(peakFile), shots: ShotChangeHelper.FromDisk(file, index), tiles: SpectrogramData.FromDisk(spectrum));
    },token);
    if(token.IsCancellationRequested || IsDisposed || Disposing || _classicWaveformCancellation!=cancellation || !string.Equals(file,_videoFileName,StringComparison.OrdinalIgnoreCase) || ClassicSelectedAudioIndex()!=index)
    {
     loaded.tiles?.Dispose();
     return;
    }
    var position = refreshSpectrogram ? audioVisualizer.StartPositionSeconds : 0;
    if (!refreshSpectrogram || audioVisualizer.WavePeaks == null)
    {
     audioVisualizer.WavePeaks=loaded.peaks;
     if (audioVisualizer.ShotChanges.Count == 0) audioVisualizer.ShotChanges = loaded.shots;
    }
    if (Configuration.Settings.VideoControls.GenerateSpectrogram)
     audioVisualizer.SetSpectrogram(loaded.tiles);
    else
     loaded.tiles?.Dispose();
    SetWaveformPosition(position,mediaPlayer.CurrentPosition,FirstSelectedIndex);timerWaveform.Start();if(!refreshSpectrogram && smpteTimeModedropFrameToolStripMenuItem.Checked)audioVisualizer.UseSmpteDropFrameTime();
   }catch(OperationCanceledException){}catch(Exception error){if(!IsDisposed && !Disposing && _classicWaveformCancellation==cancellation){SeLogger.Error(error,"Generating waveform for selected audio track");SetWaveFormNotLoadedText(LanguageSettings.Current.Waveform);}}
   finally{try{Directory.Delete(job,true);}catch(IOException){}catch(UnauthorizedAccessException){}if(_classicWaveformCancellation==cancellation)_classicWaveformCancellation=null;cancellation.Dispose();}
  }
 }
}
