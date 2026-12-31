using System;

namespace Dcp.Iterator
{
    /// <summary>Strided permutation ("slurm") iterator over the index range [0, size).</summary>
    public sealed class SlurmIterator : IteratorLike<int>
    {
        private readonly int size;
        private readonly int stride;
        private int count;
        private int current;

        /// <summary>Creates a slurm iterator with a default coprime stride.</summary>
        public SlurmIterator(int size)
        {
            if (size < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(size), "Size cannot be negative. Size: " + size);
            }

            this.size = size;
            this.stride = DefaultStride(size);
        }

        /// <summary>Creates a slurm iterator with an explicit positive coprime stride.</summary>
        public SlurmIterator(int size, int stride)
        {
            if (size < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(size), "Size cannot be negative. Size: " + size);
            }

            if (size > 0 && (stride < 1 || Gcd(size, stride) != 1))
            {
                throw new ArgumentException(
                    "Stride must be positive and coprime to size. Size: " + size + " Stride: " + stride,
                    nameof(stride));
            }

            this.size = size;
            this.stride = stride;
        }

        /// <inheritdoc />
        public bool HasNext()
        {
            return count < size;
        }

        /// <inheritdoc />
        public int Next()
        {
            if (!HasNext())
            {
                throw new InvalidOperationException("Slurm iterator exhausted.");
            }

            int value = current;
            current = (int)(((long)current + stride) % size);
            count++;
            return value;
        }

        private static int DefaultStride(int size)
        {
            if (size <= 1)
            {
                return 1;
            }

            int candidate = Math.Max(1, size / 2);
            while (Gcd(size, candidate) != 1)
            {
                candidate++;
            }

            return candidate;
        }

        private static int Gcd(int first, int second)
        {
            long a = Math.Abs((long)first);
            long b = Math.Abs((long)second);
            while (b != 0L)
            {
                long remainder = a % b;
                a = b;
                b = remainder;
            }

            return (int)a;
        }
    }
}
