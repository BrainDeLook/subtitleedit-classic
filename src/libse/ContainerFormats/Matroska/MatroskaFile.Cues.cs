using Nikse.SubtitleEdit.Core.ContainerFormats.Ebml;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Nikse.SubtitleEdit.Core.ContainerFormats.Matroska
{
    public sealed partial class MatroskaFile
    {
        private void ReadSeekHead(Element head)
        {
            if (head.DataSize > 65536) return;
            try
            {
                var end = _segmentElement.EndPosition;
                foreach (var entry in Children(head, ElementId.Seek))
                {
                    long id = 0, offset = -1;
                    foreach (var field in Children(entry))
                    {
                        if (field.Id == ElementId.SeekId) id = IndexNumber(field);
                        if (field.Id == ElementId.SeekPosition) offset = IndexNumber(field);
                    }

                    if (offset < 0 || offset >= end - _segmentElement.DataPosition) continue;
                    if (id == (long)ElementId.SeekHead) _linkedSeekHead = _segmentElement.DataPosition + offset;
                    if (id == (long)ElementId.Tags) _tagsOffset = _segmentElement.DataPosition + offset;
                    if (id == (long)ElementId.Cues) _cuesOffset = _segmentElement.DataPosition + offset;
                }
            }
            catch (InvalidDataException)
            {
                _linkedSeekHead = _tagsOffset = _cuesOffset = -1;
            }
        }

        // Cues are a seek index, not necessarily a complete list of subtitles. Only use
        // them when independent per-track statistics agree, and verify every target.
        private bool TryReadSubtitleCues(LoadMatroskaCallback progress)
        {
            if (_tracks == null)
            {
                return false;
            }

            try
            {
                var end = Math.Min(_stream.Length, _segmentElement.EndPosition);
                // Follow at most one link, and only if the first directory was incomplete.
                if ((_tagsOffset < 0 || _cuesOffset < 0) && _linkedSeekHead >= 0)
                {
                    ReadSeekHead(IndexElement(_linkedSeekHead, end, ElementId.SeekHead));
                }

                if (_tagsOffset < 0 || _cuesOffset < 0) return false;
                var tags = IndexElement(_tagsOffset, end, ElementId.Tags);
                var counts = ReadFrameCounts(tags);
                var remaining = new Dictionary<int, long>();
                foreach (var track in _tracks)
                {
                    if (!track.IsSubtitle || !_subtitleRip.ContainsKey(track.TrackNumber)) continue;
                    if (track.TrackUid == 0 || !counts.TryGetValue(track.TrackUid, out var count) || count <= 0)
                    {
                        return false;
                    }

                    remaining[track.TrackNumber] = count;
                }

                if (remaining.Count != _subtitleRip.Count) return false;
                var positions = ReadCuePositions(IndexElement(_cuesOffset, end, ElementId.Cues), end, remaining);
                foreach (var count in remaining.Values)
                {
                    if (count != 0) return false;
                }

                return ReadIndexedBlocks(positions, end, progress);
            }
            catch (InvalidDataException)
            {
                // A stale or damaged index must not leave partial results in the cache.
                return false;
            }
        }

        private List<(long Cluster, long Relative, int Track, long Time)> ReadCuePositions(
            Element cues, long end, Dictionary<int, long> remaining)
        {
            // Statistics are untrusted. Bound the initial reservation by both the
            // index size and a fixed limit, even if a tag claims billions of frames.
            var capacity = 0;
            var limit = (int)Math.Min(65536, cues.DataSize / 8);
            foreach (var frames in remaining.Values)
            {
                capacity += (int)Math.Min(frames, limit - capacity);
            }

            var positions = new List<(long, long, int, long)>(capacity);
            foreach (var point in Children(cues, ElementId.CuePoint))
            {
                long time = -1;
                foreach (var field in Children(point))
                {
                    if (field.Id == ElementId.CueTime) time = IndexNumber(field);
                    if (field.Id != ElementId.CueTrackPositions) continue;

                    long track = -1, cluster = -1, relative = -1, count = -1;
                    foreach (var pos in Children(field))
                    {
                        if (pos.Id == ElementId.CueTrack)
                        {
                            track = IndexNumber(pos);
                            // Most points index video. Jump to the next position
                            // without decoding its cluster offset and other fields.
                            if (track <= 0 || track > int.MaxValue || !remaining.TryGetValue((int)track, out count))
                            {
                                track = -1;
                                break;
                            }
                        }
                        if (pos.Id == ElementId.CueClusterPosition) cluster = IndexNumber(pos);
                        if (pos.Id == ElementId.CueRelativePosition) relative = IndexNumber(pos);
                    }

                    if (track < 0) continue;
                    if (time < 0 || cluster < 0 || cluster >= end - _segmentElement.DataPosition ||
                        relative < 0 || count == 0)
                    {
                        throw new InvalidDataException();
                    }

                    remaining[(int)track] = count - 1;
                    positions.Add((_segmentElement.DataPosition + cluster, relative, (int)track, time));
                }
            }

            return positions;
        }

        private bool ReadIndexedBlocks(List<(long Cluster, long Relative, int Track, long Time)> positions,
            long end, LoadMatroskaCallback progress)
        {
            // Preserve file order even if cue times overlap. Share the cluster header across tracks.
            positions.Sort((a, b) => a.Cluster != b.Cluster ? a.Cluster.CompareTo(b.Cluster) : a.Relative.CompareTo(b.Relative));
            long previous = -1, timestamp = 0, lastEnd = 0;
            Element clusterElement = default;
            foreach (var cue in positions)
            {
                if (cue.Cluster != previous)
                {
                    clusterElement = IndexElement(cue.Cluster, end, ElementId.Cluster);
                    var stamp = IndexElement(clusterElement.DataPosition, clusterElement.EndPosition);
                    while (stamp.Id == ElementId.Crc32 || stamp.Id == ElementId.Void)
                    {
                        stamp = IndexElement(stamp.EndPosition, clusterElement.EndPosition);
                    }

                    if (stamp.Id != ElementId.Timecode) return false;
                    timestamp = IndexNumber(stamp);
                    if (timestamp < 0) return false;
                    previous = cue.Cluster;
                    progress?.Invoke(previous, end);
                }

                if (cue.Relative >= clusterElement.DataSize) return false;
                var offset = clusterElement.DataPosition + cue.Relative;
                if (offset < lastEnd) return false;
                var block = IndexElement(offset, clusterElement.EndPosition);
                if (block.DataSize > 16 * 1024 * 1024) return false;
                var subtitles = _subtitleRip[cue.Track];
                var before = subtitles.Count;
                if (block.Id == ElementId.BlockGroup)
                {
                    ReadBlockGroupElement(block, timestamp);
                }
                else if (block.Id == ElementId.SimpleBlock)
                {
                    ReadSubtitleBlock(block, timestamp);
                }
                else
                {
                    return false;
                }

                if (subtitles.Count != before + 1 ||
                    subtitles[before].Start != (long)Math.Round(GetTimeScaledToMilliseconds(cue.Time)))
                {
                    return false;
                }

                lastEnd = block.EndPosition;
            }

            progress?.Invoke(end, end);
            return true;
        }

        private Dictionary<long, long> ReadFrameCounts(Element tags)
        {
            var counts = new Dictionary<long, long>();
            foreach (var tag in Children(tags, ElementId.Tag))
            {
                long uid = 0, frames = -1;
                foreach (var field in Children(tag))
                {
                    if (field.Id == ElementId.Targets)
                    {
                        foreach (var target in Children(field, ElementId.TagTrackUid))
                        {
                            if (uid != 0) throw new InvalidDataException();
                            uid = IndexNumber(target);
                        }
                    }
                    else if (field.Id == ElementId.SimpleTag)
                    {
                        string name = null, value = null;
                        foreach (var item in Children(field))
                        {
                            if (item.Id == ElementId.TagName && item.DataSize <= 32) name = ReadString((int)item.DataSize, Encoding.ASCII);
                            if (item.Id == ElementId.TagString && item.DataSize <= 256) value = ReadString((int)item.DataSize, Encoding.UTF8);
                        }

                        // A remux can preserve stale counts from a different writer.
                        if (name == "_STATISTICS_WRITING_APP" && (string.IsNullOrEmpty(value) || value != _writingApp))
                        {
                            throw new InvalidDataException();
                        }

                        if (name == "NUMBER_OF_FRAMES" && (frames != -1 ||
                            !long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out frames)))
                        {
                            throw new InvalidDataException();
                        }
                    }
                }

                if (uid != 0 && frames >= 0)
                {
                    if (counts.ContainsKey(uid)) throw new InvalidDataException();
                    counts.Add(uid, frames);
                }
            }

            return counts;
        }

        private long IndexNumber(Element field)
        {
            if (field.DataSize < 1 || field.DataSize > 8) throw new InvalidDataException();
            return unchecked((long)ReadUInt((int)field.DataSize));
        }

        private Element IndexElement(long offset, long end, ElementId expected = ElementId.None)
        {
            if (offset < 0 || offset >= end) throw new InvalidDataException();
            if (_stream.Position != offset) _stream.Seek(offset, SeekOrigin.Begin);
            var element = ReadElement();
            if (element == null || element.Id == ElementId.None || element.DataSize > end - element.DataPosition ||
                (expected != ElementId.None && element.Id != expected))
            {
                throw new InvalidDataException();
            }

            return element;
        }

        private IndexChildren Children(Element parent, ElementId filter = ElementId.None)
        {
            if (parent.DataSize > 16 * 1024 * 1024) throw new InvalidDataException();
            return new IndexChildren(this, parent, filter);
        }

        // A cue point can have several tracks. Avoid allocating an iterator for every
        // nested element, including the thousands of video cues we just skip.
        private struct IndexChildren
        {
            private readonly MatroskaFile _file;
            private readonly long _end;
            private readonly ElementId _filter;
            private long _offset;

            public IndexChildren(MatroskaFile file, Element parent, ElementId filter)
            {
                _file = file;
                _end = parent.EndPosition;
                _offset = parent.DataPosition;
                _filter = filter;
                Current = default;
            }

            public Element Current { get; private set; }
            public IndexChildren GetEnumerator() => this;

            public bool MoveNext()
            {
                while (_offset < _end)
                {
                    Current = _file.IndexElement(_offset, _end);
                    _offset = Current.EndPosition;
                    if (_filter == ElementId.None || Current.Id == _filter) return true;
                }

                return false;
            }
        }
    }
}
