using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>
    /// Run-length encoding codec for byte arrays using symbol and 16-bit run-length pairs.
    /// </summary>
    public sealed class RunLengthCodec : IBitStreamCodec<long?>, IByteCodec
    {
        private const int MaximumRunLength = 65535;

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

            int length = CodecSupport.CheckedLength(hint, "Run-length");
            if (length == 0)
            {
                return;
            }

            byte currentSymbol = input.ReadByte();
            int runLength = 1;
            for (int index = 1; index < length; index++)
            {
                byte nextSymbol = input.ReadByte();
                if (nextSymbol == currentSymbol && runLength < MaximumRunLength)
                {
                    runLength++;
                }
                else
                {
                    EmitRun(output, currentSymbol, runLength);
                    currentSymbol = nextSymbol;
                    runLength = 1;
                }
            }

            EmitRun(output, currentSymbol, runLength);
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

            int length = CodecSupport.CheckedLength(hint, "Run-length");
            int produced = 0;
            while (produced < length)
            {
                byte symbol = input.ReadByte();
                int runLength = (int)BitUtil.ReadUnsigned(input, 16);
                if (runLength < 1)
                {
                    throw new InvalidDataException("Run length zero is invalid.");
                }

                if (runLength > length - produced)
                {
                    throw new InvalidDataException("Run length exceeds hinted output size.");
                }

                for (int count = 0; count < runLength; count++)
                {
                    output.WriteByte(symbol);
                }

                produced += runLength;
            }
        }

        /// <inheritdoc />
        public byte[] Encode(byte[] data, long? hint = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            long? resolvedHint = hint ?? data.Length;
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            EncodeTo(output, new ByteArrayBitInputStream(data), resolvedHint);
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

        private static void EmitRun(IBitOutputStream output, byte symbol, int runLength)
        {
            output.WriteByte(symbol);
            BitUtil.WriteUnsigned(output, (ulong)runLength, 16);
        }
    }
}
