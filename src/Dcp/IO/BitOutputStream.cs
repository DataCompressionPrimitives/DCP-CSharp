using System;
using System.Collections.Generic;
using Dcp.Bits;

namespace Dcp.IO
{
    /// <summary>
    /// Base class for bit output streams, providing byte and bit helper operations.
    /// </summary>
    public abstract class BitOutputStream : IBitOutputStream
    {
        /// <inheritdoc />
        public abstract void WriteBit(Bit bit);

        /// <inheritdoc />
        public virtual void WriteByte(byte value)
        {
            for (int bitIndex = DcpConstants.BitsInAByte - 1; bitIndex >= 0; bitIndex--)
            {
                WriteBit(((value >> bitIndex) & 1) != 0 ? Bit.True : Bit.False);
            }
        }

        /// <inheritdoc />
        public virtual void WriteBytes(byte[] data, int offset, int length)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (offset < 0 || length < 0 || offset > data.Length - length)
            {
                throw new ArgumentOutOfRangeException(nameof(offset), "Invalid write range.");
            }

            for (int index = 0; index < length; index++)
            {
                WriteByte(data[offset + index]);
            }
        }

        /// <inheritdoc />
        public virtual void WriteBits(IEnumerable<Bit> bits)
        {
            if (bits == null)
            {
                throw new ArgumentNullException(nameof(bits));
            }

            foreach (Bit bit in bits)
            {
                WriteBit(bit);
            }
        }

        /// <inheritdoc />
        public abstract void FlushBits();

        /// <inheritdoc />
        public virtual BitStreamMetrics Metrics
        {
            get { return BitStreamMetrics.Empty; }
        }

        /// <inheritdoc />
        public virtual void Dispose()
        {
            FlushBits();
            GC.SuppressFinalize(this);
        }
    }
}
