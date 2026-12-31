using System;

namespace Dcp.Succinct
{
    /// <summary>Structural contract for the sorted bitmap queries supported here.</summary>
    public interface IRoaringBitmapLike
    {
        /// <summary>Returns the bitmap values in ascending order.</summary>
        int[] ToArray();

        /// <summary>Reports whether the bitmap contains a value.</summary>
        bool Contains(int value);
    }

    /// <summary>Query helpers over compact data structures for range counts, quantiles and equality filters.</summary>
    public static class CompressedQuerySupport
    {
        /// <summary>Counts values in a range over [left, right) on a wavelet tree.</summary>
        public static int RangeCount(WaveletTree tree, int lowInclusive, int highInclusive, int left, int right)
        {
            if (tree == null)
            {
                throw new ArgumentNullException(nameof(tree));
            }

            return tree.RangeCount(lowInclusive, highInclusive, left, right);
        }

        /// <summary>Counts bitmap values in [lowInclusive, highInclusive].</summary>
        public static int RangeCount(IRoaringBitmapLike bitmap, int lowInclusive, int highInclusive)
        {
            if (bitmap == null)
            {
                throw new ArgumentNullException(nameof(bitmap));
            }

            if (lowInclusive > highInclusive)
            {
                throw new ArgumentException("Range low must not exceed high.");
            }

            int[] values = bitmap.ToArray();
            if (values == null)
            {
                throw new ArgumentException("Roaring bitmap values must not be null.", nameof(bitmap));
            }

            return UpperBound(values, highInclusive) - LowerBound(values, lowInclusive);
        }

        /// <summary>Returns the 0-based k-th smallest value in [left, right) on a wavelet tree.</summary>
        public static int Quantile(WaveletTree tree, int left, int right, int k)
        {
            if (tree == null)
            {
                throw new ArgumentNullException(nameof(tree));
            }

            return tree.Quantile(left, right, k);
        }

        /// <summary>Returns the 0-based k-th smallest bitmap value.</summary>
        public static int Quantile(IRoaringBitmapLike bitmap, int k)
        {
            if (bitmap == null)
            {
                throw new ArgumentNullException(nameof(bitmap));
            }

            int[] values = bitmap.ToArray();
            if (values == null)
            {
                throw new ArgumentException("Roaring bitmap values must not be null.", nameof(bitmap));
            }

            if (k < 0 || k >= values.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(k), "Bitmap quantile out of range: " + k + " Size: " + values.Length);
            }

            return values[k];
        }

        /// <summary>Counts occurrences of value in [left, right) on a wavelet tree.</summary>
        public static int EqualityCount(WaveletTree tree, int value, int left, int right)
        {
            if (tree == null)
            {
                throw new ArgumentNullException(nameof(tree));
            }

            if (left < 0 || right < left || right > tree.Size)
            {
                throw new ArgumentOutOfRangeException(nameof(left), "Wavelet query range is out of bounds.");
            }

            return tree.RangeCount(value, left, right);
        }

        /// <summary>Returns all positions where value occurs in a wavelet tree.</summary>
        public static int[] EqualityFilter(WaveletTree tree, int value)
        {
            if (tree == null)
            {
                throw new ArgumentNullException(nameof(tree));
            }

            EqualityCount(tree, value, 0, tree.Size);
            int[] positions = new int[tree.RangeCount(value, 0, tree.Size)];
            int write = 0;
            for (int index = 0; index < tree.Size; index++)
            {
                if (tree.Access(index) == value)
                {
                    positions[write++] = index;
                }
            }

            return positions;
        }

        /// <summary>Returns positions where a bit value occurs in a bit vector.</summary>
        public static int[] EqualityFilter(RankSelectBitVector vector, bool bit)
        {
            if (vector == null)
            {
                throw new ArgumentNullException(nameof(vector));
            }

            int count = bit ? vector.Cardinality : vector.Length - vector.Cardinality;
            int[] positions = new int[count];
            for (int occurrence = 1; occurrence <= count; occurrence++)
            {
                positions[occurrence - 1] = bit ? vector.Select1(occurrence) : vector.Select0(occurrence);
            }

            return positions;
        }

        /// <summary>Counts one bits in [left, right) on a rank/select bit vector.</summary>
        public static int RangeCountOnes(RankSelectBitVector vector, int left, int right)
        {
            if (vector == null)
            {
                throw new ArgumentNullException(nameof(vector));
            }

            if (left < 0 || right < left || right > vector.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(left), "Bit vector range is out of bounds.");
            }

            return vector.Rank1(right) - vector.Rank1(left);
        }

        /// <summary>Counts zero bits in [left, right) on a rank/select bit vector.</summary>
        public static int RangeCountZeros(RankSelectBitVector vector, int left, int right)
        {
            if (vector == null)
            {
                throw new ArgumentNullException(nameof(vector));
            }

            if (left < 0 || right < left || right > vector.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(left), "Bit vector range is out of bounds.");
            }

            return vector.Rank0(right) - vector.Rank0(left);
        }

        /// <summary>Reports whether a bitmap contains a value.</summary>
        public static bool Contains(IRoaringBitmapLike bitmap, int value)
        {
            if (bitmap == null)
            {
                throw new ArgumentNullException(nameof(bitmap));
            }

            return bitmap.Contains(value);
        }

        private static int LowerBound(int[] values, int target)
        {
            int low = 0;
            int high = values.Length;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (values[middle] < target)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
        }

        private static int UpperBound(int[] values, int target)
        {
            int low = 0;
            int high = values.Length;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (values[middle] <= target)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
        }
    }
}
