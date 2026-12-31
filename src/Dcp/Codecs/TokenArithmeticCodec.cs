using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Caller-supplied token probability model.</summary>
    public interface ITokenDistribution
    {
        /// <summary>Returns the unnormalized probability of a token at a sequence position.</summary>
        double Probability(int position, int token);
    }

    /// <summary>Immutable token coding hint supplying token count, alphabet size and model.</summary>
    public sealed class TokenArithmeticHint
    {
        private readonly int tokenCountValue;
        private readonly int alphabetSizeValue;
        private readonly ITokenDistribution distributionValue;

        /// <summary>Creates a token coding hint after validating its parameters.</summary>
        public TokenArithmeticHint(int tokenCount, int alphabetSize, ITokenDistribution distribution)
        {
            if (tokenCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tokenCount), "Token count must be non-negative: " + tokenCount);
            }

            if (alphabetSize < 1 || alphabetSize > 256)
            {
                throw new ArgumentOutOfRangeException(nameof(alphabetSize), "Alphabet size must be in range 1-256: " + alphabetSize);
            }

            if (distribution == null)
            {
                throw new ArgumentNullException(nameof(distribution), "Token distribution must not be null.");
            }

            tokenCountValue = tokenCount;
            alphabetSizeValue = alphabetSize;
            distributionValue = distribution;
        }

        /// <summary>Returns the number of tokens.</summary>
        public int TokenCount
        {
            get { return tokenCountValue; }
        }

        /// <summary>Returns the alphabet size.</summary>
        public int AlphabetSize
        {
            get { return alphabetSizeValue; }
        }

        /// <summary>Returns the token probability model.</summary>
        public ITokenDistribution Distribution
        {
            get { return distributionValue; }
        }
    }

    /// <summary>
    /// Arithmetic token coder accepting caller-supplied per-position probability models.
    /// </summary>
    public sealed class TokenArithmeticCodec : IBitStreamCodec<TokenArithmeticHint>
    {
        private const int ScaleBits = 12;
        private const int Total = 1 << ScaleBits;
        private const uint Half = 2147483648U;
        private const uint Quarter = 1073741824U;
        private const uint ThreeQuarters = 3221225472U;

        /// <summary>Encodes tokens using the caller supplied per-position distributions.</summary>
        public void EncodeTo(IBitOutputStream output, IBitInputStream input, TokenArithmeticHint hint)
        {
            ValidateEncode(output, input, hint);
            if (hint.TokenCount == 0)
            {
                return;
            }

            ArithmeticEncoder encoder = new ArithmeticEncoder(output);
            for (int position = 0; position < hint.TokenCount; position++)
            {
                int token = input.ReadByte();
                if (token >= hint.AlphabetSize)
                {
                    throw new InvalidDataException(
                        "Token " + token + " exceeds alphabet size " + hint.AlphabetSize);
                }

                int[] cumulative;
                int[] frequencies;
                BuildTable(hint, position, out cumulative, out frequencies);
                if (frequencies[token] == 0)
                {
                    throw new InvalidDataException(
                        "Token " + token + " has zero probability at position " + position);
                }

                encoder.Encode(
                    cumulative[token],
                    cumulative[token] + frequencies[token],
                    Total);
            }

            encoder.Finish();
            BitUtil.WriteUnsigned(output, 0UL, 32);
        }

        /// <summary>Decodes tokens using the caller supplied per-position distributions.</summary>
        public void DecodeFrom(IBitInputStream input, IBitOutputStream output, TokenArithmeticHint hint)
        {
            ValidateDecode(input, output, hint);
            if (hint.TokenCount == 0)
            {
                return;
            }

            ArithmeticDecoder decoder = new ArithmeticDecoder(input);
            for (int position = 0; position < hint.TokenCount; position++)
            {
                int[] cumulative;
                int[] frequencies;
                BuildTable(hint, position, out cumulative, out frequencies);
                long value = decoder.Value(Total);
                int token = 0;
                while (token < hint.AlphabetSize - 1 &&
                    value >= cumulative[token] + frequencies[token])
                {
                    token++;
                }

                if (frequencies[token] == 0)
                {
                    throw new InvalidDataException("Token arithmetic table has no symbol for value.");
                }

                decoder.Update(
                    cumulative[token],
                    cumulative[token] + frequencies[token],
                    Total);
                output.WriteByte((byte)token);
            }
        }

        /// <summary>Encodes bytes using the supplied token arithmetic hint.</summary>
        public byte[] Encode(byte[] data, TokenArithmeticHint hint = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            EncodeTo(output, new ByteArrayBitInputStream(data), hint);
            return output.ToByteArray();
        }

        /// <summary>Decodes bytes of the hinted token count.</summary>
        public byte[] Decode(byte[] data, TokenArithmeticHint hint = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            DecodeFrom(new ByteArrayBitInputStream(data), output, hint);
            return output.ToByteArray();
        }

        private static void BuildTable(
            TokenArithmeticHint hint,
            int position,
            out int[] cumulative,
            out int[] frequencies)
        {
            int alphabetSize = hint.AlphabetSize;
            double[] probabilities = new double[alphabetSize];
            double sum = 0.0;
            for (int token = 0; token < alphabetSize; token++)
            {
                double probability = hint.Distribution.Probability(position, token);
                if (double.IsNaN(probability) || double.IsInfinity(probability) || probability < 0.0)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(probability),
                        "Invalid token probability at position " +
                        position +
                        " token " +
                        token +
                        ": " +
                        probability);
                }

                probabilities[token] = probability;
                sum += probability;
            }

            if (!(sum > 0.0))
            {
                throw new ArgumentException("Token distribution has zero total mass.", nameof(hint));
            }

            frequencies = new int[alphabetSize];
            int total = 0;
            for (int token = 0; token < alphabetSize; token++)
            {
                if (probabilities[token] > 0.0)
                {
                    frequencies[token] = (int)Math.Max(
                        1.0,
                        JsRound((probabilities[token] / sum) * Total));
                    total += frequencies[token];
                }
            }

            while (total > Total)
            {
                int largest = 0;
                for (int token = 1; token < alphabetSize; token++)
                {
                    if (frequencies[token] > frequencies[largest])
                    {
                        largest = token;
                    }
                }

                if (frequencies[largest] <= 1)
                {
                    throw new ArgumentException("Unable to normalize token distribution.", nameof(hint));
                }

                frequencies[largest]--;
                total--;
            }

            while (total < Total)
            {
                int largest = 0;
                for (int token = 1; token < alphabetSize; token++)
                {
                    if (frequencies[token] > frequencies[largest])
                    {
                        largest = token;
                    }
                }

                if (frequencies[largest] == 0)
                {
                    frequencies[largest] = 1;
                }
                else
                {
                    frequencies[largest]++;
                }

                total++;
            }

            cumulative = new int[alphabetSize];
            int running = 0;
            for (int token = 0; token < alphabetSize; token++)
            {
                cumulative[token] = running;
                running += frequencies[token];
            }
        }

        private static void ValidateEncode(
            IBitOutputStream output,
            IBitInputStream input,
            TokenArithmeticHint hint)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (hint == null)
            {
                throw new ArgumentNullException(nameof(hint));
            }
        }

        private static void ValidateDecode(
            IBitInputStream input,
            IBitOutputStream output,
            TokenArithmeticHint hint)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (hint == null)
            {
                throw new ArgumentNullException(nameof(hint));
            }
        }

        private static double JsRound(double value)
        {
            return Math.Floor(value + 0.5);
        }

        private sealed class ArithmeticEncoder
        {
            private readonly IBitOutputStream output;
            private uint low = 0U;
            private uint high = 4294967295U;
            private int pendingBits = 0;

            public ArithmeticEncoder(IBitOutputStream output)
            {
                this.output = output;
            }

            public void Encode(int symbolLow, int symbolHigh, int total)
            {
                ulong range = (ulong)high - low + 1UL;
                ulong oldLow = low;
                low = unchecked((uint)(oldLow + (range * (ulong)symbolLow) / (ulong)total));
                high = unchecked((uint)(oldLow + (range * (ulong)symbolHigh) / (ulong)total - 1UL));
                for (; ; )
                {
                    if (high < Half)
                    {
                        OutputBit(false);
                        OutputPendingBits(true);
                    }
                    else if (low >= Half)
                    {
                        OutputBit(true);
                        OutputPendingBits(false);
                        low -= Half;
                        high -= Half;
                    }
                    else if (low >= Quarter && high < ThreeQuarters)
                    {
                        pendingBits++;
                        low -= Quarter;
                        high -= Quarter;
                    }
                    else
                    {
                        break;
                    }

                    low = unchecked(low << 1);
                    high = unchecked((high << 1) | 1U);
                }
            }

            public void Finish()
            {
                pendingBits++;
                if (low < Quarter)
                {
                    OutputBit(false);
                    OutputPendingBits(true);
                }
                else
                {
                    OutputBit(true);
                    OutputPendingBits(false);
                }
            }

            private void OutputPendingBits(bool bitValue)
            {
                for (int pending = 0; pending < pendingBits; pending++)
                {
                    OutputBit(bitValue);
                }

                pendingBits = 0;
            }

            private void OutputBit(bool bitValue)
            {
                output.WriteBit(bitValue ? Bit.True : Bit.False);
            }
        }

        private sealed class ArithmeticDecoder
        {
            private readonly IBitInputStream input;
            private uint low = 0U;
            private uint high = 4294967295U;
            private uint code = 0U;

            public ArithmeticDecoder(IBitInputStream input)
            {
                this.input = input;
                for (int bitIter = 0; bitIter < 32; bitIter++)
                {
                    code = unchecked((code << 1) | (uint)input.ReadBit().IntValue);
                }
            }

            public long Value(int total)
            {
                ulong range = (ulong)high - low + 1UL;
                long difference = (long)code - (long)low + 1L;
                return (long)Math.Floor((((double)difference * total) - 1.0) / (double)range);
            }

            public void Update(int symbolLow, int symbolHigh, int total)
            {
                ulong range = (ulong)high - low + 1UL;
                ulong oldLow = low;
                low = unchecked((uint)(oldLow + (range * (ulong)symbolLow) / (ulong)total));
                high = unchecked((uint)(oldLow + (range * (ulong)symbolHigh) / (ulong)total - 1UL));
                for (; ; )
                {
                    if (high < Half)
                    {
                    }
                    else if (low >= Half)
                    {
                        low -= Half;
                        high -= Half;
                        code -= Half;
                    }
                    else if (low >= Quarter && high < ThreeQuarters)
                    {
                        low -= Quarter;
                        high -= Quarter;
                        code -= Quarter;
                    }
                    else
                    {
                        break;
                    }

                    low = unchecked(low << 1);
                    high = unchecked((high << 1) | 1U);
                    code = unchecked((code << 1) | (uint)input.ReadBit().IntValue);
                }
            }
        }
    }
}
