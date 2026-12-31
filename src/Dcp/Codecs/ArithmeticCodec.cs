using System;
using Dcp.Bits;
using Dcp.Entropy;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Adaptive order-0 arithmetic codec for byte arrays.</summary>
    public sealed class ArithmeticCodec : IBitStreamCodec<long?>, IByteCodec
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

            int length = CodecSupport.CheckedLength(hint, "Arithmetic");
            if (length == 0)
            {
                return;
            }

            AdaptiveFrequencyModel model = new AdaptiveFrequencyModel();
            ArithmeticCodingEngine.Encoder encoder = new ArithmeticCodingEngine.Encoder(output);
            for (int index = 0; index < length; index++)
            {
                int symbol = input.ReadByte();
                int symbolLow = model.Cumulative(symbol);
                int symbolHigh = symbolLow + model.Frequency(symbol);
                encoder.Encode(symbolLow, symbolHigh, model.Total);
                model.Update(symbol);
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

            int length = CodecSupport.CheckedLength(hint, "Arithmetic");
            if (length == 0)
            {
                return;
            }

            AdaptiveFrequencyModel model = new AdaptiveFrequencyModel();
            ArithmeticCodingEngine.Decoder decoder = new ArithmeticCodingEngine.Decoder(input);
            for (int index = 0; index < length; index++)
            {
                int value = decoder.Value(model.Total);
                int symbol = model.SymbolForValue(value);
                int symbolLow = model.Cumulative(symbol);
                int symbolHigh = symbolLow + model.Frequency(symbol);
                decoder.Update(symbolLow, symbolHigh, model.Total);
                model.Update(symbol);
                output.WriteByte((byte)symbol);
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
