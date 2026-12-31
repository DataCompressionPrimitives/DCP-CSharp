using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Tunstall variable-to-fixed codec for byte arrays.</summary>
    public sealed class TunstallCodec : IBitStreamCodec<long?>, IByteCodec, IBufferingBitStreamCodec
    {
        private const int PaddingSymbol = 0;
        private readonly int codeBits;

        /// <summary>Creates a Tunstall codec with a codeword width in range 1-16 (default 8).</summary>
        public TunstallCodec(int codeBits = 8)
        {
            if (codeBits < 1 || codeBits > 16)
            {
                throw new ArgumentOutOfRangeException(nameof(codeBits), "Code width must be in range 1-16. Width: " + codeBits);
            }

            this.codeBits = codeBits;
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

            int length = CodecSupport.CheckedLength(hint, "Tunstall");
            if (length == 0)
            {
                return;
            }

            byte[] bytes = CodecSupport.ReadBytes(input, length);
            int[] frequencies = new int[256];
            for (int index = 0; index < bytes.Length; index++)
            {
                frequencies[bytes[index]]++;
            }

            if (frequencies[PaddingSymbol] == 0)
            {
                frequencies[PaddingSymbol] = 1;
            }

            List<int> alphabet = new List<int>();
            int totalFrequency = 0;
            for (int symbol = 0; symbol < 256; symbol++)
            {
                if (frequencies[symbol] > 0)
                {
                    alphabet.Add(symbol);
                    totalFrequency += frequencies[symbol];
                }
            }

            int alphabetSize = alphabet.Count;
            int maximumLeaves = 1 << codeBits;
            if (alphabetSize > maximumLeaves)
            {
                throw new ArgumentException("Alphabet size " + alphabetSize + " exceeds codeword capacity " + maximumLeaves + ". codeBits: " + codeBits);
            }

            double[] symbolProbabilities = new double[alphabetSize];
            for (int index = 0; index < alphabetSize; index++)
            {
                symbolProbabilities[index] = (double)frequencies[alphabet[index]] / totalFrequency;
            }

            int sequenceCounter = 0;
            List<TunstallNode> rootChildren = new List<TunstallNode>();
            TunstallLeafQueue leafQueue = new TunstallLeafQueue();
            for (int index = 0; index < alphabetSize; index++)
            {
                TunstallNode leaf = new TunstallNode(alphabet[index], null, symbolProbabilities[index], sequenceCounter++);
                rootChildren.Add(leaf);
                leafQueue.Push(leaf);
            }

            TunstallNode root = new TunstallNode(-1, rootChildren, 1.0, sequenceCounter++);
            int leafCount = alphabetSize;
            while (alphabetSize > 1 && !leafQueue.IsEmpty)
            {
                TunstallNode bestLeaf = leafQueue.Peek();
                if (bestLeaf.Probability <= 0.0 || leafCount + (alphabetSize - 1) > maximumLeaves)
                {
                    break;
                }

                leafQueue.Poll();
                List<TunstallNode> newChildren = new List<TunstallNode>();
                for (int index = 0; index < alphabetSize; index++)
                {
                    TunstallNode child = new TunstallNode(alphabet[index], null, bestLeaf.Probability * symbolProbabilities[index], sequenceCounter++);
                    newChildren.Add(child);
                    leafQueue.Push(child);
                }

                TunstallNode expanded = new TunstallNode(-1, newChildren, bestLeaf.Probability, bestLeaf.Sequence);
                ReplaceChild(root, bestLeaf, expanded);
                leafCount += alphabetSize - 1;
            }

            List<TunstallNode> leaves = new List<TunstallNode>();
            AssignCodes(root, leaves);
            BitUtil.WriteUnsigned(output, (ulong)codeBits, 8);
            BitUtil.WriteUnsigned(output, (ulong)alphabetSize, 16);
            for (int index = 0; index < alphabetSize; index++)
            {
                BitUtil.WriteUnsigned(output, (ulong)alphabet[index], 8);
            }

            WriteTree(output, root, 0);
            TunstallNode currentNode = root;
            for (int index = 0; index < bytes.Length; index++)
            {
                int symbol = bytes[index];
                currentNode = FindChild(currentNode, symbol, alphabet, alphabetSize);
                if (currentNode == null)
                {
                    throw new ArgumentException("Symbol cannot be encoded by Tunstall tree. Symbol: " + symbol);
                }

                if (currentNode.IsLeaf)
                {
                    BitUtil.WriteUnsigned(output, (ulong)currentNode.CodeIndex, codeBits);
                    currentNode = root;
                }
            }

            if (currentNode != root)
            {
                while (!currentNode.IsLeaf)
                {
                    TunstallNode paddedChild = FindChild(currentNode, PaddingSymbol, alphabet, alphabetSize);
                    if (paddedChild == null)
                    {
                        throw new InvalidOperationException("Unable to pad partial Tunstall phrase.");
                    }

                    currentNode = paddedChild;
                }

                BitUtil.WriteUnsigned(output, (ulong)currentNode.CodeIndex, codeBits);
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

            int length = CodecSupport.CheckedLength(hint, "Tunstall");
            if (length == 0)
            {
                return;
            }

            int streamCodeBits = (int)BitUtil.ReadUnsigned(input, 8);
            if (streamCodeBits < 1 || streamCodeBits > 16)
            {
                throw new InvalidDataException("Code width out of range. Width: " + streamCodeBits);
            }

            int alphabetSize = (int)BitUtil.ReadUnsigned(input, 16);
            if (alphabetSize < 1 || alphabetSize > 256)
            {
                throw new InvalidDataException("Alphabet size out of range. Size: " + alphabetSize);
            }

            List<int> alphabet = new List<int>();
            for (int index = 0; index < alphabetSize; index++)
            {
                alphabet.Add((int)BitUtil.ReadUnsigned(input, 8));
            }

            TunstallNode root = ReadTree(input, alphabetSize, 0);
            List<byte[]> leafPhrases = new List<byte[]>();
            int nextCode = 0;
            CollectPhrases(root, alphabet, new List<byte>(), leafPhrases, ref nextCode);
            if (nextCode > 1 << streamCodeBits)
            {
                throw new InvalidDataException("Tunstall dictionary exceeds code capacity.");
            }

            int decodedCount = 0;
            while (decodedCount < length)
            {
                int codeIndex = (int)BitUtil.ReadUnsigned(input, streamCodeBits);
                if (codeIndex >= leafPhrases.Count)
                {
                    throw new InvalidDataException("Tunstall code index out of range. Index: " + codeIndex);
                }

                byte[] phrase = leafPhrases[codeIndex];
                for (int index = 0; index < phrase.Length && decodedCount < length; index++)
                {
                    output.WriteByte(phrase[index]);
                    decodedCount++;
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

        private static void ReplaceChild(TunstallNode node, TunstallNode oldChild, TunstallNode newChild)
        {
            if (node.Children == null)
            {
                return;
            }

            for (int index = 0; index < node.Children.Count; index++)
            {
                if (ReferenceEquals(node.Children[index], oldChild))
                {
                    node.Children[index] = newChild;
                    return;
                }

                ReplaceChild(node.Children[index], oldChild, newChild);
            }
        }

        private static TunstallNode FindChild(TunstallNode node, int symbol, List<int> alphabet, int alphabetSize)
        {
            if (node == null || node.Children == null)
            {
                return null;
            }

            for (int index = 0; index < alphabetSize; index++)
            {
                if (alphabet[index] == symbol)
                {
                    return node.Children[index];
                }
            }

            return null;
        }

        private static void AssignCodes(TunstallNode node, List<TunstallNode> leaves)
        {
            if (node.IsLeaf)
            {
                node.CodeIndex = leaves.Count;
                leaves.Add(node);
                return;
            }

            for (int index = 0; index < node.Children.Count; index++)
            {
                AssignCodes(node.Children[index], leaves);
            }
        }

        private static void WriteTree(IBitOutputStream output, TunstallNode node, int depth)
        {
            if (depth > 1024)
            {
                throw new ArgumentException("Tunstall tree is too deep.");
            }

            if (node.IsLeaf)
            {
                output.WriteBit(Bit.False);
                BitUtil.WriteUnsigned(output, (ulong)node.Symbol, 8);
                return;
            }

            output.WriteBit(Bit.True);
            for (int index = 0; index < node.Children.Count; index++)
            {
                WriteTree(output, node.Children[index], depth + 1);
            }
        }

        private static TunstallNode ReadTree(IBitInputStream input, int alphabetSize, int depth)
        {
            if (depth > 1024)
            {
                throw new InvalidDataException("Tunstall tree is too deep.");
            }

            bool isInternal = input.ReadBit().Value;
            if (!isInternal)
            {
                return new TunstallNode((int)BitUtil.ReadUnsigned(input, 8), null, 0.0, 0);
            }

            List<TunstallNode> children = new List<TunstallNode>(alphabetSize);
            for (int index = 0; index < alphabetSize; index++)
            {
                children.Add(ReadTree(input, alphabetSize, depth + 1));
            }

            return new TunstallNode(-1, children, 0.0, 0);
        }

        private static void CollectPhrases(TunstallNode node, List<int> alphabet, List<byte> currentPhrase, List<byte[]> leafPhrases, ref int nextCode)
        {
            if (node.IsLeaf)
            {
                leafPhrases.Add(currentPhrase.ToArray());
                nextCode++;
                return;
            }

            for (int index = 0; index < node.Children.Count; index++)
            {
                currentPhrase.Add((byte)alphabet[index]);
                CollectPhrases(node.Children[index], alphabet, currentPhrase, leafPhrases, ref nextCode);
                currentPhrase.RemoveAt(currentPhrase.Count - 1);
            }
        }

        private sealed class TunstallNode
        {
            public TunstallNode(int symbol, List<TunstallNode> children, double probability, int sequence)
            {
                Symbol = symbol;
                Children = children;
                Probability = probability;
                Sequence = sequence;
                CodeIndex = -1;
            }

            public int Symbol { get; }

            public List<TunstallNode> Children { get; }

            public double Probability { get; }

            public int Sequence { get; }

            public int CodeIndex { get; set; }

            public bool IsLeaf
            {
                get { return Children == null; }
            }
        }

        private sealed class TunstallLeafQueue
        {
            private readonly List<TunstallNode> items = new List<TunstallNode>();

            public bool IsEmpty
            {
                get { return items.Count == 0; }
            }

            public TunstallNode Peek()
            {
                return items.Count > 0 ? items[0] : null;
            }

            public void Push(TunstallNode node)
            {
                items.Add(node);
                int child = items.Count - 1;
                while (child > 0)
                {
                    int parent = (child - 1) >> 1;
                    if (Before(items[parent], items[child]))
                    {
                        break;
                    }

                    TunstallNode temp = items[parent];
                    items[parent] = items[child];
                    items[child] = temp;
                    child = parent;
                }
            }

            public TunstallNode Poll()
            {
                if (items.Count == 0)
                {
                    return null;
                }

                TunstallNode root = items[0];
                int lastIndex = items.Count - 1;
                TunstallNode last = items[lastIndex];
                items.RemoveAt(lastIndex);
                if (items.Count > 0)
                {
                    items[0] = last;
                    int parent = 0;
                    int size = items.Count;
                    while (true)
                    {
                        int left = (parent * 2) + 1;
                        if (left >= size)
                        {
                            break;
                        }

                        int right = left + 1;
                        int best = left;
                        if (right < size && Before(items[right], items[left]))
                        {
                            best = right;
                        }

                        if (Before(items[parent], items[best]))
                        {
                            break;
                        }

                        TunstallNode temp = items[parent];
                        items[parent] = items[best];
                        items[best] = temp;
                        parent = best;
                    }
                }

                return root;
            }

            private static bool Before(TunstallNode first, TunstallNode second)
            {
                if (first.Probability != second.Probability)
                {
                    return first.Probability > second.Probability;
                }

                return first.Sequence < second.Sequence;
            }
        }
    }
}
