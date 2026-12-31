using System;
using Dcp.Bits;
using Dcp.Entropy;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Context-Adaptive Binary Arithmetic Coding (CABAC) style codec for byte arrays.</summary>
    public sealed class CabacCodec : IBitStreamCodec<long?>, IByteCodec
    {
        private const int ContextCount = 16;
        private const int RescaleThreshold = 32768;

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

            int length = CodecSupport.CheckedLength(hint, "CABAC");
            if (length == 0)
            {
                return;
            }

            BinaryModel model = new BinaryModel();
            ArithmeticCodingEngine.Encoder encoder = new ArithmeticCodingEngine.Encoder(output);
            for (int index = 0; index < length; index++)
            {
                int inputByte = input.ReadByte();
                int previousBit = 0;
                for (int bitIndex = 7; bitIndex >= 0; bitIndex--)
                {
                    int bit = (inputByte >> bitIndex) & 1;
                    int context = (bitIndex << 1) | previousBit;
                    int zeroCount = model.ZeroCount(context);
                    int total = model.TotalCount(context);
                    if (bit == 0)
                    {
                        encoder.Encode(0, zeroCount, total);
                    }
                    else
                    {
                        encoder.Encode(zeroCount, total, total);
                    }

                    model.Update(context, bit);
                    previousBit = bit;
                }
            }

            encoder.Finish();
            BitUtil.WriteUnsigned(output, 0, 32);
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

            int length = CodecSupport.CheckedLength(hint, "CABAC");
            if (length == 0)
            {
                return;
            }

            BinaryModel model = new BinaryModel();
            ArithmeticCodingEngine.Decoder decoder = new ArithmeticCodingEngine.Decoder(input);
            for (int byteIndex = 0; byteIndex < length; byteIndex++)
            {
                int previousBit = 0;
                int value = 0;
                for (int bitIndex = 7; bitIndex >= 0; bitIndex--)
                {
                    int context = (bitIndex << 1) | previousBit;
                    int zeroCount = model.ZeroCount(context);
                    int total = model.TotalCount(context);
                    int symbolValue = decoder.Value(total);
                    int bit;
                    if (symbolValue < zeroCount)
                    {
                        bit = 0;
                        decoder.Update(0, zeroCount, total);
                    }
                    else
                    {
                        bit = 1;
                        decoder.Update(zeroCount, total, total);
                    }

                    model.Update(context, bit);
                    previousBit = bit;
                    value = (value << 1) | bit;
                }

                output.WriteByte((byte)value);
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

        private sealed class BinaryModel
        {
            private readonly int[] zeroCounts = new int[ContextCount];
            private readonly int[] oneCounts = new int[ContextCount];

            public BinaryModel()
            {
                for (int context = 0; context < ContextCount; context++)
                {
                    zeroCounts[context] = 1;
                    oneCounts[context] = 1;
                }
            }

            public int ZeroCount(int context)
            {
                return zeroCounts[context];
            }

            public int TotalCount(int context)
            {
                return zeroCounts[context] + oneCounts[context];
            }

            public void Update(int context, int bit)
            {
                if (bit == 0)
                {
                    zeroCounts[context]++;
                }
                else
                {
                    oneCounts[context]++;
                }

                if (zeroCounts[context] + oneCounts[context] >= RescaleThreshold)
                {
                    zeroCounts[context] = (zeroCounts[context] + 1) / 2;
                    oneCounts[context] = (oneCounts[context] + 1) / 2;
                }
            }
        }
    }
}
