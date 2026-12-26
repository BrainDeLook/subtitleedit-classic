using System;
using System.Collections.Generic;
using System.Linq;
using Nikse.SubtitleEdit.Logic.ClassicTiming;
using static Nikse.SubtitleEdit.Logic.ClassicTiming.SubtitleRetimer;

namespace Classic54Tests;

public sealed class Classic55Beta19TimingTests
{
    [Theory]
    [InlineData(true, false, 11.95)]
    [InlineData(false, false, 12.6)]
    [InlineData(true, true, 12.0)]
    public void CueHeardAtAThirdPositionUsesItsMatchedWordsAndCanBeRefined(
        bool adjustEnd, bool omitLastWord, double expectedEnd)
    {
        var (lines, results, heard) = HeardAtAThirdPosition();
        if (omitLastWord)
        {
            heard.RemoveAt(heard.Count - 1);
        }

        var candidates = new List<SpeechToTextCheck.StartCandidate>();
        SpeechToTextCheck.Apply(lines, results, SpeechToTextCheck.Match(lines, heard, 3.5),
            new Options { AdjustEnd = adjustEnd, MaxShiftSeconds = 2 }, candidates);

        Assert.Equal(LineStatus.PlacedBySpeech, results[3].Status);
        Assert.Equal(10, results[3].StartSeconds, 0.001);
        Assert.Equal(expectedEnd, results[3].EndSeconds, 0.001);
        Assert.True(IsMove(results[3].Status));
        Assert.False(IsUnconfirmed(results[3].Status));
        var candidate = candidates.Single(item => item.Index == 3);
        Assert.Equal(10.12, candidate.HeardSeconds, 0.001);
        Assert.Equal(0.12, candidate.Bias, 0.001);
    }

    [Theory]
    [InlineData(0.8, "limit")]
    [InlineData(2, "weak")]
    [InlineData(2, "no first word")]
    [InlineData(2, "no bias")]
    [InlineData(2, "already there")]
    [InlineData(2, "start only disabled")]
    public void NeighbourShiftStaysWhenEvidenceOrSettingsDoNotAllowRelocation(double maxShift, string scenario)
    {
        var (lines, results, heard) = HeardAtAThirdPosition();
        if (scenario == "weak")
        {
            lines[3] = lines[3] with { Text = "We can walk behind an ancient wall" };
        }
        else if (scenario == "no first word")
        {
            heard.RemoveAt(heard.Count - 6);
        }
        else if (scenario == "no bias")
        {
            results[0] = results[0] with { Status = LineStatus.Unchanged };
        }
        else if (scenario == "already there")
        {
            results[3] = results[3] with { StartSeconds = 10, EndSeconds = 12 };
        }

        var candidateStart = results[3].StartSeconds;
        SpeechToTextCheck.Apply(lines, results, SpeechToTextCheck.Match(lines, heard, 3.5),
            new Options { MaxShiftSeconds = maxShift, AdjustStart = scenario != "start only disabled" });

        Assert.Equal(LineStatus.MovedWithNeighbours, results[3].Status);
        Assert.Equal(candidateStart, results[3].StartSeconds, 0.001);
    }

    private static (Line[] Lines, LineResult[] Results, List<SpeechToTextCheck.HeardWord> Heard) HeardAtAThirdPosition()
    {
        var text = new[]
        {
            "Open the heavy door",
            "Bright sun lifts clouds",
            "Flowers cover every hill",
            "We can meet again next Tuesday",
        };
        var starts = new[] { 1.0, 4.0, 7.0, 10.0 };
        var heard = new List<SpeechToTextCheck.HeardWord>();
        for (var i = 0; i < starts.Length; i++)
        {
            var start = starts[i] + 0.12;
            foreach (var word in text[i].Split(' '))
            {
                heard.Add(new SpeechToTextCheck.HeardWord(word, start, start + 0.25));
                start += 0.3;
            }
        }

        var lines = starts.Select((start, i) => new Line(text[i], start + 1, start + 3)).ToArray();
        var results = starts.Select(start => new LineResult(start, start + 2, LineStatus.Retimed)).ToArray();
        results[3] = new LineResult(10.6, 12.6, LineStatus.MovedWithNeighbours) { AlignerOwn = (11.3, 13.3) };
        return (lines, results, heard);
    }
}
