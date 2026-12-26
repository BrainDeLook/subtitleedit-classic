using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.AssistedEditing;
using Nikse.SubtitleEdit.Logic.ClassicTiming;
using Nikse.SubtitleEdit.Logic.VideoPlayers;
namespace Nikse.SubtitleEdit.Forms
{
 public sealed partial class Main
 {
    private ClassicEditorPreferences _classicEditorPreferences=new ClassicEditorPreferences();
    private FlowLayoutPanel _classicExtraPlayerControls;
    private Button _classicVideoFlipButton;
    private ToolStripButton _classicMicrophoneButton;
    private ToolStripButton _classicWaveRuleProfile;
    private double? _classicRelativeSeekTarget;
    private Timer _classicSeekSample;
    private double _classicSeekSampleTarget;
    private void InitializeClassicEditor54()
    {
        _classicEditorPreferences=ClassicEditorPreferences.Load();
        NavigationAction(optionsToolStripMenuItem.DropDownItems,"classicEditorPreferences", "Дополнительные параметры редактора…","Additional editor settings…",()=>{using(var form=new ClassicEditorPreferencesForm())if(form.ShowDialog(this)==DialogResult.OK){_classicEditorPreferences=form.Preferences;RefreshClassicEditor54();SubtitleListview1.SyntaxColorAllLines(_subtitle);}});
        if(_classicMicrophoneButton==null)
        {
            mediaPlayer.PositionOrPlaybackChanged += (sender, args) => { _classicRelativeSeekTarget = null; _classicSeekSample?.Stop(); };
            FormClosed += (sender, args) => _classicSeekSample?.Dispose();
            _classicWaveRuleProfile=new ToolStripButton{Text=ClassicAssistedText.L("Профиль правил…","Rule profile…"),DisplayStyle=ToolStripItemDisplayStyle.Text,Name="classicWaveRuleProfile"};_classicWaveRuleProfile.Click+=(sender,e)=>ChooseProfile();toolStripWaveControls.Items.Add(_classicWaveRuleProfile);
            _classicMicrophoneButton=new ToolStripButton{Text="🎙",DisplayStyle=ToolStripItemDisplayStyle.Text,Name="classicMicrophone"};toolStrip1.Items.Add(_classicMicrophoneButton);
            _classicMicrophoneButton.Click+=async(sender,e)=>await ToggleClassicMicrophone();
            _classicExtraPlayerControls=new FlowLayoutPanel{Name="classicExtraPlayerControls",AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=false,BackColor=Color.FromArgb(240,240,240),Padding=new Padding(1)};
            var speed=new ComboBox{Name="classicPlaybackSpeed",Width=64,DropDownStyle=ComboBoxStyle.DropDownList};speed.Items.AddRange(new object[]{"0.5×","0.75×","1×","1.25×","1.5×","2×"});speed.SelectedIndex=2;
            speed.SelectedIndexChanged+=(sender,e)=>{if(mediaPlayer.VideoPlayer!=null)mediaPlayer.VideoPlayer.PlayRate=new[]{.5,.75,1,1.25,1.5,2}[speed.SelectedIndex];};
            var previous=new Button{Text="◀|",AutoSize=true,Name="classicPreviousCue"};previous.Click+=(sender,e)=>GoToPreviousSubtitle(mediaPlayer.CurrentPosition*1000);
            var next=new Button{Text="|▶",AutoSize=true,Name="classicNextCue"};next.Click+=(sender,e)=>GoToNextSubtitle(mediaPlayer.CurrentPosition*1000);
            var subtitles=new CheckBox{Text="CC",AutoSize=true,Checked=true,Name="classicSubtitleVisibility"};subtitles.CheckedChanged+=(sender,e)=>{mediaPlayer.PreviewSubtitlesVisible=subtitles.Checked;mediaPlayer.LastParagraph=null;UiUtil.ShowSubtitle(_subtitle,mediaPlayer,GetCurrentSubtitleFormat());};
            _classicVideoFlipButton=new Button{Text="↔",Size=new Size(36,24),Name="classicCycleVideoFlip",AccessibleName=ClassicAssistedText.L("Отражение видео (mpv)","Cycle video flip (mpv)")};
            _classicVideoFlipButton.Click+=(sender,e)=>CycleClassicVideoFlip();
            mediaPlayer.CycleVideoFlipAction=CycleClassicVideoFlip;
            _classicExtraPlayerControls.Controls.AddRange(new Control[]{speed,previous,next,subtitles,_classicVideoFlipButton});mediaPlayer.Controls.Add(_classicExtraPlayerControls);
            mediaPlayer.ClassicFullscreenChanged+=(sender,e)=>_classicExtraPlayerControls.Visible=(_classicEditorPreferences.ExtraPlayerControls || _classicEditorPreferences.VideoFlipButton) && !mediaPlayer.ClassicFullscreenActive;
            mediaPlayer.Resize+=(sender,e)=>{_classicExtraPlayerControls.Location=new Point(8,Math.Max(0,mediaPlayer.Height-mediaPlayer.ControlsHeight-_classicExtraPlayerControls.Height-2));_classicExtraPlayerControls.BringToFront();};
            FormClosing+=(sender,e)=>{if(e.Cancel || _classicMicCancellation==null)return;e.Cancel=true;_classicMicCloseRequested=true;CancelClassicMicrophone();};
        }
        RefreshClassicEditor54();
    }
    private void RefreshClassicEditor54()
    {
        Nikse.SubtitleEdit.Core.Common.TextLengthCalculator.CalcFactory.SetIgnoreTagsPattern(_classicEditorPreferences.IgnoreCustomTagsPattern);
        ClassicSyntaxGap.Configure(_classicEditorPreferences);_classicWaveRuleProfile.Visible=_classicEditorPreferences.WaveformRuleProfile;
        _classicMicrophoneButton.Visible=_classicEditorPreferences.Microphone || _classicMicCancellation!=null;
        if(_classicMicCancellation==null)_classicMicrophoneButton.ToolTipText=ClassicAssistedText.L("Записать речь в текущую реплику (локальный ASR)","Record speech into the current cue (local ASR)");
        foreach(Control control in _classicExtraPlayerControls.Controls) control.Visible=control==_classicVideoFlipButton?_classicEditorPreferences.VideoFlipButton:_classicEditorPreferences.ExtraPlayerControls;
        mediaPlayer.ShowVideoFlipButton=_classicEditorPreferences.VideoFlipButton;
        _classicExtraPlayerControls.Visible=(_classicEditorPreferences.ExtraPlayerControls || _classicEditorPreferences.VideoFlipButton) && !mediaPlayer.ClassicFullscreenActive;
        _classicExtraPlayerControls.Location=new Point(8,Math.Max(0,mediaPlayer.Height-mediaPlayer.ControlsHeight-_classicExtraPlayerControls.Height-2));_classicExtraPlayerControls.BringToFront();
    }
    private bool TryClassicEditor54Shortcut(Keys key)
    {
        if(Form.ActiveForm!=this)return false;
        var prefs=_classicEditorPreferences;
        if(TryClassicVideoFlipShortcut(key) || TryClassicSubtitleEndShortcut(key))return true;
        var bindings=new[]{prefs.MoveLineFrameBack,prefs.MoveLineFrameForward,prefs.MoveFollowingFrameBack,prefs.MoveFollowingFrameForward,prefs.MoveAllFrameBack,prefs.MoveAllFrameForward,prefs.PushStartBack,prefs.PushEndForward};
        var action=Array.FindIndex(bindings,x=>!string.IsNullOrEmpty(x) && UiUtil.GetKeys(x)==key);if(action<0)return false;
        ApplyClassicTimingShortcut(action);
        return true;
    }
    private void CycleClassicVideoFlip()
    {
        if(!(mediaPlayer.VideoPlayer is LibMpvDynamic mpv)){ShowStatus(ClassicAssistedText.L("Отражение видео доступно в mpv.","Video flip requires mpv."));return;}
        var previous=LibMpvDynamic.SessionVideoFlip;
        LibMpvDynamic.SessionVideoFlip=(VideoFlipMode)(((int)previous+1)%4);
        if(!mpv.ApplyVideoFlip()){LibMpvDynamic.SessionVideoFlip=previous;mpv.ApplyVideoFlip();ShowStatus(ClassicAssistedText.L("Не удалось отразить видео.","Could not apply video flip."));return;}
        var names=new[]{ClassicAssistedText.L("Отражение выключено","Video flip off"),ClassicAssistedText.L("Горизонтальное отражение","Horizontal video flip"),ClassicAssistedText.L("Вертикальное отражение","Vertical video flip"),ClassicAssistedText.L("Отражение по обеим осям","Horizontal and vertical video flip")};
        ShowStatus(names[(int)LibMpvDynamic.SessionVideoFlip]);
    }
    internal bool TryClassicVideoFlipShortcut(Keys key)
    {
        var binding=_classicEditorPreferences.CycleVideoFlipShortcut;
        if(string.IsNullOrEmpty(binding) || UiUtil.GetKeys(binding)!=key)return false;
        CycleClassicVideoFlip();return true;
    }
    private bool _classicSubtitleEndPreview;
    private long _classicSubtitleEndSeekTicks;

