using System;
using System.Collections.Generic;

namespace Dcp.Succinct
{
    /// <summary>Bit vector with rank (1s before a position) and select (position of the k-th 1 or 0).</summary>
    public sealed class RankSelectBitVector
    {
        private readonly int lengthValue;
        private readonly uint[] words;
        private readonly int[] wordRanks;

        /// <summary>Creates a bit vector from a boolean array.</summary>
        public RankSelectBitVector(bool[] bits)
        {
            if (bits == null)
            {
                throw new ArgumentNullException(nameof(bits));
            }

            lengthValue = bits.Length;
            int wordCount = (lengthValue + 31) / 32;
            words = new uint[wordCount];
            for (int index = 0; index < lengthValue; index++)
            {
                if (bits[index])
                {
                    int word = index >> 5;
                    int bit = index & 31;
                    words[word] = unchecked(words[word] | (1u << bit));
                }
            }

            wordRanks = new int[wordCount + 1];
            for (int word = 0; word < words.Length; word++)
            {
                wordRanks[word + 1] = wordRanks[word] + Popcount32(words[word]);
            }
        }

        /// <summary>Creates a bit vector from an enumerable of booleans.</summary>
        public RankSelectBitVector(IEnumerable<bool> bits)
            : this(ToArray(bits))
        {
        }

        /// <summary>Returns the bit vector length.</summary>
        public int Length
        {
            get { return lengthValue; }
        }

        /// <summary>Returns the number of set bits.</summary>
        public int Cardinality
        {
            get { return wordRanks[wordRanks.Length - 1]; }
        }

        /// <summary>Returns the bit at an index.</summary>
        public bool Get(int index)
        {
            ValidateIndex(index);
            int word = index >> 5;
            int bit = index & 31;
            return ((words[word] >> bit) & 1u) != 0;
        }

        /// <summary>Returns the bit at an index.</summary>
        public bool this[int index]
        {
            get { return Get(index); }
        }

        /// <summary>Counts one bits in positions [0, position).</summary>
        public int Rank1(int position)
        {
            ValidatePosition(position);
            if (position == 0)
            {
                return 0;
            }

            int word = (position - 1) >> 5;
            int used = position - (word * 32);
            uint mask = used == 32 ? uint.MaxValue : ((1u << used) - 1u);
            return wordRanks[word] + Popcount32(words[word] & mask);
        }

        /// <summary>Counts zero bits in positions [0, position).</summary>
        public int Rank0(int position)
        {
            int ones = Rank1(position);
            return position - ones;
        }

        /// <summary>Returns the zero-based position of the given 1-based one occurrence.</summary>
        public int Select1(int occurrence)
        {
            return Select(true, occurrence);
        }

        /// <summary>Returns the zero-based position of the given 1-based zero occurrence.</summary>
        public int Select0(int occurrence)
        {
            return Select(false, occurrence);
        }

        private int Select(bool one, int occurrence)
        {
            int totalOnes = Rank1(lengthValue);
            int total = one ? totalOnes : lengthValue - totalOnes;
            if (occurrence < 1 || occurrence > total)
            {
                throw new ArgumentOutOfRangeException(nameof(occurrence), "Select occurrence out of range: " + occurrence + " Total: " + total);
            }

            int low = 0;
            int high = words.Length - 1;
            while (low < high)
            {
                int middle = (low + high) >> 1;
                if (CountUpToWord(one, middle) >= occurrence)
                {
                    high = middle;
                }
                else
                {
                    low = middle + 1;
                }
            }

            int wordIndex = low;
            int remaining = occurrence - CountUpToWord(one, wordIndex - 1);
            uint word = one ? words[wordIndex] : ~words[wordIndex];
            if (!one && wordIndex == words.Length - 1 && (lengthValue & 31) != 0)
            {
                int validBits = lengthValue & 31;
                uint mask = (1u << validBits) - 1u;
                word = word & mask;
            }

            for (int count = 1; count < remaining; count++)
            {
                word = word & (word - 1u);
            }

            return (wordIndex * 32) + TrailingZeros32(word);
        }

        private int CountUpToWord(bool one, int wordIndex)
        {
            if (wordIndex < 0)
            {
                return 0;
            }

            int ones = wordRanks[wordIndex + 1];
            int bits = Math.Min(lengthValue, (wordIndex + 1) * 32);
            return one ? ones : bits - ones;
        }

        private void ValidateIndex(int index)
        {
            if (index < 0 || index >= lengthValue)
            {
                throw new ArgumentOutOfRangeException(nameof(index), "Index out of range: " + index);
            }
        }

        private void ValidatePosition(int position)
        {
            if (position < 0 || position > lengthValue)
            {
                throw new ArgumentOutOfRangeException(nameof(position), "Position out of range: " + position);
            }
        }

        private static int Popcount32(uint value)
        {
            uint v = value;
            v = v - ((v >> 1) & 0x55555555u);
            v = (v & 0x33333333u) + ((v >> 2) & 0x33333333u);
            v = (v + (v >> 4)) & 0x0f0f0f0fu;
            return (int)((v * 0x01010101u) >> 24);
        }

        private static int TrailingZeros32(uint value)
        {
            if (value == 0)
            {
                return 32;
            }

            int count = 0;
            uint v = value;
            if ((v & 0xffffu) == 0)
            {
                count += 16;
                v = v >> 16;
            }

            if ((v & 0xffu) == 0)
            {
                count += 8;
                v = v >> 8;
            }

            if ((v & 0xfu) == 0)
            {
                count += 4;
                v = v >> 4;
            }

            if ((v & 0x3u) == 0)
            {
                count += 2;
                v = v >> 2;
            }

            if ((v & 0x1u) == 0)
            {
                count += 1;
            }

            return count;
        }

        private static bool[] ToArray(IEnumerable<bool> bits)
        {
            if (bits == null)
            {
                throw new ArgumentNullException(nameof(bits));
            }

            List<bool> list = new List<bool>(bits);
            return list.ToArray();
        }
    }
}
