using System;
using System.IO;
using Dcp.IO;

namespace Dcp.Codecs
{
    /// <summary>
    /// Validation and byte I/O helpers shared by DCP codecs.
    /// </summary>
    public static class CodecSupport
    {
        /// <summary>Validates and narrows a non-negative length hint.</summary>
        public static int CheckedLength(long? hint, string codecName)
        {
            if (!hint.HasValue || hint.Value < 0)
            {
                throw new ArgumentException(codecName + " length hint must be non-negative.", nameof(hint));
            }

            if (hint.Value > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(hint), codecName + " length hint exceeds " + int.MaxValue + ". Value: " + hint.Value);
            }

            return (int)hint.Value;
        }

        /// <summary>Reads exactly the requested number of bytes.</summary>
        public static byte[] ReadBytes(IBitInputStream input, int count)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), "Negative byte count: " + count);
            }

            byte[] bytes = new byte[count];
            input.ReadBytes(bytes, 0, count);
            return bytes;
        }

        /// <summary>Writes all bytes to the output.</summary>
        public static void WriteBytes(IBitOutputStream output, byte[] bytes)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (bytes == null)
            {
                throw new ArgumentNullException(nameof(bytes));
            }

            output.WriteBytes(bytes, 0, bytes.Length);
        }
    }
}
