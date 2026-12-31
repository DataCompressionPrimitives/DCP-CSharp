using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Codecs;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Symbols
{
    /// <summary>Canonical Huffman codec for sequences of unique Symbol instances.</summary>
    /// <typeparam name="T">The symbol type.</typeparam>
    public sealed class SymbolSequenceCodec<T>
        where T : Symbol
    {
        private readonly Func<int, T> symbolFactory;
        private readonly Func<T, int> symbolKey;

        /// <summary>Creates a symbol sequence codec using <see cref="Symbol.Key"/> for keys.</summary>
        public SymbolSequenceCodec(Func<int, T> symbolFactory)
            : this(symbolFactory, delegate (T symbol) { return symbol.Key; })
        {
        }

        /// <summary>Creates a symbol sequence codec with an explicit key selector.</summary>
        public SymbolSequenceCodec(Func<int, T> symbolFactory, Func<T, int> symbolKey)
        {
            if (symbolFactory == null)
            {
                throw new ArgumentNullException(nameof(symbolFactory), "Symbol factory and key must not be null.");
            }

            if (symbolKey == null)
            {
                throw new ArgumentNullException(nameof(symbolKey), "Symbol factory and key must not be null.");
            }

            this.symbolFactory = symbolFactory;
            this.symbolKey = symbolKey;
        }

        /// <summary>Encodes a sequence of symbols using a canonical Huffman table.</summary>
        public void WriteTo(IBitOutputStream output, IEnumerable<T> symbols)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (symbols == null)
            {
                throw new ArgumentNullException(nameof(symbols), "Symbol sequence must not be null.");
            }

            List<T> values = new List<T>();
            foreach (T symbol in symbols)
            {
                if (symbol == null)
                {
                    throw new ArgumentException("Symbol sequence must not contain null.", nameof(symbols));
                }

                values.Add(symbol);
            }

            Dictionary<int, int> frequencyByKey = new Dictionary<int, int>();
            for (int index = 0; index < values.Count; index++)
            {
                int key = symbolKey(values[index]);
                int frequency;
                if (frequencyByKey.TryGetValue(key, out frequency))
                {
                    frequencyByKey[key] = frequency + 1;
                }
                else
                {
                    frequencyByKey[key] = 1;
                }
            }

            new UnsignedInteger((ulong)values.Count, 32).WriteTo(output);
            if (values.Count == 0)
            {
                return;
            }

            List<int> frequencyKeys = new List<int>(frequencyByKey.Keys);
            frequencyKeys.Sort();
            int[] symbolsByKey = frequencyKeys.ToArray();
            long[] weights = new long[symbolsByKey.Length];
            for (int index = 0; index < symbolsByKey.Length; index++)
            {
                weights[index] = frequencyByKey[symbolsByKey[index]];
            }

            CanonicalHuffmanTable table = CanonicalHuffman.Build(
                symbolsByKey,
                weights,
                CanonicalHuffman.MaximumCodeBits);
            new UnsignedInteger((ulong)table.SymbolCount, 32).WriteTo(output);
            for (int entry = 0; entry < table.SymbolCount; entry++)
            {
                int key = table.SymbolAt(entry);
                uint unsignedKey = unchecked((uint)key);
                new UnsignedInteger(unsignedKey, 32).WriteTo(output);
                new UnsignedInteger((ulong)table.LengthAt(entry), 16).WriteTo(output);
            }

            for (int index = 0; index < values.Count; index++)
            {
                table.WriteSymbol(output, symbolKey(values[index]));
            }
        }

        /// <summary>Decodes a canonical Huffman symbol sequence and reconstructs symbols with the factory.</summary>
        public T[] ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong symbolCountLong = new UnsignedInteger(32).ReadFrom(input).Value;
            if (symbolCountLong > (ulong)int.MaxValue)
            {
                throw new InvalidDataException("Symbol count out of range: " + symbolCountLong);
            }

            int symbolCount = (int)symbolCountLong;
            T[] result = new T[symbolCount];
            if (symbolCount == 0)
            {
                return result;
            }

            ulong alphabetSizeLong = new UnsignedInteger(32).ReadFrom(input).Value;
            if (alphabetSizeLong < 1UL || alphabetSizeLong > (ulong)int.MaxValue)
            {
                throw new InvalidDataException("Symbol alphabet size out of range: " + alphabetSizeLong);
            }

            int alphabetSize = (int)alphabetSizeLong;
            int[] symbolsByKey = new int[alphabetSize];
            int[] lengths = new int[alphabetSize];
            for (int entry = 0; entry < alphabetSize; entry++)
            {
                ulong rawKey = new UnsignedInteger(32).ReadFrom(input).Value;
                int key = rawKey >= 2147483648UL ? (int)((long)rawKey - 4294967296L) : (int)rawKey;
                int length = (int)new UnsignedInteger(16).ReadFrom(input).Value;
                symbolsByKey[entry] = key;
                lengths[entry] = length;
            }

            CanonicalHuffmanTable table = CanonicalHuffman.FromCodeLengths(symbolsByKey, lengths);
            for (int index = 0; index < symbolCount; index++)
            {
                int key = table.ReadSymbol(input);
                T symbol = symbolFactory(key);
                if (symbol == null)
                {
                    throw new InvalidDataException("Symbol factory returned null for key: " + key);
                }

                result[index] = symbol;
            }

            return result;
        }
    }
}