    internal bool TryClassicSubtitleEndShortcut(Keys key)
    {
        var preferences = _classicEditorPreferences;
        var configured = UiUtil.GetKeys(preferences.PlaySubtitleEndShortcut);
        var legacy = configured == Keys.None && !audioVisualizer.Visible &&
                     ClassicShortcutMatches(key, _shortcuts.WaveformPlaySelectionEnd, nameof(MainShortcuts.WaveformPlaySelectionEnd));
        if (!legacy && (configured == Keys.None || configured != key)) return false;

        var cue = _subtitle.GetParagraphOrDefault(FirstSelectedIndex);
        if (cue == null || mediaPlayer.VideoPlayer == null || mediaPlayer.Duration <= 0) return true;
        var end = Math.Min(cue.EndTime.TotalSeconds, mediaPlayer.Duration);
        var start = Math.Max(0, Math.Max(cue.StartTime.TotalSeconds, end - (legacy ? 1.0 : preferences.SubtitleEndPreviewMilliseconds / 1000.0)));
        if (end <= start) return true;

        mediaPlayer.Pause();
        timerAutoContinue.Stop();
        ResetPlaySelection();
        _classicSubtitleEndPreview = true;
        _classicSubtitleEndSeekTicks = System.Diagnostics.Stopwatch.GetTimestamp();
        _endSeconds = end;
        mediaPlayer.CurrentPosition = start;
        ShowSubtitle();
        mediaPlayer.Play();
        return true;
    }
    private void ApplyClassicTimingShortcut(int action)
    {
        var prefs=_classicEditorPreferences;
        var indices=SubtitleListview1.GetSelectedIndices();if(indices.Length==0)return;
        var edited=new Subtitle(_subtitle,false);bool changed;
        if(action<6)
        {
            var moved=action<2?indices:action<4?Enumerable.Range(indices.Min(),edited.Paragraphs.Count-indices.Min()).ToArray():Enumerable.Range(0,edited.Paragraphs.Count).ToArray();
            changed=EditorTiming54.MoveLines(edited,moved,(action%2==0?-1:1)*1000/Math.Max(1,CurrentFrameRate));
        }
        else changed=EditorTiming54.PushBoundary(edited,indices[0],action==6,prefs.MoveBoundaryMilliseconds,(int)MinGapBetweenLines,Configuration.Settings.General.SubtitleMinimumDisplayMilliseconds,Configuration.Settings.General.SubtitleMaximumDisplayMilliseconds);
        if(changed){MakeHistoryForUndo("Before timing shortcut");SaveSubtitleListviewIndices();_subtitle=edited;SubtitleListview1.Fill(_subtitle,_subtitleOriginal);RestoreSubtitleListviewIndices();RefreshSelectedParagraph();audioVisualizer.Invalidate();UpdateSourceView();}
    }
    private void ApplyClassicSameTimeStack(Paragraph before,Paragraph moved)
    {
        if(before==null || !(GetCurrentSubtitleFormat() is AdvancedSubStationAlpha || GetCurrentSubtitleFormat() is SubStationAlpha))return;
        foreach(var i in EditorTiming54.MoveSameTimeStack(_subtitle,before,moved))SubtitleListview1.SetStartTimeAndDurationBackground(i,_subtitle.Paragraphs[i],_subtitle.GetParagraphOrDefault(i+1),_subtitle.GetParagraphOrDefault(i-1));
    }
 }
}
