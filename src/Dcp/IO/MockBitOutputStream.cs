using System;
using System.Text;
using Dcp.Bits;

namespace Dcp.IO
{
    /// <summary>
    /// Bit output stream recording written bits as a string.
    /// </summary>
    public sealed class MockBitOutputStream : BitOutputStream
    {
        private readonly StringBuilder bits = new StringBuilder();

        /// <summary>Creates an empty recording stream.</summary>
        public MockBitOutputStream()
        {
        }

        /// <inheritdoc />
        public override void WriteBit(Bit bit)
        {
            bits.Append(bit.Value ? '1' : '0');
        }

        /// <inheritdoc />
        public override void FlushBits()
        {
            int remainder = bits.Length % DcpConstants.BitsInAByte;
            if (remainder == 0)
            {
                return;
            }

            int padding = DcpConstants.BitsInAByte - remainder;
            for (int index = 0; index < padding; index++)
            {
                WriteBit(Bit.False);
            }
        }

        /// <summary>The number of bits currently recorded.</summary>
        public int Length
        {
            get { return bits.Length; }
        }

        /// <summary>Returns the recorded bits as a string.</summary>
        public string ToBitString()
        {
            return bits.ToString();
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return ToBitString();
        }
    }
}
