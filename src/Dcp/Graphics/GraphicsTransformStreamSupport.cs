using System;
using Dcp.IO;

namespace Dcp.Graphics
{
    /// <summary>Shared big-endian stream helpers for packed graphics transforms.</summary>
    public static class GraphicsTransformStreamSupport
    {
        /// <summary>Validates transform streams and returns the non-negative count hint.</summary>
        public static int CheckedCount(long? hint, IBitOutputStream output, IBitInputStream input)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (!hint.HasValue || hint.Value < 0 || hint.Value > int.MaxValue)
            {
                throw new ArgumentException("Transform count hint must be non-negative.", nameof(hint));
            }

            return (int)hint.Value;
        }

        /// <summary>Reads a big-endian 32-bit integer from the stream.</summary>
        public static int ReadInt(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            uint value = 0;
            for (int index = 0; index < 4; index++)
            {
                value = (value << 8) | (uint)(input.ReadByte() & 0xff);
            }

            return unchecked((int)value);
        }

        /// <summary>Writes a big-endian 32-bit integer to the stream.</summary>
        public static void WriteInt(IBitOutputStream output, int value)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            uint bits = unchecked((uint)value);
            for (int index = 0; index < 4; index++)
            {
                output.WriteByte((byte)((bits >> (8 * (3 - index))) & 0xffU));
            }
        }

        /// <summary>Reads a big-endian 32-bit IEEE-754 float from the stream.</summary>
        public static double ReadFloat(IBitInputStream input)
        {
            uint raw = unchecked((uint)ReadInt(input));
            byte[] bytes = new byte[4];
            bytes[0] = (byte)(raw & 0xffU);
            bytes[1] = (byte)((raw >> 8) & 0xffU);
            bytes[2] = (byte)((raw >> 16) & 0xffU);
            bytes[3] = (byte)((raw >> 24) & 0xffU);
            if (!BitConverter.IsLittleEndian)
            {
                Array.Reverse(bytes);
            }

            return BitConverter.ToSingle(bytes, 0);
        }

        /// <summary>Writes a big-endian 32-bit IEEE-754 float to the stream.</summary>
        public static void WriteFloat(IBitOutputStream output, double value)
        {
            byte[] bytes = BitConverter.GetBytes((float)value);
            if (!BitConverter.IsLittleEndian)
            {
                Array.Reverse(bytes);
            }

            uint raw = (uint)bytes[0]
                | ((uint)bytes[1] << 8)
                | ((uint)bytes[2] << 16)
                | ((uint)bytes[3] << 24);
            WriteInt(output, unchecked((int)raw));
        }
    }
}
