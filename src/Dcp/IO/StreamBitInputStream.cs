using System;
using System.IO;
using Dcp.Bits;

namespace Dcp.IO
{
    /// <summary>
    /// Buffered bit input stream over a <see cref="Stream"/> with aligned byte fast paths.
    /// </summary>
    public sealed class StreamBitInputStream : BitInputStream, IDisposable
    {
        private const int FirstBit = 128;
        private const int LastBit = 1;

        private readonly Stream stream;
        private readonly bool leaveOpen;
        private readonly byte[] buffer;
        private readonly BitStreamMetrics counters = new BitStreamMetrics();
        private int bufferPosition;
        private int bufferLimit;
        private int mask = FirstBit;
        private int current;

        /// <summary>Creates a reader over the given stream.</summary>
        public StreamBitInputStream(Stream stream, int bufferSize = 8192, bool leaveOpen = false)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            if (!stream.CanRead)
            {
                throw new ArgumentException("Stream must be readable.", nameof(stream));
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
        public override Bit ReadBit()
        {
            counters.RecordBitRead();
            if (mask == FirstBit)
            {
                current = ReadStreamByte();
            }

            Bit result = (current & mask) != 0 ? Bit.True : Bit.False;
            if (mask != LastBit)
            {
                mask >>= 1;
            }
            else
            {
                mask = FirstBit;
            }

            return result;
        }

        /// <inheritdoc />
        public override byte ReadByte()
        {
            if (mask == FirstBit)
            {
                byte value = ReadStreamByte();
                counters.RecordByteRead();
                return value;
            }

            return base.ReadByte();
        }

        /// <inheritdoc />
        public override void ReadBytes(byte[] destination, int offset, int length)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (offset < 0 || length < 0 || offset > destination.Length - length)
            {
                throw new ArgumentOutOfRangeException(nameof(offset), "Invalid read range.");
            }

            if (mask != FirstBit)
            {
                base.ReadBytes(destination, offset, length);
                return;
            }

            int remaining = length;
            int destinationOffset = offset;
            while (remaining > 0)
            {
                if (bufferPosition >= bufferLimit)
                {
                    FillBuffer();
                }

                int chunk = Math.Min(remaining, bufferLimit - bufferPosition);
                Buffer.BlockCopy(buffer, bufferPosition, destination, destinationOffset, chunk);
                bufferPosition += chunk;
                destinationOffset += chunk;
                remaining -= chunk;
                counters.RecordBytesRead(chunk);
            }
        }

        /// <inheritdoc />
        public override BitStreamMetrics Metrics
        {
            get { return counters; }
        }

        /// <summary>Disposes the underlying stream unless configured to leave it open.</summary>
        public void Dispose()
        {
            if (!leaveOpen)
            {
                stream.Dispose();
            }
        }

        private byte ReadStreamByte()
        {
            if (bufferPosition >= bufferLimit)
            {
                FillBuffer();
            }

            return buffer[bufferPosition++];
        }

        private void FillBuffer()
        {
            int read = stream.Read(buffer, 0, buffer.Length);
            if (read <= 0)
            {
                throw new EndOfStreamException("Unable to read from stream.");
            }

            bufferPosition = 0;
            bufferLimit = read;
        }
    }
}
