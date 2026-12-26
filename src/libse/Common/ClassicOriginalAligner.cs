using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Core.Common;

public static class ClassicOriginalAligner
{
    private static readonly Regex Drawing = new Regex(@"\{[^{}]*\\p[1-9][0-9]*(?![a-z])[^{}]*\}", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static bool IsAssaVectorDrawing(string text) => !string.IsNullOrEmpty(text) && Drawing.IsMatch(text);

    /// <summary>
    /// Pairs working rows with original lines by time code: the original line index for each row,
    /// or -1 when the row gets none. Each original is assigned at most once.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Rows with exactly the same times as an unused original line take it first. Everything else
    /// is aligned in one go, in file order on both sides, maximising the total match quality. The
    /// old matcher let each row grab the first unused line that loosely overlapped it, so one row
    /// taking its neighbour's line pushed every following line down a row - the "original is out
    /// of sync" report in #17483.
    /// </para>
    /// <para>
    /// When the original is offset from the working subtitle (the lines around a row all start
    /// the same amount later or earlier), that offset is taken out before aligning, so an original
    /// shifted by a second still lands on the right rows instead of on its neighbours. The offset
    /// is measured locally, so a slow drift (a slightly different frame rate) or an offset that
    /// changes part way (a cut scene) is followed too.
    /// </para>
    /// <para>
    /// A row that draws a shape only takes a line that draws one, and the other way around. A
    /// background box has the times of the line it sits behind, so it could otherwise take that
    /// line's original text away from it (#16499).
    /// </para>
    /// </remarks>
    public static int[] Align(IReadOnlyList<Paragraph> rows, List<Paragraph> originals)
    {
        var result = new int[rows.Count];
        for (var r = 0; r < result.Length; r++)
        {
            result[r] = -1;
        }

        var used = new bool[originals.Count];
        if (rows.Count == 0 || originals.Count == 0)
        {
            return result;
        }

        var rowShape = new bool[rows.Count];
        var rowIn = new bool[rows.Count];
        for (var r = 0; r < rows.Count; r++)
        {
            rowIn[r] = !rows[r].IsComment;
            rowShape[r] = IsAssaVectorDrawing(rows[r].Text);
        }

        var originalShape = new bool[originals.Count];
        for (var i = 0; i < originals.Count; i++)
        {
            originalShape[i] = IsAssaVectorDrawing(originals[i].Text);
        }

        // Group exact matches by time and cue kind so a full-length subtitle only needs one pass.
        var exact = new Dictionary<(double Start, double End, bool Drawing, bool Comment), Queue<int>>();
        for (var i = 0; i < originals.Count; i++)
        {
            var cue = originals[i];
            var key = (cue.StartTime.TotalMilliseconds, cue.EndTime.TotalMilliseconds, originalShape[i], cue.IsComment);
            if (!exact.TryGetValue(key, out var matches))
            {
                matches = new Queue<int>();
                exact.Add(key, matches);
            }
            matches.Enqueue(i);
        }

        for (var r = 0; r < rows.Count; r++)
        {
            var cue = rows[r];
            var key = (cue.StartTime.TotalMilliseconds, cue.EndTime.TotalMilliseconds, rowShape[r], cue.IsComment);
            if (exact.TryGetValue(key, out var matches) && matches.Count > 0)
            {
                var index = matches.Dequeue();
                used[index] = true;
                result[r] = index;
            }
        }

        // 2. The rest: candidate pairs, then the best order-preserving set of them.
        var pendingRows = new List<int>();
        for (var r = 0; r < rows.Count; r++)
        {
            if (rowIn[r] && result[r] < 0)
            {
                pendingRows.Add(r);
            }
        }

        var pendingOriginals = new List<int>();
        for (var i = 0; i < originals.Count; i++)
        {
            if (!used[i] && !originals[i].IsComment)
            {
                pendingOriginals.Add(i);
            }
        }

        if (pendingRows.Count == 0 || pendingOriginals.Count == 0)
        {
            return result;
        }

        var offsets = EstimateOffsetsMs(rows, pendingRows, originals, pendingOriginals);

        // Only lines near a row can qualify (see PairScore), so look them up by start time instead
        // of testing every row against every line - a feature film against a feature film is
        // millions of pairs. Lines longer than a minute are rare and simply checked for every row.
        var byStart = new List<(double Start, int Index)>();
        var longLines = new List<int>();
        var maxDuration = 0.0;
        foreach (var i in pendingOriginals)
        {
            var duration = originals[i].EndTime.TotalMilliseconds - originals[i].StartTime.TotalMilliseconds;
            if (duration > LongLineMs)
            {
                longLines.Add(i);
            }
            else
            {
                byStart.Add((originals[i].StartTime.TotalMilliseconds, i));
                maxDuration = Math.Max(maxDuration, duration);
            }
        }

        byStart.Sort((a, b) => a.Start.CompareTo(b.Start));
        var sortedStarts = new double[byStart.Count];
        for (var k = 0; k < sortedStarts.Length; k++)
        {
            sortedStarts[k] = byStart[k].Start;
        }

        // Candidates in row order, and within a row in original order - the order the chain
        // search below relies on.
        var candidates = new List<(int Row, int Original, double Score)>();
        var rowCandidates = new List<(int Row, int Original, double Score)>();
        for (var p = 0; p < pendingRows.Count; p++)
        {
            var r = pendingRows[p];
            var offset = offsets[p];
            var start = rows[r].StartTime.TotalMilliseconds;
            var end = rows[r].EndTime.TotalMilliseconds;
            rowCandidates.Clear();

            void Consider(int i)
            {
                if (originalShape[i] != rowShape[r])
                {
                    return;
                }

                var score = PairScore(start, end,
                    originals[i].StartTime.TotalMilliseconds - offset,
                    originals[i].EndTime.TotalMilliseconds - offset);
                if (score > 0)
                {
                    rowCandidates.Add((r, i, score));
                }
            }

            var windowEnd = Math.Max(start, end) + offset + StartToleranceMs;
            for (var k = LowerBound(sortedStarts, Math.Min(start, end) + offset - StartToleranceMs - maxDuration);
                 k < sortedStarts.Length && sortedStarts[k] <= windowEnd;
                 k++)
            {
                Consider(byStart[k].Index);
            }

            foreach (var i in longLines)
            {
                Consider(i);
            }

            rowCandidates.Sort((a, b) => a.Original.CompareTo(b.Original));
            candidates.AddRange(rowCandidates);
        }

        foreach (var (row, index) in BestIncreasingChain(candidates, originals.Count))
        {
            result[row] = index;
            used[index] = true;
        }

        return result;
    }

    // Start within this of each other (and end within EndToleranceMs) counts as the same line.
    private const double StartToleranceMs = 250;
    private const double EndToleranceMs = 500;

    // Lines longer than this are not looked up by start time but checked against every row.
    private const double LongLineMs = 60_000;

    /// <summary>
    /// How well an original line (times already offset-corrected) fits a row, or 0 when it does
    /// not qualify at all. A line qualifies when its start and end are close to the row's, or when
    /// either one's middle falls inside the other - the same lines the old matching passes would
    /// accept. Close start and end weigh most, then a close start alone - when the translator
    /// merged two lines, the row's text begins with the line that starts with it - then how much
    /// the two overlap, and a closer start breaks the remaining ties.
    /// </summary>
    private static double PairScore(double rowStart, double rowEnd, double start, double end)
    {
        var close = Math.Abs(rowStart - start) < StartToleranceMs && Math.Abs(rowEnd - end) < EndToleranceMs;
        var rowMiddle = (rowStart + rowEnd) / 2.0;
        var middle = (start + end) / 2.0;
        var middleInside = (start <= rowMiddle && end >= rowMiddle) || (rowStart <= middle && rowEnd >= middle);
        if (!close && !middleInside)
        {
            return 0;
        }

        var overlap = Math.Max(0, Math.Min(rowEnd, end) - Math.Max(rowStart, start));
        var union = Math.Max(rowEnd, end) - Math.Min(rowStart, start);
        var overlapRatio = union > 0 ? overlap / union : 1.0;
        var startClose = Math.Abs(rowStart - start) < StartToleranceMs ? 0.5 : 0.0;
        var startPenalty = Math.Min(Math.Abs(rowStart - start), 10_000) / 100_000.0;
        return (close ? 2.0 : 1.0) + startClose + overlapRatio - startPenalty;
    }

    /// <summary>
    /// The highest-scoring set of candidate pairs in which both the row and the original index
    /// strictly increase - no two rows share a line and no two pairs cross. Candidates must be
    /// ordered by row. A Fenwick tree over the original index keeps it O(P log N).
    /// </summary>
    private static List<(int Row, int Original)> BestIncreasingChain(List<(int Row, int Original, double Score)> candidates, int originalCount)
    {
        var chosen = new List<(int Row, int Original)>();
        if (candidates.Count == 0)
        {
            return chosen;
        }

        var treeValue = new double[originalCount + 1];
        var treeIndex = new int[originalCount + 1];
        for (var k = 0; k < treeIndex.Length; k++)
        {
            treeIndex[k] = -1;
        }

        var best = new double[candidates.Count];
        var previous = new int[candidates.Count];

        var c = 0;
        while (c < candidates.Count)
        {
            // All candidates of one row are scored against earlier rows only, then published,
            // so a row can never be chained to itself.
            var rowEnd = c;
            while (rowEnd < candidates.Count && candidates[rowEnd].Row == candidates[c].Row)
            {
                rowEnd++;
            }

            for (var k = c; k < rowEnd; k++)
            {
                var (value, index) = Query(treeValue, treeIndex, candidates[k].Original); // originals < this one
                best[k] = value + candidates[k].Score;
                previous[k] = index;
            }

            for (var k = c; k < rowEnd; k++)
            {
                Update(treeValue, treeIndex, candidates[k].Original + 1, best[k], k);
            }

            c = rowEnd;
        }

        var last = 0;
        for (var k = 1; k < candidates.Count; k++)
        {
            if (best[k] > best[last])
            {
                last = k;
            }
        }

        for (var k = last; k >= 0; k = previous[k])
        {
            chosen.Add((candidates[k].Row, candidates[k].Original));
        }

        chosen.Reverse();
        return chosen;
    }

    // Prefix maximum over positions 1..count (original indices 0..count-1).
    private static (double Value, int Index) Query(double[] treeValue, int[] treeIndex, int count)
    {
        var value = 0.0;
        var index = -1;
        for (var p = count; p > 0; p -= p & -p)
        {
            if (treeIndex[p] >= 0 && treeValue[p] > value)
            {
                value = treeValue[p];
                index = treeIndex[p];
            }
        }

        return (value, index);
    }

    private static void Update(double[] treeValue, int[] treeIndex, int position, double value, int index)
    {
        for (var p = position; p < treeValue.Length; p += p & -p)
        {
            if (treeIndex[p] < 0 || value > treeValue[p])
            {
                treeValue[p] = value;
                treeIndex[p] = index;
            }
        }
    }

    // How far to look for an offset, how many rows around a row it is measured over, and how much
    // of them has to agree on it.
    private const double MaxOffsetMs = 10_000;
    private const double OffsetBinMs = 100;
    private const int OffsetWindowRows = 20; // on each side
    private const int MinOffsetSupport = 5;
    private const int NearZeroBins = 2; // window centres within 200 ms: absorbed by the start tolerance

    /// <summary>
    /// For each of <paramref name="rowIndices"/>: how many milliseconds the original runs later
    /// than the working rows around it, or 0 when there is no clear offset there.
    /// </summary>
    /// <remarks>
    /// Every row votes for the start differences to the original lines near it. Where the original
    /// is offset, the rows around a row share one difference while the unrelated neighbours
    /// scatter, so the most-voted difference over a window of nearby rows is the local offset. It
    /// only counts when at least half of the window agrees on it and it clearly beats "no offset"
    /// - a dense subtitle always has some line near every row by chance. Offsets small enough for
    /// the start tolerance to absorb are left at 0.
    /// </remarks>
    private static double[] EstimateOffsetsMs(IReadOnlyList<Paragraph> rows, List<int> rowIndices, List<Paragraph> originals, List<int> originalIndices)
    {
        var offsets = new double[rowIndices.Count];
        if (rowIndices.Count < MinOffsetSupport || originalIndices.Count < MinOffsetSupport)
        {
            return offsets;
        }

        var starts = new double[originalIndices.Count];
        for (var k = 0; k < starts.Length; k++)
        {
            starts[k] = originals[originalIndices[k]].StartTime.TotalMilliseconds;
        }

        Array.Sort(starts);

        // Each row's votes: one per bin, with the exact difference kept for the final average.
        var binCount = (int)(2 * MaxOffsetMs / OffsetBinMs) + 1;
        var zeroBin = binCount / 2;
        var rowVotes = new List<(int Bin, double Delta)>[rowIndices.Count];
        var seen = new HashSet<int>();
        for (var p = 0; p < rowIndices.Count; p++)
        {
            var rowStart = rows[rowIndices[p]].StartTime.TotalMilliseconds;
            var votes = new List<(int Bin, double Delta)>();
            seen.Clear();
            for (var k = LowerBound(starts, rowStart - MaxOffsetMs); k < starts.Length && starts[k] <= rowStart + MaxOffsetMs; k++)
            {
                var delta = starts[k] - rowStart;
                var bin = (int)Math.Round(delta / OffsetBinMs) + zeroBin;
                if (bin >= 0 && bin < binCount && seen.Add(bin))
                {
                    votes.Add((bin, delta));
                }
            }

            rowVotes[p] = votes;
        }

        // Slide a window of rows along, keeping its histogram up to date.
        var count = new int[binCount];
        var sum = new double[binCount];
        var windowRows = 0;
        var nextIn = 0;
        var nextOut = 0;
        for (var p = 0; p < rowIndices.Count; p++)
        {
            for (; nextIn < rowIndices.Count && nextIn <= p + OffsetWindowRows; nextIn++)
            {
                foreach (var (bin, delta) in rowVotes[nextIn])
                {
                    count[bin]++;
                    sum[bin] += delta;
                }

                windowRows++;
            }

            for (; nextOut < p - OffsetWindowRows; nextOut++)
            {
                foreach (var (bin, delta) in rowVotes[nextOut])
                {
                    count[bin]--;
                    sum[bin] -= delta;
                }

                windowRows--;
            }

            if (windowRows < MinOffsetSupport)
            {
                continue;
            }

            // The best window of three neighbouring bins, so an offset on a bin edge is not split.
            // Evenly spaced lines make the neighbours' differences score as well as the real one,
            // so a tie goes to the smaller offset. "No offset" is the best window the start
            // tolerance absorbs anyway.
            var bestBin = -1;
            var bestVotes = 0;
            var nearZeroVotes = 0;
            for (var b = 1; b < binCount - 1; b++)
            {
                var votes = count[b - 1] + count[b] + count[b + 1];
                if (Math.Abs(b - zeroBin) <= NearZeroBins)
                {
                    nearZeroVotes = Math.Max(nearZeroVotes, votes);
                }
                else if (votes > bestVotes || (votes == bestVotes && votes > 0 && Math.Abs(b - zeroBin) < Math.Abs(bestBin - zeroBin)))
                {
                    bestVotes = votes;
                    bestBin = b;
                }
            }

            if (bestBin < 0 ||
                bestVotes < MinOffsetSupport ||
                bestVotes * 2 < windowRows ||
                bestVotes - nearZeroVotes < Math.Max(MinOffsetSupport, windowRows * 0.4))
            {
                continue;
            }

            var offset = (sum[bestBin - 1] + sum[bestBin] + sum[bestBin + 1]) / bestVotes;
            offsets[p] = Math.Abs(offset) < StartToleranceMs ? 0 : offset;
        }

        return offsets;
    }

    private static int LowerBound(double[] sorted, double value)
    {
        int lo = 0, hi = sorted.Length;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (sorted[mid] < value)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }

        return lo;
    }
}
