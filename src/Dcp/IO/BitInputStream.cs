using System;
using Dcp.Bits;

namespace Dcp.IO
{
    /// <summary>
    /// Base class for bit input streams, providing byte and bit helper operations.
    /// </summary>
    public abstract class BitInputStream : IBitInputStream
    {
        /// <inheritdoc />
        public abstract Bit ReadBit();

        /// <inheritdoc />
        public virtual byte ReadByte()
        {
            int value = 0;
            for (int bitIndex = 0; bitIndex < DcpConstants.BitsInAByte; bitIndex++)
            {
                value = (value << 1) | ReadBit().IntValue;
            }

            return (byte)value;
        }

        /// <inheritdoc />
        public virtual void ReadBytes(byte[] destination, int offset, int length)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (offset < 0 || length < 0 || offset > destination.Length - length)
            {
                throw new ArgumentOutOfRangeException(nameof(offset), "Invalid read range.");
            }

            for (int index = 0; index < length; index++)
            {
                destination[offset + index] = ReadByte();
            }
        }

        /// <inheritdoc />
        public virtual Bit[] ReadBits(int count)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            Bit[] result = new Bit[count];
            for (int index = 0; index < count; index++)
            {
                result[index] = ReadBit();
            }

            return result;
        }

        /// <inheritdoc />
        public virtual void SkipBits(int count)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            for (int index = 0; index < count; index++)
            {
                ReadBit();
            }
        }

        /// <inheritdoc />
        public virtual BitStreamMetrics Metrics
        {
            get { return BitStreamMetrics.Empty; }
        }
    }
}
