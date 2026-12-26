using System;

using System.Collections.Generic;
using System.IO;

namespace Nikse.SubtitleEdit.Core.VobSub
{
    public class SpHeader
    {
        public const int SpHeaderLength = 14;

        public string Identifier { get; private set; }
        public TimeSpan StartTime { get; private set; }
        public int NextBlockPosition { get; private set; }
        public int ControlSequencePosition { get; private set; }
        public SubPicture Picture { get; private set; }

        public SpHeader(byte[] buffer)
        {
            Identifier = System.Text.Encoding.ASCII.GetString(buffer, 0, 2);
            int startMilliseconds = (int)Math.Round(Helper.GetLittleEndian32(buffer, 2) / 90.0);
            StartTime = TimeSpan.FromMilliseconds(startMilliseconds);
            NextBlockPosition = Helper.GetEndianWord(buffer, 10) - 4;
            ControlSequencePosition = Helper.GetEndianWord(buffer, 12) - 4;
        }

        public SubPicture AddPicture(byte[] buffer)
        {
            Picture = new SubPicture(buffer, ControlSequencePosition, -4);
            return Picture;
        }

        public static List<SpHeader> ReadFile(string fileName)
        {
            var pictures = new List<SpHeader>();
            using (var reader = new BinaryReader(File.OpenRead(fileName)))
            {
                while (reader.BaseStream.Position < reader.BaseStream.Length)
                {
                    var buffer = reader.ReadBytes(SpHeaderLength);
                    if (buffer.Length != SpHeaderLength)
                    {
                        break;
                    }

                    if (buffer[0] != 'S' || buffer[1] != 'P')
                    {
                        reader.BaseStream.Seek(1 - SpHeaderLength, SeekOrigin.Current);
                        continue;
                    }

                    var header = new SpHeader(buffer);
                    if (header.NextBlockPosition <= 4 || header.ControlSequencePosition < 0 ||
                        header.ControlSequencePosition >= header.NextBlockPosition)
                    {
                        break;
                    }

                    var data = reader.ReadBytes(header.NextBlockPosition);
                    if (data.Length != header.NextBlockPosition)
                    {
                        break;
                    }

                    header.AddPicture(data);
                    pictures.Add(header);
                }
            }

            return pictures;
        }

    }
}
