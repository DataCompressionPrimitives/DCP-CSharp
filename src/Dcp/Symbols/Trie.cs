using System;
using System.Collections.Generic;

namespace Dcp.Symbols
{
    /// <summary>Generic token trie supporting insertion, lookup, prefix lookup and longest-prefix search.</summary>
    public class Trie<T>
    {
        private sealed class TrieChild
        {
            public TrieChild(T token, TrieNode node)
            {
                Token = token;
                Node = node;
            }

            public T Token { get; }

            public TrieNode Node { get; }
        }

        private sealed class TrieNode
        {
            public readonly List<TrieChild> Children = new List<TrieChild>();
            public bool Terminal;
            public int Value = -1;
        }

        private readonly TrieNode root = new TrieNode();
        private int sizeValue;

        /// <summary>Inserts a token sequence with an optional length and terminal code.</summary>
        public void Insert(IEnumerable<T> value, int? length = null, int code = -1)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            List<T> tokens = new List<T>(value);
            int resolvedLength = length ?? tokens.Count;
            if (resolvedLength < 0 || resolvedLength > tokens.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(length), "Invalid sequence length: " + resolvedLength);
            }

            TrieNode node = root;
            for (int index = 0; index < resolvedLength; index++)
            {
                T token = tokens[index];
                if (token == null)
                {
                    throw new ArgumentException("Trie tokens must not be null.", nameof(value));
                }

                TrieNode child = FindChild(node, token);
                if (child == null)
                {
                    child = new TrieNode();
                    node.Children.Add(new TrieChild(token, child));
                }

                node = child;
            }

            if (!node.Terminal)
            {
                node.Terminal = true;
                sizeValue++;
            }

            node.Value = code;
        }

        /// <summary>Reports whether the exact sequence is a terminal entry.</summary>
        public bool Contains(IEnumerable<T> value)
        {
            if (value == null)
            {
                return false;
            }

            List<T> tokens = new List<T>(value);
            TrieNode node = FindNode(tokens, tokens.Count);
            return node != null && node.Terminal;
        }

        /// <summary>Reports whether any entry begins with the sequence.</summary>
        public bool StartsWith(IEnumerable<T> prefix)
        {
            if (prefix == null)
            {
                return false;
            }

            List<T> tokens = new List<T>(prefix);
            return FindNode(tokens, tokens.Count) != null;
        }

        /// <summary>Returns the terminal code for a sequence, or -1 when absent.</summary>
        public int CodeFor(IEnumerable<T> value, int? length = null)
        {
            if (value == null)
            {
                return -1;
            }

            List<T> tokens = new List<T>(value);
            int resolvedLength = length ?? tokens.Count;
            TrieNode node = FindNode(tokens, resolvedLength);
            return node != null && node.Terminal ? node.Value : -1;
        }

        /// <summary>Returns the longest prefix length found in the trie starting at offset.</summary>
        public int LongestPrefixLength(IList<T> input, int offset)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (offset < 0 || offset > input.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(offset), "Invalid input or offset.");
            }

            TrieNode node = root;
            int matchedLength = 0;
            while (offset + matchedLength < input.Count)
            {
                T token = input[offset + matchedLength];
                if (token == null)
                {
                    break;
                }

                node = FindChild(node, token);
                if (node == null)
                {
                    break;
                }

                matchedLength++;
            }

            return matchedLength;
        }

        /// <summary>Removes all entries from the trie.</summary>
        public void Clear()
        {
            root.Children.Clear();
            root.Terminal = false;
            root.Value = -1;
            sizeValue = 0;
        }

        /// <summary>The number of terminal entries.</summary>
        public int Size
        {
            get { return sizeValue; }
        }

        private TrieNode FindChild(TrieNode node, T token)
        {
            EqualityComparer<T> comparer = EqualityComparer<T>.Default;
            for (int index = 0; index < node.Children.Count; index++)
            {
                if (comparer.Equals(node.Children[index].Token, token))
                {
                    return node.Children[index].Node;
                }
            }

            return null;
        }

        private TrieNode FindNode(IList<T> value, int length)
        {
            if (length < 0 || length > value.Count)
            {
                return null;
            }

            TrieNode node = root;
            for (int index = 0; index < length; index++)
            {
                T token = value[index];
                if (token == null)
                {
                    return null;
                }

                TrieNode child = FindChild(node, token);
                if (child == null)
                {
                    return null;
                }

                node = child;
            }

            return node;
        }
    }
}
