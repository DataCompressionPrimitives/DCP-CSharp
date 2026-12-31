using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>
    /// Move-to-front transform and inverse for byte arrays.
    /// </summary>
    public sealed class MoveToFrontCodec : IBitStreamCodec<long?>, IByteCodec
    {
        /// <inheritdoc />
        public void EncodeTo(IBitOutputStream output, IBitInputStream input, long? hint)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int length = CodecSupport.CheckedLength(hint, "MTF");
            byte[] list = InitialList();
            for (int index = 0; index < length; index++)
            {
                byte symbol = input.ReadByte();
                int position = FindPosition(list, symbol);
                BitUtil.WriteUnsigned(output, (ulong)position, 8);
                MoveToFront(list, position);
            }
        }

        /// <inheritdoc />
        public void DecodeFrom(IBitInputStream input, IBitOutputStream output, long? hint)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            int length = CodecSupport.CheckedLength(hint, "MTF");
            byte[] list = InitialList();
            for (int index = 0; index < length; index++)
            {
                int position = (int)BitUtil.ReadUnsigned(input, 8);
                byte symbol = list[position];
                output.WriteByte(symbol);
                MoveToFront(list, position);
            }
        }

        /// <inheritdoc />
        public byte[] Encode(byte[] data, long? hint = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            EncodeTo(output, new ByteArrayBitInputStream(data), hint ?? data.Length);
            return output.ToByteArray();
        }

        /// <inheritdoc />
        public byte[] Decode(byte[] data, long? hint = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            DecodeFrom(new ByteArrayBitInputStream(data), output, hint);
            return output.ToByteArray();
        }

        private static byte[] InitialList()
        {
            byte[] list = new byte[DcpConstants.SymbolCount];
            for (int index = 0; index < list.Length; index++)
            {
                list[index] = (byte)index;
            }

            return list;
        }

        private static int FindPosition(byte[] list, byte symbol)
        {
            for (int index = 0; index < list.Length; index++)
            {
                if (list[index] == symbol)
                {
                    return index;
                }
            }

            throw new InvalidDataException("Symbol not found in table. Symbol: " + symbol);
        }

        private static void MoveToFront(byte[] list, int position)
        {
            byte symbol = list[position];
            for (int index = position; index > 0; index--)
            {
                list[index] = list[index - 1];
            }

            list[0] = symbol;
        }
    }
}
