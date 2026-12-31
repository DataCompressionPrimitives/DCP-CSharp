using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>
    /// A node of a serialized prefix-code tree.
    /// </summary>
    public sealed class PrefixNode
    {
        /// <summary>Creates a prefix tree node.</summary>
        public PrefixNode(int symbol, long weight, int minSymbol, PrefixNode left, PrefixNode right)
        {
            Symbol = symbol;
            Weight = weight;
            MinSymbol = minSymbol;
            Left = left;
            Right = right;
        }

        /// <summary>The byte symbol for a leaf, or -1 for an internal node.</summary>
        public int Symbol { get; }

        /// <summary>The symbol weight.</summary>
        public long Weight { get; }

        /// <summary>The smallest symbol in this subtree.</summary>
        public int MinSymbol { get; }

        /// <summary>The zero child, or null for a leaf.</summary>
        public PrefixNode Left { get; }

        /// <summary>The one child, or null for a leaf.</summary>
        public PrefixNode Right { get; }

        /// <summary>Returns true when this node is a leaf.</summary>
        public bool IsLeaf
        {
            get { return Left == null && Right == null; }
        }

        /// <summary>Creates a leaf node.</summary>
        public static PrefixNode Leaf(int symbol, long weight)
        {
            return new PrefixNode(symbol, weight, symbol, null, null);
        }

        /// <summary>Creates an internal node from two children.</summary>
        public static PrefixNode Internal(PrefixNode left, PrefixNode right)
        {
            if (left == null)
            {
                throw new ArgumentNullException(nameof(left));
            }

            if (right == null)
            {
                throw new ArgumentNullException(nameof(right));
            }

            return new PrefixNode(-1, left.Weight + right.Weight, Math.Min(left.MinSymbol, right.MinSymbol), left, right);
        }
    }

    /// <summary>
    /// Shared prefix-code tree serialization and payload helpers.
    /// </summary>
    public sealed class PrefixCodecSupport
    {
        private const int MaximumTreeDepth = DcpConstants.SymbolCount;

        /// <summary>Encodes the tree and payload for a non-empty byte array.</summary>
        public void EncodePrefixPayload(IBitOutputStream output, byte[] data, PrefixNode root)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (data.Length == 0)
            {
                return;
            }

            if (root == null)
            {
                throw new ArgumentNullException(nameof(root), "Tree must not be null for non-empty input.");
            }

            WriteTree(output, root, 0);
            string[] codePaths = BuildCodePaths(root);
            for (int index = 0; index < data.Length; index++)
            {
                int symbol = data[index];
                string codePath = codePaths[symbol];
                if (codePath == null)
                {
                    throw new ArgumentException("Symbol not present in code table. Symbol: " + symbol, nameof(data));
                }

                for (int pathIndex = 0; pathIndex < codePath.Length; pathIndex++)
                {
                    output.WriteBit(codePath[pathIndex] == '1' ? Bit.True : Bit.False);
                }
            }
        }

        /// <summary>Decodes the tree and exactly the requested number of symbols.</summary>
        public void DecodePrefixPayload(IBitInputStream input, IBitOutputStream output, int length)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (length < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(length));
            }

            if (length == 0)
            {
                return;
            }

            PrefixNode root = ReadTree(input, 0);
            for (int index = 0; index < length; index++)
            {
                output.WriteByte((byte)DecodeSymbol(input, root));
            }
        }

        /// <summary>Builds a Huffman tree from byte frequencies.</summary>
        public static PrefixNode BuildTreeFromFrequencies(long[] frequencies)
        {
            if (frequencies == null)
            {
                throw new ArgumentNullException(nameof(frequencies));
            }

            if (frequencies.Length < DcpConstants.SymbolCount)
            {
                throw new ArgumentException("Frequency table must contain at least 256 entries.", nameof(frequencies));
            }

            List<PrefixNode> queue = new List<PrefixNode>();
            for (int symbol = 0; symbol < DcpConstants.SymbolCount; symbol++)
            {
                long weight = frequencies[symbol];
                if (weight < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(frequencies), "Frequency must be non-negative.");
                }

                if (weight > 0)
                {
                    Push(queue, PrefixNode.Leaf(symbol, weight));
                }
            }

            while (queue.Count > 1)
            {
                PrefixNode first = Pop(queue);
                PrefixNode second = Pop(queue);
                Push(queue, PrefixNode.Internal(first, second));
            }

            return queue.Count > 0 ? Pop(queue) : null;
        }

        /// <summary>Compares two prefix nodes by weight and then minimum symbol.</summary>
        public static int Compare(PrefixNode first, PrefixNode second)
        {
            if (first.Weight != second.Weight)
            {
                return first.Weight < second.Weight ? -1 : 1;
            }

            if (first.MinSymbol != second.MinSymbol)
            {
                return first.MinSymbol < second.MinSymbol ? -1 : 1;
            }

            return 0;
        }

        private static void Push(List<PrefixNode> queue, PrefixNode node)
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

                PrefixNode temp = queue[parent];
                queue[parent] = queue[child];
                queue[child] = temp;
                child = parent;
            }
        }

        private static PrefixNode Pop(List<PrefixNode> queue)
        {
            PrefixNode root = queue[0];
            int lastIndex = queue.Count - 1;
            PrefixNode last = queue[lastIndex];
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

                    PrefixNode temp = queue[parent];
                    queue[parent] = queue[best];
                    queue[best] = temp;
                    parent = best;
                }
            }

            return root;
        }

        private void WriteTree(IBitOutputStream output, PrefixNode node, int depth)
        {
            if (depth > MaximumTreeDepth)
            {
                throw new InvalidDataException("Prefix tree is too deep.");
            }

            if (node.IsLeaf)
            {
                output.WriteBit(Bit.False);
                BitUtil.WriteUnsigned(output, (ulong)node.Symbol, DcpConstants.BitsInAByte);
            }
            else
            {
                output.WriteBit(Bit.True);
                WriteTree(output, node.Left, depth + 1);
                WriteTree(output, node.Right, depth + 1);
            }
        }

        private PrefixNode ReadTree(IBitInputStream input, int depth)
        {
            if (depth > MaximumTreeDepth)
            {
                throw new InvalidDataException("Prefix tree is too deep.");
            }

            bool isInternal = input.ReadBit().Value;
            if (!isInternal)
            {
                int symbol = (int)BitUtil.ReadUnsigned(input, DcpConstants.BitsInAByte);
                return PrefixNode.Leaf(symbol, 0);
            }

            PrefixNode left = ReadTree(input, depth + 1);
            PrefixNode right = ReadTree(input, depth + 1);
            return PrefixNode.Internal(left, right);
        }

        private static string[] BuildCodePaths(PrefixNode root)
        {
            string[] codePaths = new string[DcpConstants.SymbolCount];
            FillCodePaths(root, string.Empty, codePaths);
            return codePaths;
        }

        private static void FillCodePaths(PrefixNode node, string prefix, string[] codePaths)
        {
            if (node.IsLeaf)
            {
                if (node.Symbol < 0 || node.Symbol > DcpConstants.MaximumSymbolValue)
                {
                    throw new InvalidDataException("Symbol out of range. Symbol: " + node.Symbol);
                }

                codePaths[node.Symbol] = prefix;
                return;
            }

            FillCodePaths(node.Left, prefix + "0", codePaths);
            FillCodePaths(node.Right, prefix + "1", codePaths);
        }

        private static int DecodeSymbol(IBitInputStream input, PrefixNode root)
        {
            PrefixNode node = root;
            while (!node.IsLeaf)
            {
                node = input.ReadBit().Value ? node.Right : node.Left;
                if (node == null)
                {
                    throw new InvalidDataException("Invalid prefix code in stream.");
                }
            }

            return node.Symbol;
        }
    }
}
