using System;
using System.Collections.Generic;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Objects;
using Dcp.Primitives;

namespace Dcp.Symbols
{
    /// <summary>Symbol table mapping strings to dense numeric codes with occurrence statistics and SerDe.</summary>
    public sealed class SymbolTable : IBitStreamSerializable<SymbolTable>
    {
        private readonly Dictionary<string, int> codeBySymbol = new Dictionary<string, int>();
        private readonly List<string> symbolByCode = new List<string>();
        private readonly List<long> occurrences = new List<long>();

        /// <summary>Adds an occurrence of a symbol and returns its dense code.</summary>
        public int Add(string symbol)
        {
            if (symbol == null)
            {
                throw new ArgumentNullException(nameof(symbol));
            }

            int code;
            if (!codeBySymbol.TryGetValue(symbol, out code))
            {
                code = symbolByCode.Count;
                if (code == int.MaxValue)
                {
                    throw new InvalidOperationException("Symbol table capacity exceeded.");
                }

                codeBySymbol[symbol] = code;
                symbolByCode.Add(symbol);
                occurrences.Add(0);
            }

            occurrences[code] = occurrences[code] + 1;
            return code;
        }

        /// <summary>Returns the code for a symbol, or null when absent.</summary>
        public int? GetCode(string symbol)
        {
            int code;
            return symbol != null && codeBySymbol.TryGetValue(symbol, out code) ? code : (int?)null;
        }

        /// <summary>Returns the symbol for a code.</summary>
        public string GetSymbol(int code)
        {
            if (code < 0 || code >= symbolByCode.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(code), "Symbol code out of range: " + code);
            }

            return symbolByCode[code];
        }

        /// <summary>Returns the occurrence count for a code.</summary>
        public long GetOccurrences(int code)
        {
            if (code < 0 || code >= occurrences.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(code), "Symbol code out of range: " + code);
            }

            return occurrences[code];
        }

        /// <summary>The number of distinct symbols.</summary>
        public int Size
        {
            get { return symbolByCode.Count; }
        }

        /// <summary>Returns a copy of symbols ordered by code.</summary>
        public List<string> Symbols()
        {
            return new List<string>(symbolByCode);
        }

        /// <inheritdoc />
        public SymbolTable ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong countValue = BitUtil.ReadUnsigned(input, 32);
            if (countValue > int.MaxValue)
            {
                throw new System.IO.InvalidDataException("Symbol count out of range: " + countValue);
            }

            SymbolTable table = new SymbolTable();
            for (int index = 0; index < (int)countValue; index++)
            {
                ulong byteLengthValue = BitUtil.ReadUnsigned(input, 32);
                if (byteLengthValue > int.MaxValue)
                {
                    throw new System.IO.InvalidDataException("Symbol byte length out of range: " + byteLengthValue);
                }

                byte[] bytes = new byte[(int)byteLengthValue];
                input.ReadBytes(bytes, 0, bytes.Length);
                ulong occurrenceValue = BitUtil.ReadUnsigned(input, 64);
                if (occurrenceValue > long.MaxValue)
                {
                    throw new System.IO.InvalidDataException("Symbol occurrence count out of range.");
                }

                string symbol = TextCodec.DecodeUtf8(bytes);
                int code = table.Add(symbol);
                table.occurrences[code] = (long)occurrenceValue;
            }

            return table;
        }

        /// <inheritdoc />
        public void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            BitUtil.WriteUnsigned(output, (ulong)symbolByCode.Count, 32);
            for (int code = 0; code < symbolByCode.Count; code++)
            {
                byte[] bytes = TextCodec.EncodeUtf8(symbolByCode[code]);
                BitUtil.WriteUnsigned(output, (ulong)bytes.Length, 32);
                output.WriteBytes(bytes, 0, bytes.Length);
                BitUtil.WriteUnsigned(output, (ulong)occurrences[code], 64);
            }
        }
    }
}
