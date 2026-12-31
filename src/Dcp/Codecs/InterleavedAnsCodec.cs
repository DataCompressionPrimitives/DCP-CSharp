using System;
using System.IO;
using Dcp.Bits;
using Dcp.Entropy;
using Dcp.IO;

namespace Dcp.Codecs
{
    /// <summary>Interleaved multi-state rANS codec sharing the single-state frequency header format.</summary>
    public sealed class InterleavedAnsCodec : IBitStreamCodec<long?>, IByteCodec, IBufferingBitStreamCodec
    {
        private const long RansL = 8388608L;
        private const int TotalFrequency = 4096;
        private const int MaximumLanes = 8;
        private readonly int laneCount;

        /// <summary>Creates an interleaved rANS codec with two lanes by default.</summary>
        public InterleavedAnsCodec(int lanes = 2)
        {
            if (lanes < 1 || lanes > MaximumLanes)
            {
                throw new ArgumentOutOfRangeException(nameof(lanes), "ANS lanes must be in range 1-" + MaximumLanes);
            }

            laneCount = lanes;
        }

        /// <summary>The number of interleaved rANS lanes.</summary>
        public int Lanes
        {
            get { return laneCount; }
        }

        /// <inheritdoc />
        public bool IsBufferingCodec
        {
            get { return true; }
        }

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

            int length = CodecSupport.CheckedLength(hint, "Interleaved ANS");
            if (length == 0)
            {
                return;
            }

            byte[] bytes = CodecSupport.ReadBytes(input, length);
            int[] counts = new int[AnsFrequencyTable.SymbolCount];
            for (int index = 0; index < bytes.Length; index++)
            {
                counts[bytes[index]]++;
            }

            int[] frequencies = AnsFrequencyTable.Normalize(counts, bytes.Length);
            int[] cumulative = new int[AnsFrequencyTable.SymbolCount];
            int presentCount = 0;
            int cumulativeSum = 0;
            for (int symbol = 0; symbol < AnsFrequencyTable.SymbolCount; symbol++)
            {
                cumulative[symbol] = cumulativeSum;
                if (frequencies[symbol] > 0)
                {
                    presentCount++;
                }

                cumulativeSum += frequencies[symbol];
            }

            if (cumulativeSum != TotalFrequency)
            {
                throw new InvalidOperationException("ANS frequency table does not sum to total.");
            }

            output.WriteByte((byte)((presentCount >> 8) & 0xff));
            output.WriteByte((byte)(presentCount & 0xff));
            for (int symbol = 0; symbol < AnsFrequencyTable.SymbolCount; symbol++)
            {
                if (frequencies[symbol] > 0)
                {
                    output.WriteByte((byte)symbol);
                    output.WriteByte((byte)((frequencies[symbol] >> 8) & 0xff));
                    output.WriteByte((byte)(frequencies[symbol] & 0xff));
                }
            }

            long[] states = new long[laneCount];
            for (int lane = 0; lane < laneCount; lane++)
            {
                states[lane] = RansL;
            }

            byte[] emitted = new byte[bytes.Length * 4];
            int emittedCount = 0;
            for (int index = bytes.Length - 1; index >= 0; index--)
            {
                int lane = index % laneCount;
                int symbol = bytes[index];
                long frequency = frequencies[symbol];
                long cumulativeFrequency = cumulative[symbol];
                long maximumState = ((RansL / TotalFrequency) * 256L) * frequency;
                long state = states[lane];
                while (state >= maximumState)
                {
                    emitted[emittedCount++] = (byte)(state % 256L);
                    state /= 256L;
                }

                state = ((state / frequency) * TotalFrequency) + (state % frequency) + cumulativeFrequency;
                states[lane] = state;
            }

            for (int lane = 0; lane < laneCount; lane++)
            {
                long state = states[lane];
                for (int shift = 24; shift >= 0; shift -= 8)
                {
                    output.WriteByte((byte)((state >> shift) & 0xff));
                }
            }

            for (int index = emittedCount - 1; index >= 0; index--)
            {
                output.WriteByte(emitted[index]);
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

            int length = CodecSupport.CheckedLength(hint, "Interleaved ANS");
            if (length == 0)
            {
                return;
            }

            int presentCount = (input.ReadByte() << 8) | input.ReadByte();
            if (presentCount < 1 || presentCount > 256)
            {
                throw new InvalidDataException("Frequency symbol count out of range. Count: " + presentCount);
            }

            int[] frequencies = new int[AnsFrequencyTable.SymbolCount];
            for (int index = 0; index < presentCount; index++)
            {
                int symbol = input.ReadByte();
                int frequency = (input.ReadByte() << 8) | input.ReadByte();
                if (frequency < 1 || frequency > TotalFrequency)
                {
                    throw new InvalidDataException("Frequency out of range for symbol " + symbol + ": " + frequency);
                }

                frequencies[symbol] = frequency;
            }

            int[] cumulative = new int[AnsFrequencyTable.SymbolCount];
            int cumulativeSum = 0;
            for (int symbol = 0; symbol < AnsFrequencyTable.SymbolCount; symbol++)
            {
                cumulative[symbol] = cumulativeSum;
                cumulativeSum += frequencies[symbol];
            }

            if (cumulativeSum != TotalFrequency)
            {
                throw new InvalidDataException("Serialized frequency table is invalid.");
            }

            long[] states = new long[laneCount];
            for (int lane = 0; lane < laneCount; lane++)
            {
                long state = 0;
                for (int byteIndex = 0; byteIndex < 4; byteIndex++)
                {
                    state = (state * 256L) + input.ReadByte();
                }

                if (state < RansL)
                {
                    throw new InvalidDataException("ANS initial state is invalid.");
                }

                states[lane] = state;
            }

            for (int index = 0; index < length; index++)
            {
                int lane = index % laneCount;
                long state = states[lane];
                int slot = (int)(state % TotalFrequency);
                int symbol = 0;
                while (symbol < AnsFrequencyTable.SymbolCount && slot >= cumulative[symbol] + frequencies[symbol])
                {
                    symbol++;
                }

                if (symbol >= AnsFrequencyTable.SymbolCount || frequencies[symbol] == 0)
                {
                    throw new InvalidDataException("ANS slot has no symbol. Slot: " + slot);
                }

                output.WriteByte((byte)symbol);
                state = (frequencies[symbol] * (state / TotalFrequency)) + (slot - cumulative[symbol]);
                while (state < RansL)
                {
                    state = (state * 256L) + input.ReadByte();
                }

                states[lane] = state;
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
