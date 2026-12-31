using System;
using System.IO;
using Dcp.Bits;

namespace Dcp.IO
{
    /// <summary>
    /// Bit input stream backed by an in-memory test bit string.
    /// </summary>
    public sealed class MockBitInputStream : BitInputStream
    {
        private readonly string bitString;
        private int bitIndex;

        /// <summary>Creates a reader over a string of '0' and '1' characters.</summary>
        public MockBitInputStream(string bitString)
        {
            if (bitString == null)
            {
                throw new ArgumentNullException(nameof(bitString));
            }

            this.bitString = bitString;
        }

        /// <inheritdoc />
        public override Bit ReadBit()
        {
            if (bitIndex >= bitString.Length)
            {
                throw new EndOfStreamException("No more bits to read.");
            }

            char current = bitString[bitIndex++];
            if (current == '0')
            {
                return Bit.False;
            }

            if (current == '1')
            {
                return Bit.True;
            }

            throw new FormatException("Bit string may contain only '0' and '1'. Character: " + current);
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return bitString;
        }
    }
}
