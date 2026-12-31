using System;
using System.IO;
using Dcp.Bits;

namespace Dcp.IO
{
    /// <summary>
    /// In-memory bit input stream backed directly by a byte array.
    /// </summary>
    public sealed class ByteArrayBitInputStream : BitInputStream
    {
        private const int FirstBit = 128;
        private const int LastBit = 1;

        private readonly byte[] data;
        private readonly int end;
        private readonly BitStreamMetrics counters = new BitStreamMetrics();
        private int position;
        private int mask = FirstBit;
        private int current;

        /// <summary>Creates a reader over the full array.</summary>
        public ByteArrayBitInputStream(byte[] data)
            : this(data, 0, data == null ? 0 : data.Length)
        {
        }

        /// <summary>Creates a reader over the given array range.</summary>
        public ByteArrayBitInputStream(byte[] data, int offset, int length)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (offset < 0 || length < 0 || offset > data.Length - length)
            {
                throw new ArgumentOutOfRangeException(nameof(offset), "Invalid data range.");
            }

            this.data = data;
            position = offset;
            end = offset + length;
        }

        /// <inheritdoc />
        public override Bit ReadBit()
        {
            counters.RecordBitRead();
            if (mask == FirstBit)
            {
                if (position >= end)
                {
                    throw new EndOfStreamException("No more bytes to read.");
                }

                current = data[position++];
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
                if (position >= end)
                {
                    throw new EndOfStreamException("No more bytes to read.");
                }

                byte value = data[position++];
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

            if (position > end - length)
            {
                throw new EndOfStreamException("No more bytes to read.");
            }

            Buffer.BlockCopy(data, position, destination, offset, length);
            position += length;
            counters.RecordBytesRead(length);
        }

        /// <summary>The number of unread whole bytes remaining.</summary>
        public int Available
        {
            get { return end - position; }
        }

        /// <inheritdoc />
        public override BitStreamMetrics Metrics
        {
            get { return counters; }
        }
    }
}
