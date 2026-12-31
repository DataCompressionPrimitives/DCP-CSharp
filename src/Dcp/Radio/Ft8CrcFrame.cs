using System;
using Dcp.Integrity;

namespace Dcp.Radio
{
    /// <summary>
    /// FT8/FT4 77-bit source payload plus 14-bit CRC framing (CRC polynomial 0x6757).
    /// The CRC covers the 77 payload bits padded with five zero bits (82 bits total) and is appended
    /// MSB-first to form a 91-bit message.
    /// </summary>
    public static class Ft8CrcFrame
    {
        /// <summary>Number of source payload bits.</summary>
        public const int PayloadBits = 77;

        /// <summary>Number of CRC bits appended to the payload.</summary>
        public const int CrcBits = 14;

        /// <summary>Total framed message bits (payload plus CRC).</summary>
        public const int MessageBits = PayloadBits + CrcBits;

        private const int CrcZeroPaddingBits = 5;
        private const int CrcZeroPaddedBits = PayloadBits + CrcZeroPaddingBits;

        /// <summary>Computes the 14-bit FT8 CRC over a 77-bit payload.</summary>
        public static int ComputeCrc(bool[] payloadBits)
        {
            if (payloadBits == null || payloadBits.Length != PayloadBits)
            {
                throw new ArgumentException("FT8 payload must contain 77 bits.", nameof(payloadBits));
            }

            int paddedBytes = (CrcZeroPaddedBits + 7) / 8;
            byte[] padded = new byte[paddedBytes];
            for (int bit = 0; bit < PayloadBits; bit++)
            {
                if (payloadBits[bit])
                {
                    int byteIndex = bit / 8;
                    padded[byteIndex] |= (byte)(0x80 >> (bit % 8));
                }
            }

            return (int)Crc.Ft8().ComputeBits(padded, CrcZeroPaddedBits);
        }

        /// <summary>Appends the computed CRC bits to a 77-bit payload, producing 91 message bits.</summary>
        public static bool[] AppendCrc(bool[] payloadBits)
        {
            int crc = ComputeCrc(payloadBits);
            bool[] message = new bool[MessageBits];
            for (int bit = 0; bit < PayloadBits; bit++)
            {
                message[bit] = payloadBits[bit];
            }

            for (int bit = 0; bit < CrcBits; bit++)
            {
                message[PayloadBits + bit] = ((crc >> (CrcBits - 1 - bit)) & 1) != 0;
            }

            return message;
        }

        /// <summary>Verifies the appended CRC bits of a 91-bit message.</summary>
        public static bool Verify(bool[] messageBits)
        {
            if (messageBits == null || messageBits.Length != MessageBits)
            {
                throw new ArgumentException("FT8 message must contain 91 bits.", nameof(messageBits));
            }

            bool[] payload = new bool[PayloadBits];
            for (int bit = 0; bit < PayloadBits; bit++)
            {
                payload[bit] = messageBits[bit];
            }

            int crc = ComputeCrc(payload);
            for (int bit = 0; bit < CrcBits; bit++)
            {
                bool expected = ((crc >> (CrcBits - 1 - bit)) & 1) != 0;
                if (messageBits[PayloadBits + bit] != expected)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
