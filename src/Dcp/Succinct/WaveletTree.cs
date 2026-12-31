using System;
using System.Collections.Generic;

namespace Dcp.Succinct
{
    /// <summary>Wavelet tree over non-negative integers with access, rank and range-count queries.</summary>
    public sealed class WaveletTree
    {
        private readonly int lengthValue;
        private readonly int maxValueValue;
        private readonly WaveletNode root;

        /// <summary>Builds a wavelet tree over non-negative integer values.</summary>
        public WaveletTree(int[] values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            lengthValue = values.Length;
            int maximum = 0;
            for (int index = 0; index < values.Length; index++)
            {
                int value = values[index];
                if (value < 0)
                {
                    throw new ArgumentException("Negative wavelet value: " + value, nameof(values));
                }

                if (value > maximum)
                {
                    maximum = value;
                }
            }

            maxValueValue = maximum;
            root = lengthValue == 0 ? null : Build(values, 0, maximum);
        }

        /// <summary>Returns the number of values.</summary>
        public int Size
        {
            get { return lengthValue; }
        }

        /// <summary>Returns the largest value in the tree.</summary>
        public int MaxValue
        {
            get { return maxValueValue; }
        }

        /// <summary>Returns the value at an index.</summary>
        public int Access(int index)
        {
            if (index < 0 || index >= lengthValue)
            {
                throw new ArgumentOutOfRangeException(nameof(index), "Access index out of range: " + index);
            }

            WaveletNode node = root;
            int position = index;
            while (!node.IsLeaf())
            {
                RankSelectBitVector bits = node.Bits;
                if (bits.Get(position))
                {
                    position = bits.Rank1(position);
                    node = node.One;
                }
                else
                {
                    position = bits.Rank0(position);
                    node = node.Zero;
                }
            }

            return node.Low;
        }

        /// <summary>Counts occurrences of value in values[0..position).</summary>
        public int Rank(int value, int position)
        {
            if (position < 0 || position > lengthValue)
            {
                throw new ArgumentOutOfRangeException(nameof(position), "Rank position out of range: " + position);
            }

            if (root == null || value < root.Low || value > root.High)
            {
                return 0;
            }

            WaveletNode node = root;
            int currentPosition = position;
            while (node != null && !node.IsLeaf())
            {
                int middle = node.Low + ((node.High - node.Low) / 2);
                RankSelectBitVector bits = node.Bits;
                if (value <= middle)
                {
                    currentPosition = bits.Rank0(currentPosition);
                    node = node.Zero;
                }
                else
                {
                    currentPosition = bits.Rank1(currentPosition);
                    node = node.One;
                }
            }

            if (node == null)
            {
                return 0;
            }

            return currentPosition;
        }

        /// <summary>Counts occurrences of value over positions [left, right).</summary>
        public int RangeCount(int value, int left, int right)
        {
            return Rank(value, right) - Rank(value, left);
        }

        /// <summary>Counts values in [lowInclusive, highInclusive] over positions [left, right).</summary>
        public int RangeCount(int lowInclusive, int highInclusive, int left, int right)
        {
            if (lowInclusive > highInclusive)
            {
                throw new ArgumentException("Range low must not exceed high.");
            }

            ValidateRange(left, right);
            if (root == null || highInclusive < 0 || lowInclusive > maxValueValue)
            {
                return 0;
            }

            int upper = CountLessOrEqual(root, highInclusive, left, right);
            long lowerBoundary = (long)lowInclusive - 1L;
            int lower = lowerBoundary < int.MinValue ? 0 : CountLessOrEqual(root, (int)lowerBoundary, left, right);
            return upper - lower;
        }

        /// <summary>Returns the 0-based k-th smallest value over positions [left, right).</summary>
        public int Quantile(int left, int right, int k)
        {
            ValidateRange(left, right);
            if (root == null || k < 0 || k >= right - left)
            {
                throw new ArgumentOutOfRangeException(nameof(k), "Quantile k out of range: " + k + " Range size: " + (right - left));
            }

            WaveletNode node = root;
            int currentLeft = left;
            int currentRight = right;
            int remaining = k;
            while (!node.IsLeaf())
            {
                RankSelectBitVector bits = node.Bits;
                int zeroLeft = bits.Rank0(currentLeft);
                int zeroRight = bits.Rank0(currentRight);
                int zeroCount = zeroRight - zeroLeft;
                if (remaining < zeroCount)
                {
                    currentLeft = zeroLeft;
                    currentRight = zeroRight;
                    node = node.Zero;
                }
                else
                {
                    remaining -= zeroCount;
                    currentLeft = bits.Rank1(currentLeft);
                    currentRight = bits.Rank1(currentRight);
                    node = node.One;
                }
            }

            return node.Low;
        }

        private static int CountLessOrEqual(WaveletNode node, int value, int left, int right)
        {
            if (node == null || left >= right || value < node.Low)
            {
                return 0;
            }

            if (node.High <= value)
            {
                return right - left;
            }

            if (node.IsLeaf())
            {
                return node.Low <= value ? right - left : 0;
            }

            RankSelectBitVector bits = node.Bits;
            int zeroLeft = bits.Rank0(left);
            int zeroRight = bits.Rank0(right);
            int oneLeft = bits.Rank1(left);
            int oneRight = bits.Rank1(right);
            return CountLessOrEqual(node.Zero, value, zeroLeft, zeroRight) +
                CountLessOrEqual(node.One, value, oneLeft, oneRight);
        }

        private void ValidateRange(int left, int right)
        {
            if (left < 0 || right < left || right > lengthValue)
            {
                throw new ArgumentOutOfRangeException(nameof(left), "Range out of bounds. Left: " + left + " Right: " + right + " Length: " + lengthValue);
            }
        }

        private WaveletNode Build(int[] values, int low, int high)
        {
            if (low == high)
            {
                return new WaveletNode(low, high, null, null, null);
            }

            int middle = low + ((high - low) / 2);
            bool[] bits = new bool[values.Length];
            int zeros = 0;
            for (int index = 0; index < values.Length; index++)
            {
                bool isOne = values[index] > middle;
                bits[index] = isOne;
                if (!isOne)
                {
                    zeros++;
                }
            }

            List<int> zeroValues = new List<int>();
            List<int> oneValues = new List<int>();
            for (int index = 0; index < values.Length; index++)
            {
                if (values[index] > middle)
                {
                    oneValues.Add(values[index]);
                }
                else
                {
                    zeroValues.Add(values[index]);
                }
            }

            WaveletNode zero = zeros == 0 ? null : Build(zeroValues.ToArray(), low, middle);
            WaveletNode one = oneValues.Count == 0 ? null : Build(oneValues.ToArray(), middle + 1, high);
            return new WaveletNode(low, high, new RankSelectBitVector(bits), zero, one);
        }

        private sealed class WaveletNode
        {
            public readonly int Low;
            public readonly int High;
            public readonly RankSelectBitVector Bits;
            public readonly WaveletNode Zero;
            public readonly WaveletNode One;

            public WaveletNode(int low, int high, RankSelectBitVector bits, WaveletNode zero, WaveletNode one)
            {
                Low = low;
                High = high;
                Bits = bits;
                Zero = zero;
                One = one;
            }

            public bool IsLeaf()
            {
                return Low == High;
            }
        }
    }
}
