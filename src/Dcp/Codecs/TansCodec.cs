using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.Entropy;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Symbol placement strategy for the tANS state table.</summary>
    public enum TansSpreadMode
    {
        /// <summary>Spread symbols across the table for good mixing.</summary>
        Fast,

        /// <summary>Place symbols contiguously in the state table.</summary>
        Contiguous
    }

    /// <summary>Tabled asymmetric numeral systems (tANS) codec for byte arrays.</summary>
    public sealed class TansCodec : IBitStreamCodec<long?>, IByteCodec, IBufferingBitStreamCodec
    {
        private const int TableLog = 12;
        private const int TableSize = 4096;
        private const int TableMask = 4095;
        private const int ByteMask = 255;
        private readonly TansSpreadMode mode;

        /// <summary>Creates a tANS codec using the FAST spread mode by default.</summary>
        public TansCodec(TansSpreadMode spreadMode = TansSpreadMode.Fast)
        {
            mode = spreadMode;
        }

        /// <summary>The configured symbol placement strategy.</summary>
        public TansSpreadMode SpreadMode
        {
            get { return mode; }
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

            int length = CodecSupport.CheckedLength(hint, "tANS");
            if (length == 0)
            {
                return;
            }

            byte[] bytes = CodecSupport.ReadBytes(input, length);
            int[] counts = new int[256];
            for (int index = 0; index < bytes.Length; index++)
            {
                counts[bytes[index] & ByteMask]++;
            }

            int[] frequencies = AnsFrequencyTable.Normalize(counts, bytes.Length);
            List<int> presentSymbols = new List<int>();
            for (int symbol = 0; symbol < 256; symbol++)
            {
                if (frequencies[symbol] > 0)
                {
                    presentSymbols.Add(symbol);
                }
            }

            WriteFrequencyTable(output, frequencies, presentSymbols);
            int[] symbolTable = BuildSymbolTable(frequencies, mode);
            DecodeTable decodeTable = BuildDecodeTable(frequencies, symbolTable);
            EncodeEntry[][] encodeEntries = BuildEncodeTable(decodeTable);
            int state = 0;
            int[] groupValues = new int[bytes.Length];
            int[] groupBits = new int[bytes.Length];
            for (int index = bytes.Length - 1; index >= 0; index--)
            {
                int symbol = bytes[index] & ByteMask;
                EncodeEntry entry = FindEncodeEntry(encodeEntries[symbol], state);
                groupValues[index] = state - entry.Base;
                groupBits[index] = entry.Bits;
                state = entry.State;
            }

            BitUtil.WriteUnsigned(output, (ulong)state, TableLog);
            for (int index = 0; index < bytes.Length; index++)
            {
                BitUtil.WriteUnsigned(output, (ulong)groupValues[index], groupBits[index]);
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

            int length = CodecSupport.CheckedLength(hint, "tANS");
            if (length == 0)
            {
                return;
            }

            int presentCount = (input.ReadByte() << 8) | input.ReadByte();
            if (presentCount < 1 || presentCount > 256)
            {
                throw new InvalidDataException("Frequency symbol count out of range. Count: " + presentCount);
            }

            int[] frequencies = new int[256];
            bool[] seen = new bool[256];
            for (int index = 0; index < presentCount; index++)
            {
                int symbol = input.ReadByte();
                int frequency = (input.ReadByte() << 8) | input.ReadByte();
                if (frequency < 1 || frequency > TableSize)
                {
                    throw new InvalidDataException("Frequency out of range for symbol " + symbol + ": " + frequency);
                }

                if (seen[symbol])
                {
                    throw new InvalidDataException("Duplicate symbol in tANS frequency table: " + symbol);
                }

                seen[symbol] = true;
                frequencies[symbol] = frequency;
            }

            int total = 0;
            for (int symbol = 0; symbol < 256; symbol++)
            {
                total += frequencies[symbol];
            }

            if (total != TableSize)
            {
                throw new InvalidDataException("Serialized tANS frequency table is invalid.");
            }

            int[] symbolTable = BuildSymbolTable(frequencies, mode);
            DecodeTable table = BuildDecodeTable(frequencies, symbolTable);
            int initialState = (int)BitUtil.ReadUnsigned(input, TableLog);
            if (initialState >= TableSize)
            {
                throw new InvalidDataException("tANS initial state is out of range.");
            }

            int state = initialState;
            for (int index = 0; index < length; index++)
            {
                int symbol = table.Symbol[state];
                output.WriteByte((byte)symbol);
                int bits = table.Bits[state];
                int bitsValue = (int)BitUtil.ReadUnsigned(input, bits);
                state = table.Base[state] + bitsValue;
                if (state < 0 || state >= TableSize)
                {
                    throw new InvalidDataException("tANS transition state is out of range.");
                }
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

        private static void WriteFrequencyTable(IBitOutputStream output, int[] frequencies, List<int> presentSymbols)
        {
            output.WriteByte((byte)((presentSymbols.Count >> 8) & ByteMask));
            output.WriteByte((byte)(presentSymbols.Count & ByteMask));
            for (int index = 0; index < presentSymbols.Count; index++)
            {
                int symbol = presentSymbols[index];
                output.WriteByte((byte)(symbol & ByteMask));
                output.WriteByte((byte)((frequencies[symbol] >> 8) & ByteMask));
                output.WriteByte((byte)(frequencies[symbol] & ByteMask));
            }
        }

        private static int[] BuildSymbolTable(int[] frequencies, TansSpreadMode mode)
        {
            int[] table = new int[TableSize];
            if (mode == TansSpreadMode.Contiguous)
            {
                int position = 0;
                for (int symbol = 0; symbol < frequencies.Length; symbol++)
                {
                    for (int occurrence = 0; occurrence < frequencies[symbol]; occurrence++)
                    {
                        table[position++] = symbol;
                    }
                }

                return table;
            }

            int step = (TableSize >> 1) + (TableSize >> 3) + 3;
            int nextPosition = 0;
            for (int symbol = 0; symbol < frequencies.Length; symbol++)
            {
                for (int occurrence = 0; occurrence < frequencies[symbol]; occurrence++)
                {
                    table[nextPosition] = symbol;
                    nextPosition = (nextPosition + step) & TableMask;
                }
            }

            return table;
        }

        private static int FloorLog2(int value)
        {
            int current = value;
            int result = 0;
            while (current > 1)
            {
                current /= 2;
                result++;
            }

            return result;
        }

        private static DecodeTable BuildDecodeTable(int[] frequencies, int[] symbolTable)
        {
            int[] nextState = new int[frequencies.Length];
            Array.Copy(frequencies, nextState, frequencies.Length);
            DecodeTable table = new DecodeTable();
            for (int state = 0; state < TableSize; state++)
            {
                int currentSymbol = symbolTable[state];
                int next = nextState[currentSymbol];
                nextState[currentSymbol] = next + 1;
                if (next <= 0 || next > (TableSize << 1) - 1)
                {
                    throw new InvalidOperationException("Invalid tANS transition construction.");
                }

                int nbBits = TableLog - FloorLog2(next);
                if (nbBits < 0 || nbBits > TableLog)
                {
                    throw new InvalidOperationException("Invalid tANS bit count.");
                }

                int newBase = (next << nbBits) - TableSize;
                if (newBase < 0 || newBase + (1 << nbBits) > TableSize)
                {
                    throw new InvalidOperationException("Invalid tANS decode range.");
                }

                table.Symbol[state] = currentSymbol;
                table.Bits[state] = nbBits;
                table.Base[state] = newBase;
            }

            return table;
        }

        private static EncodeEntry[][] BuildEncodeTable(DecodeTable decodeTable)
        {
            List<EncodeEntry>[] buckets = new List<EncodeEntry>[256];
            for (int symbol = 0; symbol < 256; symbol++)
            {
                buckets[symbol] = new List<EncodeEntry>();
            }

            for (int state = 0; state < TableSize; state++)
            {
                buckets[decodeTable.Symbol[state]].Add(new EncodeEntry(decodeTable.Base[state], decodeTable.Bits[state], state));
            }

            EncodeEntry[][] result = new EncodeEntry[256][];
            for (int symbol = 0; symbol < 256; symbol++)
            {
                List<EncodeEntry> bucket = buckets[symbol];
                bucket.Sort(delegate (EncodeEntry first, EncodeEntry second) { return first.Base.CompareTo(second.Base); });
                int expected = 0;
                for (int index = 0; index < bucket.Count; index++)
                {
                    EncodeEntry entry = bucket[index];
                    if (entry.Base != expected)
                    {
                        throw new InvalidOperationException("tANS encode ranges do not partition the state table.");
                    }

                    expected += 1 << entry.Bits;
                }

                result[symbol] = bucket.ToArray();
            }

            return result;
        }

        private static EncodeEntry FindEncodeEntry(EncodeEntry[] entries, int state)
        {
            if (entries.Length == 0)
            {
                throw new ArgumentException("Symbol is absent from tANS table.");
            }

            int low = 0;
            int high = entries.Length - 1;
            while (low <= high)
            {
                int middle = (low + high) >> 1;
                EncodeEntry entry = entries[middle];
                if (state < entry.Base)
                {
                    high = middle - 1;
                }
                else if (state >= entry.Base + (1 << entry.Bits))
                {
                    low = middle + 1;
                }
                else
                {
                    return entry;
                }
            }

            throw new ArgumentException("tANS encode state is not covered by the symbol table.");
        }

        private sealed class DecodeTable
        {
            public readonly int[] Symbol = new int[TableSize];
            public readonly int[] Bits = new int[TableSize];
            public readonly int[] Base = new int[TableSize];
        }

        private struct EncodeEntry
        {
            public EncodeEntry(int baseValue, int bits, int state)
            {
                Base = baseValue;
                Bits = bits;
                State = state;
            }

            public int Base { get; }

            public int Bits { get; }

            public int State { get; }
        }
    }
}
