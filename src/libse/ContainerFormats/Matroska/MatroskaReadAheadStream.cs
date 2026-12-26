using System;
using System.IO;
using System.Threading.Tasks;

namespace Nikse.SubtitleEdit.Core.ContainerFormats.Matroska
{
    // One asynchronous read overlaps parsing of the current page. Random recovery seeks drain
    // obsolete reads before seeking on the same handle. The indexed reader uses its own stream.
    internal sealed class MatroskaReadAheadStream : Stream
    {
        private const int PageSize = 1024 * 1024;
        private readonly Stream _file;
        private byte[] _current = new byte[PageSize];
        private byte[] _next = new byte[PageSize];
        private long _start = -1;
        private int _length;
        private long _nextStart;
        private Task<int> _pending;

        internal MatroskaReadAheadStream(Stream file)
        {
            _file = file;
            Length = file.Length;
        }

        public override long Length { get; }
        public override long Position { get; set; }
        public override bool CanSeek => true;
        public override bool CanRead => true;
        public override bool CanWrite => false;

        private async Task<int> ReadPageAsync(byte[] page, long offset)
        {
            var count = (int)Math.Min(PageSize, Length - offset);
            var total = 0;
            while (total < count)
            {
                var read = await _file.ReadAsync(page, total, count - total).ConfigureAwait(false);
                if (read == 0) break;
                total += read;
            }

            return total;
        }

        private bool Fill()
        {
            if (Position < 0 || Position >= Length) return false;
            if (Position >= _start && Position - _start < _length) return true;

            if (_pending == null || Position < _nextStart || Position - _nextStart >= PageSize)
            {
                Drain();
                _nextStart = Position;
                _file.Position = Position;
                _pending = ReadPageAsync(_next, Position);
            }

            var requested = _pending;
            _pending = null;
            _length = requested.GetAwaiter().GetResult();
            _start = _nextStart;
            var oldPage = _current;
            _current = _next;
            _next = oldPage;
            _nextStart += _length;
            if (_length == PageSize && _nextStart < Length) _pending = ReadPageAsync(_next, _nextStart);
            return Position - _start < _length;
        }

        private void Drain()
        {
            if (_pending == null) return;
            try
            {
                _pending.GetAwaiter().GetResult();
            }
            catch (IOException)
            {
                // A failed speculative read only matters if its page is requested.
            }
            finally
            {
                _pending = null;
            }
        }

        public override int ReadByte() => Fill() ? _current[Position++ - _start] : -1;

        public override int Read(byte[] buffer, int offset, int count)
        {
            var total = 0;
            while (total < count && Fill())
            {
                var index = (int)(Position - _start);
                var part = Math.Min(count - total, _length - index);
                Buffer.BlockCopy(_current, index, buffer, offset + total, part);
                Position += part;
                total += part;
            }

            return total;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            var position = origin switch
            {
                SeekOrigin.Begin => offset,
                SeekOrigin.Current => Position + offset,
                SeekOrigin.End => Length + offset,
                _ => throw new ArgumentOutOfRangeException(nameof(origin)),
            };
            if (position < 0) throw new IOException("Cannot seek before the beginning of the file.");
            return Position = position;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { Drain(); }
                finally { _file.Dispose(); }
            }

            base.Dispose(disposing);
        }

        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
