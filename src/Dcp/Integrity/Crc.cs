using System;

namespace Dcp.Integrity
{
    /// <summary>Immutable configurable CRC engine for widths 1 through 32 bits.</summary>
    public sealed class Crc
    {
        private readonly int widthValue;
        private readonly uint polynomialValue;
        private readonly uint initialValueValue;
        private readonly bool reflectInputValue;
        private readonly bool reflectOutputValue;
        private readonly uint xorOutValue;
        private readonly ulong baseValue;

        private Crc(int width, uint polynomial, uint initialValue, bool reflectInput, bool reflectOutput, uint xorOut)
        {
            if (width < 1 || width > 32)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "CRC width must be in range 1-32: " + width);
            }

            ulong baseValueLocal = 1UL << width;
            ulong lowPolynomial = polynomial % baseValueLocal;
            ulong highBits = polynomial - lowPolynomial;
            if (highBits != 0 && highBits != baseValueLocal)
            {
                throw new ArgumentOutOfRangeException(nameof(polynomial), "CRC polynomial exceeds width " + width + " (full top bit allowed): 0x" + polynomial.ToString("x"));
            }

            if (lowPolynomial == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(polynomial), "CRC polynomial must not be zero.");
            }

            ValidateValue(initialValue, "Initial value", width, baseValueLocal);
            ValidateValue(xorOut, "XOR out", width, baseValueLocal);
            widthValue = width;
            polynomialValue = (uint)lowPolynomial;
            initialValueValue = initialValue;
            reflectInputValue = reflectInput;
            reflectOutputValue = reflectOutput;
            xorOutValue = xorOut;
            baseValue = baseValueLocal;
        }

        /// <summary>Creates a configurable CRC engine.</summary>
        public static Crc Of(int width, uint polynomial, uint initialValue, bool reflectInput, bool reflectOutput, uint xorOut)
        {
            return new Crc(width, polynomial, initialValue, reflectInput, reflectOutput, xorOut);
        }

        /// <summary>Standard CRC-32/ISO-HDLC (IEEE).</summary>
        public static Crc Crc32()
        {
            return new Crc(32, 0x04c11db7U, 0xffffffffU, true, true, 0xffffffffU);
        }

        /// <summary>FT8/FT4 CRC-14 with polynomial 0x6757.</summary>
        public static Crc Ft8()
        {
            return new Crc(14, 0x6757U, 0U, false, false, 0U);
        }

        /// <summary>The CRC width in bits.</summary>
        public int Width
        {
            get { return widthValue; }
        }

        /// <summary>The normalized polynomial without the implicit top bit.</summary>
        public uint Polynomial
        {
            get { return polynomialValue; }
        }

        /// <summary>The initial register value.</summary>
        public uint InitialValue
        {
            get { return initialValueValue; }
        }

        /// <summary>Whether input bytes are reflected.</summary>
        public bool ReflectInput
        {
            get { return reflectInputValue; }
        }

        /// <summary>Whether the output register is reflected.</summary>
        public bool ReflectOutput
        {
            get { return reflectOutputValue; }
        }

        /// <summary>The final XOR value.</summary>
        public uint XorOut
        {
            get { return xorOutValue; }
        }

        /// <summary>Computes the CRC over a byte array range.</summary>
        public uint Compute(byte[] data, int offset = 0, int? length = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            int count = length ?? data.Length - offset;
            if (offset < 0 || count < 0 || offset > data.Length - count)
            {
                throw new ArgumentOutOfRangeException(nameof(offset), "Invalid CRC range. Offset: " + offset + " Length: " + count + " Size: " + data.Length);
            }

            ulong topWeight = 1UL << (widthValue - 1);
            ulong crc = initialValueValue;
            for (int index = 0; index < count; index++)
            {
                uint current = data[offset + index];
                if (reflectInputValue)
                {
                    current = ReverseBits(current, 8);
                }

                for (int bit = 7; bit >= 0; bit--)
                {
                    uint inputBit = (current >> bit) & 1U;
                    ulong topBit = (crc / topWeight) & 1UL;
                    crc = crc * 2UL;
                    if (crc >= baseValue)
                    {
                        crc -= baseValue;
                    }

                    if ((topBit ^ inputBit) != 0)
                    {
                        crc = (crc ^ polynomialValue) % baseValue;
                    }
                }
            }

            if (reflectOutputValue)
            {
                crc = ReverseBits((uint)crc, widthValue);
            }

            return (uint)((crc ^ xorOutValue) % baseValue);
        }

        /// <summary>Computes the CRC over the first bitLength bits in MSB-first order.</summary>
        public uint ComputeBits(byte[] data, int bitLength)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (bitLength < 0 || bitLength > data.Length * 8)
            {
                throw new ArgumentOutOfRangeException(nameof(bitLength), "Invalid CRC bit length. Bits: " + bitLength + " Bytes: " + data.Length);
            }

            ulong topWeight = 1UL << (widthValue - 1);
            ulong crc = initialValueValue;
            for (int bitIndex = 0; bitIndex < bitLength; bitIndex++)
            {
                int byteIndex = bitIndex / 8;
                int bitInByte = 7 - (bitIndex % 8);
                uint inputBit = (uint)((data[byteIndex] >> bitInByte) & 1);
                ulong topBit = (crc / topWeight) & 1UL;
                crc = crc * 2UL;
                if (crc >= baseValue)
                {
                    crc -= baseValue;
                }

                if ((topBit ^ inputBit) != 0)
                {
                    crc = (crc ^ polynomialValue) % baseValue;
                }
            }

            return (uint)((crc ^ xorOutValue) % baseValue);
        }

        private static uint ReverseBits(uint value, int bits)
        {
            uint result = 0;
            for (int index = 0; index < bits; index++)
            {
                result = (result * 2U) + ((value >> index) & 1U);
            }

            return result;
        }

        private static void ValidateValue(uint value, string name, int width, ulong baseValue)
        {
            if (value >= baseValue)
            {
                throw new ArgumentOutOfRangeException(nameof(value), name + " does not fit in " + width + " bits: " + value);
            }
        }
    }
}
