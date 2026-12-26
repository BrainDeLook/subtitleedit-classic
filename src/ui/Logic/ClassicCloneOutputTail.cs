using Nikse.SubtitleEdit.Logic.ClassicMusic;
using System;
using System.IO;
using System.Numerics;

namespace Nikse.SubtitleEdit.Logic;

/// <summary>
/// Removes Higgs Audio v3's trailing hiss while retaining word-final consonants.
/// </summary>
/// <remarks>
/// Ported from Subtitle Edit v5.5.0-beta17. Spectral brightness distinguishes
/// a quiet final consonant from the lower-frequency noise before the end token.
/// </remarks>
public static class ClassicCloneOutputTail
{
    public const double FrameSeconds = 0.02;
    public const double SpeechBelowPeakDb = 30.0;
    public const double BrightBelowPeakDb = 42.0;
    public const double BrightCentroidHz = 3500.0;
    public const double HangoverSeconds = 0.08;
    public const double FadeSeconds = 0.04;

    /// <summary>
    /// How many sample frames of <paramref name="mono"/> to keep, or null when there is no tail
    /// to cut (no speech found, or the speech runs to within the hangover of the end).
    /// </summary>
    public static int? FindKeepLength(float[] mono, int sampleRate)
    {
        var frame = (int)(sampleRate * FrameSeconds);
        if (frame < 2 || mono.Length < frame)
        {
            return null;
        }

        var peak = 0f;
        foreach (var s in mono)
        {
            var a = Math.Abs(s);
            if (a > peak)
            {
                peak = a;
            }
        }

        if (peak <= 0f)
        {
            return null;
        }

        var peakDb = 20 * Math.Log10(peak);
        var frames = mono.Length / frame;
        for (var i = frames - 1; i >= 0; i--)
        {
            if (!IsSpeechFrame(mono, i * frame, frame, sampleRate, peakDb))
            {
                continue;
            }

            var keep = (i + 1) * frame + (int)(sampleRate * HangoverSeconds);
            return keep < mono.Length ? keep : null;
        }

        return null;
    }

    /// <summary>
    /// The clip without its trailing noise, the last <see cref="FadeSeconds"/> faded out; null
    /// when nothing is cut.
    /// </summary>
    public static MusicAudio? Trim(MusicAudio audio)
    {
        var keep = FindKeepLength(audio.ToMono(), audio.SampleRate);
        if (keep == null)
        {
            return null;
        }

        var channels = audio.Channels;
        var samples = new float[keep.Value * channels];
        Array.Copy(audio.Samples, samples, samples.Length);

        var fade = Math.Min(keep.Value, (int)(audio.SampleRate * FadeSeconds));
        for (var f = 0; f < fade; f++)
        {
            var gain = 1f - (float)(f + 1) / fade;
            var baseIndex = (keep.Value - fade + f) * channels;
            for (var c = 0; c < channels; c++)
            {
                samples[baseIndex + c] *= gain;
            }
        }

        return new MusicAudio(audio.SampleRate, channels, samples);
    }

    /// <summary>
    /// Trims <paramref name="fileName"/> in place. Best effort: a file that cannot be read or
    /// written is left as it was.
    /// </summary>
    /// <returns>Milliseconds cut, 0 when nothing was.</returns>
    public static int TrimFile(string fileName)
    {
        var staging = fileName + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            var audio = MusicAudio.ReadWav(fileName);
            var trimmed = Trim(audio);
            if (trimmed == null)
            {
                return 0;
            }

            trimmed.WritePcm16Wav(staging);
            File.Replace(staging, fileName, null);
            return (int)Math.Round((audio.DurationSeconds - trimmed.DurationSeconds) * 1000);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                      error is InvalidDataException || error is NotSupportedException)
        {
            System.Diagnostics.Debug.WriteLine(error);
            return 0;
        }
        finally
        {
            if (File.Exists(staging))
            {
                File.Delete(staging);
            }
        }
    }

    private static bool IsSpeechFrame(float[] mono, int start, int length, int sampleRate, double peakDb)
    {
        var sum = 0.0;
        for (var i = 0; i < length; i++)
        {
            var s = mono[start + i];
            sum += s * s;
        }

        var levelDb = 20 * Math.Log10(Math.Sqrt(sum / length) + 1e-9) - peakDb;
        if (levelDb >= -SpeechBelowPeakDb)
        {
            return true;
        }

        return levelDb >= -BrightBelowPeakDb && SpectralCentroidHz(mono, start, length, sampleRate) >= BrightCentroidHz;
    }

    /// <summary>Magnitude-weighted mean frequency of one Hann-windowed frame.</summary>
    internal static double SpectralCentroidHz(float[] mono, int start, int length, int sampleRate)
    {
        var size = 1;
        while (size < length)
        {
            size <<= 1;
        }

        var buffer = new Complex[size];
        for (var i = 0; i < length; i++)
        {
            var window = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (length - 1));
            buffer[i] = new Complex(mono[start + i] * window, 0);
        }

        Fft(buffer);

        double weighted = 0, total = 0;
        for (var k = 0; k <= size / 2; k++)
        {
            var magnitude = buffer[k].Magnitude;
            weighted += magnitude * k * sampleRate / size;
            total += magnitude;
        }

        return total > 0 ? weighted / total : 0;
    }

    private static void Fft(Complex[] data)
    {
        var n = data.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            var bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1)
            {
                j ^= bit;
            }

            j ^= bit;
            if (i < j)
            {
                (data[i], data[j]) = (data[j], data[i]);
            }
        }

        for (var len = 2; len <= n; len <<= 1)
        {
            var angle = -2 * Math.PI / len;
            var wLen = new Complex(Math.Cos(angle), Math.Sin(angle));
            for (var i = 0; i < n; i += len)
            {
                var w = Complex.One;
                for (var j = 0; j < len / 2; j++)
                {
                    var u = data[i + j];
                    var v = data[i + j + len / 2] * w;
                    data[i + j] = u + v;
                    data[i + j + len / 2] = u - v;
                    w *= wLen;
                }
            }
        }
    }
}
