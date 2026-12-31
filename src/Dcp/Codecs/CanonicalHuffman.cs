using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Codecs
{
    /// <summary>Internal node of a canonical Huffman decoding tree.</summary>
    public sealed class CanonicalHuffmanNode
    {
        /// <summary>Creates an empty node.</summary>
        public CanonicalHuffmanNode()
        {
            Symbol = -1;
        }

        /// <summary>The leaf symbol, or -1 for an internal node.</summary>
        public int Symbol { get; set; }

        /// <summary>The zero child.</summary>
        public CanonicalHuffmanNode Zero { get; set; }

        /// <summary>The one child.</summary>
        public CanonicalHuffmanNode One { get; set; }

        /// <summary>Returns true when this node is a leaf.</summary>
        public bool IsLeaf()
        {
            return Symbol >= 0;
        }
    }

    internal sealed class HuffmanTreeNode
    {
        public HuffmanTreeNode(long weight, int minimumSymbol, CanonicalHuffmanNode node, HuffmanTreeNode zero, HuffmanTreeNode one)
        {
            Weight = weight;
            MinimumSymbol = minimumSymbol;
            Node = node;
            Zero = zero;
            One = one;
        }

        public long Weight { get; }

        public int MinimumSymbol { get; }

        public CanonicalHuffmanNode Node { get; }

        public HuffmanTreeNode Zero { get; }

        public HuffmanTreeNode One { get; }
    }

    /// <summary>Canonical Huffman table mapping symbols to canonical bit codes.</summary>
    public sealed class CanonicalHuffmanTable
    {
        private readonly int[] symbols;
        private readonly int[] lengths;
        private readonly string[] codes;
        private readonly Dictionary<int, int> indexBySymbol;
        private readonly CanonicalHuffmanNode root;
        private readonly int maximumLengthValue;

        /// <summary>Creates a table from sorted symbols, lengths, codes and root.</summary>
        public CanonicalHuffmanTable(int[] symbols, int[] lengths, string[] codes, CanonicalHuffmanNode root, int maximumLength)
        {
            this.symbols = symbols;
            this.lengths = lengths;
            this.codes = codes;
            this.root = root;
            maximumLengthValue = maximumLength;
            indexBySymbol = new Dictionary<int, int>(symbols.Length);
            for (int index = 0; index < symbols.Length; index++)
            {
                indexBySymbol[symbols[index]] = index;
            }
        }

        /// <summary>The number of symbols in this table.</summary>
        public int SymbolCount
        {
            get { return symbols.Length; }
        }

        /// <summary>Returns the symbol at the given canonical order index.</summary>
        public int SymbolAt(int index)
        {
            return symbols[index];
        }

        /// <summary>Returns the code length at the given canonical order index.</summary>
        public int LengthAt(int index)
        {
            return lengths[index];
        }

        /// <summary>Returns the code length for a symbol.</summary>
        public int CodeLength(int symbol)
        {
            int index = LookupIndex(symbol);
            if (index < 0)
            {
                throw new ArgumentException("Unknown Huffman symbol: " + symbol, nameof(symbol));
            }

            return lengths[index];
        }

        /// <summary>Returns the maximum code length in this table.</summary>
        public int MaximumLength()
        {
            return maximumLengthValue;
        }

        /// <summary>Writes a symbol's canonical code to the output stream.</summary>
        public void WriteSymbol(IBitOutputStream output, int symbol)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            int index = LookupIndex(symbol);
            if (index < 0)
            {
                throw new ArgumentException("Unknown Huffman symbol: " + symbol, nameof(symbol));
            }

            string code = codes[index];
            for (int bit = 0; bit < code.Length; bit++)
            {
                output.WriteBit(code[bit] == '1' ? Bit.True : Bit.False);
            }
        }

        /// <summary>Reads one symbol from the input stream using the canonical tree.</summary>
        public int ReadSymbol(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            CanonicalHuffmanNode node = root;
            while (node != null && !node.IsLeaf())
            {
                node = input.ReadBit().Value ? node.One : node.Zero;
                if (node == null)
                {
                    throw new InvalidDataException("Invalid canonical Huffman code in stream.");
                }
            }

            if (node == null)
            {
                throw new InvalidDataException("Invalid canonical Huffman code in stream.");
            }

            return node.Symbol;
        }

        private int LookupIndex(int symbol)
        {
            int index;
            return indexBySymbol.TryGetValue(symbol, out index) ? index : -1;
        }
    }

    /// <summary>Shared canonical Huffman code builder for dense byte and sparse symbol alphabets.</summary>
    public static class CanonicalHuffman
    {
        /// <summary>The maximum supported Huffman code length.</summary>
        public const int MaximumCodeBits = 62;

        /// <summary>Builds a canonical table from symbols and positive weights.</summary>
        public static CanonicalHuffmanTable Build(int[] symbols, long[] weights, int maximumCodeBits)
        {
            if (symbols == null)
            {
                throw new ArgumentNullException(nameof(symbols));
            }

            if (weights == null)
            {
                throw new ArgumentNullException(nameof(weights));
            }

            if (symbols.Length == 0 || symbols.Length != weights.Length)
            {
                throw new ArgumentException("Huffman symbols and weights must be non-empty and equal.");
            }

            if (maximumCodeBits < 1 || maximumCodeBits > MaximumCodeBits)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumCodeBits), "Invalid maximum Huffman code length.");
            }

            Dictionary<int, int> positionBySymbol = new Dictionary<int, int>(symbols.Length);
            List<HuffmanTreeNode> queue = new List<HuffmanTreeNode>();
            for (int index = 0; index < symbols.Length; index++)
            {
                if (weights[index] <= 0)
                {
                    throw new ArgumentException("Huffman symbol weights must be positive.", nameof(weights));
                }

                if (positionBySymbol.ContainsKey(symbols[index]))
                {
                    throw new ArgumentException("Duplicate Huffman symbol: " + symbols[index], nameof(symbols));
                }

                positionBySymbol[symbols[index]] = index;
                CanonicalHuffmanNode leaf = new CanonicalHuffmanNode();
                leaf.Symbol = symbols[index];
                Push(queue, new HuffmanTreeNode(weights[index], symbols[index], leaf, null, null));
            }

            while (queue.Count > 1)
            {
                HuffmanTreeNode zero = Poll(queue);
                HuffmanTreeNode one = Poll(queue);
                CanonicalHuffmanNode parentNode = new CanonicalHuffmanNode();
                parentNode.Zero = zero.Node;
                parentNode.One = one.Node;
                Push(queue, new HuffmanTreeNode(zero.Weight + one.Weight, Math.Min(zero.MinimumSymbol, one.MinimumSymbol), parentNode, zero, one));
            }

            int[] lengths = new int[symbols.Length];
            AssignLengths(queue[0], 0, lengths, positionBySymbol);
            for (int index = 0; index < lengths.Length; index++)
            {
                int length = lengths[index];
                if (length < 1 || length > maximumCodeBits)
                {
                    throw new InvalidDataException("Huffman code length out of range: " + length);
                }
            }

            List<int> order = new List<int>(symbols.Length);
            for (int index = 0; index < symbols.Length; index++)
            {
                order.Add(index);
            }

            order.Sort(delegate (int first, int second)
            {
                if (lengths[first] != lengths[second])
                {
                    return lengths[first] - lengths[second];
                }

                if (symbols[first] != symbols[second])
                {
                    return symbols[first] - symbols[second];
                }

                return 0;
            });

            int[] sortedSymbols = new int[symbols.Length];
            int[] sortedLengths = new int[symbols.Length];
            for (int position = 0; position < order.Count; position++)
            {
                int original = order[position];
                sortedSymbols[position] = symbols[original];
                sortedLengths[position] = lengths[original];
            }

            return BuildFromLengths(sortedSymbols, sortedLengths, maximumCodeBits);
        }

        /// <summary>Builds a canonical table from symbols and explicit code lengths.</summary>
        public static CanonicalHuffmanTable FromCodeLengths(int[] symbols, int[] lengths)
        {
            if (symbols == null)
            {
                throw new ArgumentNullException(nameof(symbols));
            }

            if (lengths == null)
            {
                throw new ArgumentNullException(nameof(lengths));
            }

            if (symbols.Length == 0 || symbols.Length != lengths.Length)
            {
                throw new ArgumentException("Huffman symbols and lengths must be non-empty and equal.");
            }

            List<int> order = new List<int>(symbols.Length);
            for (int index = 0; index < symbols.Length; index++)
            {
                order.Add(index);
            }

            order.Sort(delegate (int first, int second)
            {
                if (lengths[first] != lengths[second])
                {
                    return lengths[first] - lengths[second];
                }

                if (symbols[first] != symbols[second])
                {
                    return symbols[first] - symbols[second];
                }

                return 0;
            });

            int[] sortedSymbols = new int[symbols.Length];
            int[] sortedLengths = new int[symbols.Length];
            for (int position = 0; position < order.Count; position++)
            {
                int original = order[position];
                int length = lengths[original];
                if (length < 1 || length > MaximumCodeBits)
                {
                    throw new ArgumentException("Invalid Huffman code length: " + length, nameof(lengths));
                }

                sortedSymbols[position] = symbols[original];
                sortedLengths[position] = length;
            }

            return BuildFromLengths(sortedSymbols, sortedLengths, MaximumCodeBits);
        }

        private static CanonicalHuffmanTable BuildFromLengths(int[] symbols, int[] lengths, int maximumCodeBits)
        {
            string[] codes = new string[symbols.Length];
            string nextCode = "0";
            int previousLength = 0;
            int maximumLength = 1;
            for (int index = 0; index < symbols.Length; index++)
            {
                int length = lengths[index];
                if (length < 1 || length > maximumCodeBits)
                {
                    throw new ArgumentException("Huffman code length out of range: " + length, nameof(lengths));
                }

                int shift = length - previousLength;
                if (nextCode != "0" && shift > 0)
                {
                    nextCode += Zeros(shift);
                }

                if (length < MaximumCodeBits)
                {
                    int normalizedLength = nextCode == "0" ? 0 : nextCode.Length;
                    if (normalizedLength > length)
                    {
                        throw new InvalidDataException("Canonical Huffman table overflows.");
                    }
                }

                string bits;
                if (nextCode.Length > length)
                {
                    bits = nextCode.Substring(nextCode.Length - length);
                }
                else
                {
                    bits = PadLeft(nextCode, length);
                }

                codes[index] = bits;
                nextCode = IncrementBinary(nextCode);
                previousLength = length;
                if (length > maximumLength)
                {
                    maximumLength = length;
                }
            }

            CanonicalHuffmanNode root = new CanonicalHuffmanNode();
            for (int index = 0; index < symbols.Length; index++)
            {
                CanonicalHuffmanNode node = root;
                string bits = codes[index];
                int length = lengths[index];
                for (int bit = 0; bit < length; bit++)
                {
                    bool one = bits[bit] == '1';
                    if (node.IsLeaf())
                    {
                        throw new InvalidDataException("Huffman table has a prefix conflict.");
                    }

                    if (one)
                    {
                        if (node.One == null)
                        {
                            node.One = new CanonicalHuffmanNode();
                        }

                        node = node.One;
                    }
                    else
                    {
                        if (node.Zero == null)
                        {
                            node.Zero = new CanonicalHuffmanNode();
                        }

                        node = node.Zero;
                    }
                }

                if (node.IsLeaf() || node.Zero != null || node.One != null)
                {
                    throw new InvalidDataException("Huffman table has duplicate codes.");
                }

                node.Symbol = symbols[index];
            }

            return new CanonicalHuffmanTable(symbols, lengths, codes, root, maximumLength);
        }

        private static void AssignLengths(HuffmanTreeNode node, int depth, int[] lengths, Dictionary<int, int> positionBySymbol)
        {
            if (node == null)
            {
                return;
            }

            if (node.Node.IsLeaf())
            {
                int position;
                if (!positionBySymbol.TryGetValue(node.Node.Symbol, out position))
                {
                    throw new InvalidDataException("Missing Huffman symbol position.");
                }

                lengths[position] = Math.Max(1, depth);
                return;
            }

            AssignLengths(node.Zero, depth + 1, lengths, positionBySymbol);
            AssignLengths(node.One, depth + 1, lengths, positionBySymbol);
        }

        private static void Push(List<HuffmanTreeNode> queue, HuffmanTreeNode node)
        {
            queue.Add(node);
            int child = queue.Count - 1;
            while (child > 0)
            {
                int parent = (child - 1) >> 1;
                if (Compare(queue[parent], queue[child]) <= 0)
                {
                    break;
                }

                HuffmanTreeNode temp = queue[parent];
                queue[parent] = queue[child];
                queue[child] = temp;
                child = parent;
            }
        }

        private static HuffmanTreeNode Poll(List<HuffmanTreeNode> queue)
        {
            HuffmanTreeNode root = queue[0];
            int lastIndex = queue.Count - 1;
            HuffmanTreeNode last = queue[lastIndex];
            queue.RemoveAt(lastIndex);
            if (queue.Count > 0)
            {
                queue[0] = last;
                int parent = 0;
                int size = queue.Count;
                while (true)
                {
                    int left = (parent * 2) + 1;
                    if (left >= size)
                    {
                        break;
                    }

                    int right = left + 1;
                    int best = left;
                    if (right < size && Compare(queue[right], queue[left]) < 0)
                    {
                        best = right;
                    }

                    if (Compare(queue[parent], queue[best]) <= 0)
                    {
                        break;
                    }

                    HuffmanTreeNode temp = queue[parent];
                    queue[parent] = queue[best];
                    queue[best] = temp;
                    parent = best;
                }
            }

            return root;
        }

        private static int Compare(HuffmanTreeNode first, HuffmanTreeNode second)
        {
            if (first.Weight != second.Weight)
            {
                return first.Weight < second.Weight ? -1 : 1;
            }

            if (first.MinimumSymbol != second.MinimumSymbol)
            {
                return first.MinimumSymbol < second.MinimumSymbol ? -1 : 1;
            }

            return 0;
        }

        private static string Zeros(int count)
        {
            char[] chars = new char[count];
            for (int index = 0; index < count; index++)
            {
                chars[index] = '0';
            }

            return new string(chars);
        }

        private static string PadLeft(string value, int length)
        {
            string result = value;
            while (result.Length < length)
            {
                result = "0" + result;
            }

            return result;
        }

        private static string IncrementBinary(string value)
        {
            char[] chars = value.ToCharArray();
            int index = chars.Length - 1;
            while (index >= 0)
            {
                if (chars[index] == '0')
                {
                    chars[index] = '1';
                    return new string(chars);
                }

                chars[index] = '0';
                index--;
            }

            return "1" + new string(chars);
        }
    }
}
