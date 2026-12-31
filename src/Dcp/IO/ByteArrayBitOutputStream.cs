using System;
using System.IO;
using Dcp.Bits;

namespace Dcp.IO
{
    /// <summary>
    /// In-memory bit output stream backed directly by a growable byte array.
    /// </summary>
    public sealed class ByteArrayBitOutputStream : BitOutputStream
    {
        private const int FirstBit = 128;
        private const int LastBit = 1;

        private readonly BitStreamMetrics counters = new BitStreamMetrics();
        private byte[] buffer;
        private int byteLength;
        private int mask = FirstBit;
        private int current;

        /// <summary>Creates a writer with the default initial capacity.</summary>
        public ByteArrayBitOutputStream()
            : this(256)
        {
        }

        /// <summary>Creates a writer with the given initial capacity.</summary>
        public ByteArrayBitOutputStream(int initialCapacity)
        {
            buffer = new byte[initialCapacity > 0 ? initialCapacity : 256];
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
                AppendByte((byte)current);
                mask = FirstBit;
                current = 0;
            }
        }

        /// <inheritdoc />
        public override void WriteByte(byte value)
        {
            if (mask == FirstBit)
            {
                AppendByte(value);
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

            EnsureCapacity(byteLength + length);
            Buffer.BlockCopy(data, offset, buffer, byteLength, length);
            byteLength += length;
            counters.RecordBytesWritten(length);
        }

        /// <inheritdoc />
        public override void FlushBits()
        {
            if (mask != FirstBit)
            {
                AppendByte((byte)current);
                mask = FirstBit;
                current = 0;
            }

            counters.RecordFlush();
        }

        /// <summary>The number of complete bytes written.</summary>
        public int Size
        {
            get { return byteLength; }
        }

        /// <summary>Returns a copy of the written bytes, flushing any partial byte.</summary>
        public byte[] ToByteArray()
        {
            if (mask != FirstBit)
            {
                FlushBits();
            }

            byte[] result = new byte[byteLength];
            Buffer.BlockCopy(buffer, 0, result, 0, byteLength);
            return result;
        }

        /// <inheritdoc />
        public override BitStreamMetrics Metrics
        {
            get { return counters; }
        }

        private void AppendByte(byte value)
        {
            EnsureCapacity(byteLength + 1);
            buffer[byteLength++] = value;
        }

        private void EnsureCapacity(int required)
        {
            if (required <= buffer.Length)
            {
                return;
            }

            int newLength = buffer.Length;
            while (newLength < required)
            {
                newLength *= 2;
            }

            byte[] next = new byte[newLength];
            Buffer.BlockCopy(buffer, 0, next, 0, byteLength);
            buffer = next;
        }
    }
}
