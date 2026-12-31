using System;
using Dcp.Primitives;

namespace Dcp.Iterator
{
    /// <summary>Iterator over signed integers in ZigZag order: 0, -1, 1, -2, 2, -3, 3, ...</summary>
    public sealed class ZigZagIterator : IteratorLike<long>
    {
        private const long DefaultLimit = 9007199254740991L;

        private readonly long limit;
        private long index;

        /// <summary>Creates an iterator with the default safe-integer limit.</summary>
        public ZigZagIterator()
            : this(DefaultLimit)
        {
        }

        /// <summary>Creates an iterator yielding up to the given number of values.</summary>
        public ZigZagIterator(long limit)
        {
            if (limit < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(limit), "Limit cannot be negative. Limit: " + limit);
            }

            this.limit = limit;
        }

        /// <inheritdoc />
        public bool HasNext()
        {
            return index < limit;
        }

        /// <inheritdoc />
        public long Next()
        {
            if (!HasNext())
            {
                throw new InvalidOperationException("ZigZag iterator exhausted.");
            }

            long encoded = index++;
            return ZigZagUtil.ZigZagDecode((ulong)encoded);
        }
    }
}
