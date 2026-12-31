using System;
using System.IO;
using Dcp.Bits;

namespace Dcp.IO
{
    /// <summary>
    /// Buffered bit output stream over a <see cref="Stream"/> with aligned byte fast paths.
    /// </summary>
    public sealed class StreamBitOutputStream : BitOutputStream
    {
        private const int FirstBit = 128;
        private const int LastBit = 1;

        private readonly Stream stream;
        private readonly bool leaveOpen;
        private readonly byte[] buffer;
        private readonly BitStreamMetrics counters = new BitStreamMetrics();
        private int bufferPosition;
        private int mask = FirstBit;
        private int current;

        /// <summary>Creates a writer over the given stream.</summary>
        public StreamBitOutputStream(Stream stream, int bufferSize = 8192, bool leaveOpen = false)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            if (!stream.CanWrite)
            {
                throw new ArgumentException("Stream must be writable.", nameof(stream));
            }

            if (bufferSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(bufferSize));
            }

            this.stream = stream;
            this.leaveOpen = leaveOpen;
            buffer = new byte[bufferSize];
        }

        /// <inheritdoc />
        public override void WriteBit(Bit bit)
        {
            counters.RecordBitWrite();
            if (bit.Value)
            {
                current |= mask;
            }

            if (mask != LastBit)
            {
                mask >>= 1;
            }
            else
            {
                WriteStreamByte((byte)current);
                mask = FirstBit;
                current = 0;
            }
        }

        /// <inheritdoc />
        public override void WriteByte(byte value)
        {
            if (mask == FirstBit)
            {
                WriteStreamByte(value);
                counters.RecordByteWrite();
                return;
            }

            base.WriteByte(value);
        }

        /// <inheritdoc />
        public override void WriteBytes(byte[] data, int offset, int length)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (offset < 0 || length < 0 || offset > data.Length - length)
            {
                throw new ArgumentOutOfRangeException(nameof(offset), "Invalid write range.");
            }

            if (mask != FirstBit)
            {
                base.WriteBytes(data, offset, length);
                return;
            }

            int remaining = length;
            int dataOffset = offset;
            while (remaining > 0)
            {
                if (bufferPosition >= buffer.Length)
                {
                    FlushBuffer();
                }

                int chunk = Math.Min(remaining, buffer.Length - bufferPosition);
                Buffer.BlockCopy(data, dataOffset, buffer, bufferPosition, chunk);
                bufferPosition += chunk;
                dataOffset += chunk;
                remaining -= chunk;
                counters.RecordBytesWritten(chunk);
            }
        }

        /// <inheritdoc />
        public override void FlushBits()
        {
            if (mask != FirstBit)
            {
                WriteStreamByte((byte)current);
                mask = FirstBit;
                current = 0;
            }

            FlushBuffer();
            counters.RecordFlush();
        }

        /// <inheritdoc />
        public override BitStreamMetrics Metrics
        {
            get { return counters; }
        }

        /// <summary>Flushes buffered data and optionally disposes the underlying stream.</summary>
        public override void Dispose()
        {
            FlushBits();
            if (!leaveOpen)
            {
                stream.Dispose();
            }

            GC.SuppressFinalize(this);
        }

        private void WriteStreamByte(byte value)
        {
            if (bufferPosition >= buffer.Length)
            {
                FlushBuffer();
            }

            buffer[bufferPosition++] = value;
        }

        private void FlushBuffer()
        {
            int offset = 0;
            while (offset < bufferPosition)
            {
                stream.Write(buffer, offset, bufferPosition - offset);
                offset = bufferPosition;
            }

            bufferPosition = 0;
        }
    }
}
