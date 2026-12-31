using System;
using Dcp.Bits;
using Dcp.Entropy;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Adaptive order-0 range codec for byte arrays.</summary>
    public sealed class RangeCodec : IBitStreamCodec<long?>, IByteCodec
    {
        private const uint Top = 16777216U;
        private const uint Bot = 65536U;
        private const ulong Modulus = 4294967296UL;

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

            int length = CodecSupport.CheckedLength(hint, "Range");
            if (length == 0)
            {
                return;
            }

            AdaptiveFrequencyModel model = new AdaptiveFrequencyModel();
            uint low = 0;
            uint range = 4294967295U;
            for (int index = 0; index < length; index++)
            {
                int symbol = input.ReadByte();
                int symbolLow = model.Cumulative(symbol);
                int symbolHigh = symbolLow + model.Frequency(symbol);
                range = (uint)(range / (uint)model.Total);
                low = unchecked(low + (uint)((ulong)(uint)symbolLow * range));
                range = unchecked(range * (uint)(symbolHigh - symbolLow));
                for (; ; )
                {
                    uint shiftedRange = unchecked(low + range);
                    uint topBits = unchecked(low ^ shiftedRange);
                    if (topBits < Top)
                    {
                    }
                    else if (range < Bot)
                    {
                        range = unchecked((uint)((Modulus - low) % Bot));
                    }
                    else
                    {
                        break;
                    }

                    output.WriteByte((byte)(low / 16777216U));
                    range = unchecked(range * 256U);
                    low = unchecked(low * 256U);
                }

                model.Update(symbol);
            }

            for (int flush = 0; flush < 4; flush++)
            {
                output.WriteByte((byte)(low / 16777216U));
                low = unchecked(low * 256U);
            }

            for (int padding = 0; padding < 4; padding++)
            {
                output.WriteByte(0);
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

            int length = CodecSupport.CheckedLength(hint, "Range");
            if (length == 0)
            {
                return;
            }

            AdaptiveFrequencyModel model = new AdaptiveFrequencyModel();
            uint code = 0;
            for (int byteIndex = 0; byteIndex < 4; byteIndex++)
            {
                code = unchecked((code * 256U) + input.ReadByte());
            }

            uint low = 0;
            uint range = 4294967295U;
            for (int index = 0; index < length; index++)
            {
                range = (uint)(range / (uint)model.Total);
                uint offset = unchecked(code - low);
                uint value = offset / range;
                if (value > int.MaxValue)
                {
                    throw new System.IO.InvalidDataException("Range decoded value out of range.");
                }

                int symbol = model.SymbolForValue((int)value);
                int symbolLow = model.Cumulative(symbol);
                int symbolHigh = symbolLow + model.Frequency(symbol);
                low = unchecked(low + (uint)((ulong)(uint)symbolLow * range));
                range = unchecked(range * (uint)(symbolHigh - symbolLow));
                for (; ; )
                {
                    uint shiftedRange = unchecked(low + range);
                    uint topBits = unchecked(low ^ shiftedRange);
                    if (topBits < Top)
                    {
                    }
                    else if (range < Bot)
                    {
                        range = unchecked((uint)((Modulus - low) % Bot));
                    }
                    else
                    {
                        break;
                    }

                    code = unchecked((code * 256U) + input.ReadByte());
                    range = unchecked(range * 256U);
                    low = unchecked(low * 256U);
                }

                output.WriteByte((byte)symbol);
                model.Update(symbol);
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
    }
}
