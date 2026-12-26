using System;
using System.IO;
using System.Text;

namespace Nikse.SubtitleEdit.Logic
{

/// <summary>
/// Builds a 16-bit PCM wave file by adding short clips into a silent track at given start times,
/// in one pass over the output.
/// </summary>
/// <remarks>
/// Text to speech used to merge each line with an ffmpeg <c>amix</c> that read the whole
/// accumulated track and wrote a new full-length copy, so the work grew with lines × duration:
/// a 2-hour, 1,500-line project wrote terabytes to the temp folder and took hours (#16767).
/// Here the silent track is written once and each clip only touches its own region, so the
/// cost is the track length plus the clips' length. Overlapping clips are summed with clamping
/// to the 16-bit range, like <c>amix normalize=false</c> followed by the s16 encoder.
/// </remarks>
public sealed class PcmWaveMixer : IDisposable
{
    private const int HeaderSize = 44;
    private const int BytesPerSample = 2;

    private readonly FileStream _stream;
    private long _dataBytes;
    private bool _completed;

    public int SampleRate { get; }
    public int Channels { get; }
    public int BlockAlign => Channels * BytesPerSample;

    /// <summary>Creates <paramref name="fileName"/> as a silent track of <paramref name="durationSeconds"/>.</summary>
    public PcmWaveMixer(string fileName, int sampleRate, int channels, double durationSeconds)
    {
        if (sampleRate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate));
        }

        if (channels <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(channels));
        }

        SampleRate = sampleRate;
        Channels = channels;

        var frames = (long)Math.Round(Math.Max(0, durationSeconds) * sampleRate);
        _dataBytes = frames * BlockAlign;

        _stream = new FileStream(fileName, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1024 * 64);
        WriteHeader();

        // Extending the file zero-fills it, which is exactly the silent base track.
        _stream.SetLength(HeaderSize + _dataBytes);
    }

    /// <summary>Length of the track in seconds, including any growth from clips past the initial end.</summary>
    public double DurationSeconds => (double)_dataBytes / BlockAlign / SampleRate;

    /// <summary>
    /// Adds <paramref name="pcm"/> (interleaved 16-bit little-endian samples in this mixer's
    /// sample rate and channel count) to the track starting at <paramref name="startSeconds"/>.
    /// A clip running past the end extends the track; a negative start drops the clip's head.
    /// </summary>
    public void Mix(double startSeconds, byte[] pcm)
    {
        if (_completed) throw new ObjectDisposedException(nameof(PcmWaveMixer));

        // A trailing partial frame would shift every later frame's channels - drop it.
        var pcmLength = pcm.Length - pcm.Length % BlockAlign;
        var sourceOffset = 0;

        var startFrame = (long)Math.Round(startSeconds * SampleRate);
        if (startFrame < 0)
        {
            var skipBytes = -startFrame * BlockAlign;
            if (skipBytes >= pcmLength)
            {
                return;
            }

            sourceOffset = (int)skipBytes;
            pcmLength -= sourceOffset;
            startFrame = 0;
        }

        if (pcmLength == 0)
        {
            return;
        }

        var offset = startFrame * BlockAlign;
        // Past the current end the base is silence, which the fresh buffer already holds.
        var existing = new byte[pcmLength];
        if (offset < _dataBytes)
        {
            _stream.Position = HeaderSize + offset;
            var count = (int)Math.Min(pcmLength, _dataBytes - offset);
            var read = 0;
            while (read < count)
            {
                var size = _stream.Read(existing, read, count - read);
                if (size == 0) throw new EndOfStreamException();
                read += size;
            }
        }

        for (var i = 0; i < pcmLength; i += BytesPerSample)
        {
            var sample = sourceOffset + i;
            var sum = (short)(existing[i] | existing[i + 1] << 8) +
                      (short)(pcm[sample] | pcm[sample + 1] << 8);
            var clamped = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, sum));
            existing[i] = (byte)clamped;
            existing[i + 1] = (byte)(clamped >> 8);
        }

        if (offset > _dataBytes)
        {
            _stream.SetLength(HeaderSize + offset); // zero-filled gap up to the clip
        }

        _stream.Position = HeaderSize + offset;
        _stream.Write(existing, 0, existing.Length);
        _dataBytes = Math.Max(_dataBytes, offset + pcmLength);
    }

    /// <summary>Writes the final header sizes and closes the file.</summary>
    public void Complete()
    {
        if (_completed)
        {
            return;
        }

        WriteHeader();
        _stream.Flush();
        _stream.Dispose();
        _completed = true;
    }

    public void Dispose()
    {
        if (!_completed)
        {
            _stream.Dispose();
            _completed = true;
        }
    }

    private void WriteHeader()
    {
        // RIFF sizes are 32-bit; a track over ~4 GB (6.7 h of 44.1 kHz stereo) gets the max
        // value, which ffmpeg and most players read as "until end of file".
        var dataSize = (uint)Math.Min(_dataBytes, uint.MaxValue - HeaderSize);
        _stream.Position = 0;
        using (var writer = new BinaryWriter(_stream, Encoding.ASCII, true))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(dataSize + HeaderSize - 8);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((ushort)1);
            writer.Write((ushort)Channels);
            writer.Write(SampleRate);
            writer.Write(SampleRate * BlockAlign);
            writer.Write((ushort)BlockAlign);
            writer.Write((ushort)(BytesPerSample * 8));
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(dataSize);
        }
    }
}

}