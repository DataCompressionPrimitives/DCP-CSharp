using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>
    /// Simple Roaring Bitmap over unsigned 32-bit integers represented as signed C# ints.
    /// </summary>
    public sealed class RoaringBitmap : IBitStreamSerializable<RoaringBitmap>, IEquatable<RoaringBitmap>, IEnumerable<int>
    {
        private const int ArrayContainerThreshold = 4096;

        private readonly SortedDictionary<int, IContainer> containers = new SortedDictionary<int, IContainer>();

        /// <summary>Adds an unsigned 32-bit value to the bitmap.</summary>
        public void Add(int value)
        {
            uint intValue = unchecked((uint)value);
            int highBits = (int)((intValue >> 16) & 0xffffU);
            int lowBits = (int)(intValue & 0xffffU);
            IContainer container;
            if (!containers.TryGetValue(highBits, out container))
            {
                ArrayContainer created = new ArrayContainer();
                created.Add(lowBits);
                SetContainer(highBits, created);
                return;
            }

            IContainer updated = container.Add(lowBits);
            if (updated != null)
            {
                containers[highBits] = updated;
            }
        }

        /// <summary>Removes an unsigned 32-bit value, returning whether it was present.</summary>
        public bool Remove(int value)
        {
            uint intValue = unchecked((uint)value);
            int highBits = (int)((intValue >> 16) & 0xffffU);
            int lowBits = (int)(intValue & 0xffffU);
            IContainer container;
            if (!containers.TryGetValue(highBits, out container) || !container.Contains(lowBits))
            {
                return false;
            }

            IContainer updated = container.Remove(lowBits);
            if (updated == null || updated.IsEmpty())
            {
                containers.Remove(highBits);
            }
            else if (!ReferenceEquals(updated, container))
            {
                containers[highBits] = updated;
            }

            return true;
        }

        /// <summary>Reports whether an unsigned 32-bit value is present.</summary>
        public bool Contains(int value)
        {
            uint intValue = unchecked((uint)value);
            int highBits = (int)((intValue >> 16) & 0xffffU);
            int lowBits = (int)(intValue & 0xffffU);
            IContainer container;
            return containers.TryGetValue(highBits, out container) && container.Contains(lowBits);
        }

        /// <summary>Returns the number of stored values.</summary>
        public int Cardinality()
        {
            int total = 0;
            foreach (KeyValuePair<int, IContainer> entry in containers)
            {
                total += entry.Value.Cardinality();
            }

            return total;
        }

        /// <summary>Reports whether the bitmap has no values.</summary>
        public bool IsEmpty()
        {
            return containers.Count == 0;
        }

        /// <summary>Removes all values from the bitmap.</summary>
        public void Clear()
        {
            containers.Clear();
        }

        /// <summary>Returns all stored values in ascending unsigned 32-bit order as signed ints.</summary>
        public int[] ToArray()
        {
            List<int> result = new List<int>();
            foreach (KeyValuePair<int, IContainer> entry in containers)
            {
                int highBits = entry.Key;
                int[] lows = entry.Value.ToArray();
                for (int index = 0; index < lows.Length; index++)
                {
                    result.Add(unchecked((int)(((uint)highBits << 16) | (uint)lows[index])));
                }
            }

            return result.ToArray();
        }

        /// <summary>Adds every value from another bitmap to this bitmap.</summary>
        public void Or(RoaringBitmap other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }

            int[] values = other.ToArray();
            for (int index = 0; index < values.Length; index++)
            {
                Add(values[index]);
            }
        }

        /// <summary>Intersects this bitmap in place with another bitmap.</summary>
        public void And(RoaringBitmap other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }

            List<int> keysToRemove = new List<int>();
            List<int> keys = new List<int>(containers.Keys);
            for (int keyIndex = 0; keyIndex < keys.Count; keyIndex++)
            {
                int highBits = keys[keyIndex];
                IContainer container = containers[highBits];
                IContainer intersection = new ArrayContainer();
                int[] lows = container.ToArray();
                for (int index = 0; index < lows.Length; index++)
                {
                    int lowBits = lows[index];
                    int value = unchecked((int)(((uint)highBits << 16) | (uint)lowBits));
                    if (other.Contains(value))
                    {
                        IContainer updated = intersection.Add(lowBits);
                        if (updated != null)
                        {
                            intersection = updated;
                        }
                    }
                }

                if (intersection.IsEmpty())
                {
                    keysToRemove.Add(highBits);
                }
                else
                {
                    containers[highBits] = intersection;
                }
            }

            for (int index = 0; index < keysToRemove.Count; index++)
            {
                containers.Remove(keysToRemove[index]);
            }
        }

        /// <summary>Toggles every value from another bitmap in this bitmap.</summary>
        public void Xor(RoaringBitmap other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }

            int[] values = other.ToArray();
            for (int index = 0; index < values.Length; index++)
            {
                int value = values[index];
                if (Contains(value))
                {
                    Remove(value);
                }
                else
                {
                    Add(value);
                }
            }
        }

        /// <inheritdoc />
        public void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            BitUtil.WriteUnsigned(output, (ulong)containers.Count, 32);
            foreach (KeyValuePair<int, IContainer> entry in containers)
            {
                int highBits = entry.Key;
                IContainer container = entry.Value;
                BitUtil.WriteUnsigned(output, (ulong)highBits, DcpConstants.BitsInAShort);
                BitmapContainer bitmapContainer = container as BitmapContainer;
                if (bitmapContainer != null)
                {
                    output.WriteBit(Bit.True);
                    BitUtil.WriteUnsigned(output, (ulong)bitmapContainer.Cardinality(), 32);
                    for (int wordIter = 0; wordIter < 1024; wordIter++)
                    {
                        BitUtil.WriteUnsigned(output, bitmapContainer.HighWords[wordIter], 32);
                        BitUtil.WriteUnsigned(output, bitmapContainer.LowWords[wordIter], 32);
                    }
                }
                else
                {
                    output.WriteBit(Bit.False);
                    int[] values = container.ToArray();
                    BitUtil.WriteUnsigned(output, (ulong)values.Length, 32);
                    for (int index = 0; index < values.Length; index++)
                    {
                        BitUtil.WriteUnsigned(output, (ulong)(uint)values[index], DcpConstants.BitsInAShort);
                    }
                }
            }
        }

        /// <inheritdoc />
        public RoaringBitmap ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            try
            {
                ulong containerCount = BitUtil.ReadUnsigned(input, 32);
                if (containerCount > 65536UL)
                {
                    throw new InvalidDataException("Container count out of range. Count: " + containerCount);
                }

                RoaringBitmap bitmap = new RoaringBitmap();
                for (ulong containerIter = 0; containerIter < containerCount; containerIter++)
                {
                    int key = (int)BitUtil.ReadUnsigned(input, DcpConstants.BitsInAShort);
                    bool isBitmap = input.ReadBit().Value;
                    if (!isBitmap)
                    {
                        ulong cardinality = BitUtil.ReadUnsigned(input, 32);
                        if (cardinality > ArrayContainerThreshold)
                        {
                            throw new InvalidDataException("Array container cardinality out of range. " + cardinality);
                        }

                        IContainer container = new ArrayContainer();
                        for (ulong index = 0; index < cardinality; index++)
                        {
                            int value = (int)BitUtil.ReadUnsigned(input, DcpConstants.BitsInAShort);
                            IContainer updated = container.Add(value);
                            if (updated != null)
                            {
                                container = updated;
                            }
                        }

                        if (!container.IsEmpty())
                        {
                            bitmap.SetContainer(key, container);
                        }
                    }
                    else
                    {
                        ulong cardinality = BitUtil.ReadUnsigned(input, 32);
                        if (cardinality > 65536UL)
                        {
                            throw new InvalidDataException("Bitmap container cardinality out of range. " + cardinality);
                        }

                        BitmapContainer bitmapContainer = new BitmapContainer();
                        for (int wordIter = 0; wordIter < 1024; wordIter++)
                        {
                            bitmapContainer.HighWords[wordIter] = (uint)BitUtil.ReadUnsigned(input, 32);
                            bitmapContainer.LowWords[wordIter] = (uint)BitUtil.ReadUnsigned(input, 32);
                        }

                        bitmapContainer.CardinalityCount = (int)cardinality;
                        if (cardinality > 0UL)
                        {
                            bitmap.SetContainer(key, bitmapContainer);
                        }
                    }
                }

                return bitmap;
            }
            catch (InvalidDataException)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw new InvalidDataException("Encoded Roaring bitmap truncated.", exception);
            }
        }

        /// <summary>Returns a Java-style iterator over the stored values.</summary>
        public RoaringBitmapIterator Iterator()
        {
            return new RoaringBitmapIterator(ToArray());
        }

        /// <inheritdoc />
        public IEnumerator<int> GetEnumerator()
        {
            int[] values = ToArray();
            for (int index = 0; index < values.Length; index++)
            {
                yield return values[index];
            }
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        /// <summary>Compares two bitmaps by their sorted values.</summary>
        public bool Equals(RoaringBitmap other)
        {
            if (ReferenceEquals(this, other))
            {
                return true;
            }

            if (other == null)
            {
                return false;
            }

            int[] first = ToArray();
            int[] second = other.ToArray();
            if (first.Length != second.Length)
            {
                return false;
            }

            for (int index = 0; index < first.Length; index++)
            {
                if (first[index] != second[index])
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return Equals(obj as RoaringBitmap);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                int[] values = ToArray();
                for (int index = 0; index < values.Length; index++)
                {
                    hash = (hash * 31) + values[index];
                }

                return hash;
            }
        }

        private void SetContainer(int key, IContainer container)
        {
            containers[key] = container;
        }

        private static int BinarySearch(List<int> values, int target)
        {
            int low = 0;
            int high = values.Count - 1;
            while (low <= high)
            {
                int middle = low + ((high - low) >> 1);
                int value = values[middle];
                if (value == target)
                {
                    return middle;
                }

                if (value < target)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return -(low + 1);
        }

        private static int TrailingZeroCount32(uint value)
        {
            uint current = value;
            int count = 0;
            while ((current & 1U) == 0U)
            {
                current >>= 1;
                count++;
            }

            return count;
        }

        private interface IContainer
        {
            IContainer Add(int lowBits);

            IContainer Remove(int lowBits);

            bool Contains(int lowBits);

            int Cardinality();

            bool IsEmpty();

            int[] ToArray();
        }

        private sealed class ArrayContainer : IContainer
        {
            private List<int> values = new List<int>();

            public void SetValues(int[] newValues)
            {
                values = new List<int>(newValues);
            }

            public IContainer Add(int lowBits)
            {
                int position = BinarySearch(values, lowBits);
                if (position >= 0)
                {
                    return null;
                }

                int insertionPoint = -position - 1;
                values.Insert(insertionPoint, lowBits);
                if (values.Count > ArrayContainerThreshold)
                {
                    BitmapContainer bitmap = new BitmapContainer();
                    for (int index = 0; index < values.Count; index++)
                    {
                        bitmap.Set(values[index]);
                    }

                    return bitmap;
                }

                return null;
            }

            public IContainer Remove(int lowBits)
            {
                int position = BinarySearch(values, lowBits);
                if (position < 0)
                {
                    return this;
                }

                values.RemoveAt(position);
                return this;
            }

            public bool Contains(int lowBits)
            {
                return BinarySearch(values, lowBits) >= 0;
            }

            public int Cardinality()
            {
                return values.Count;
            }

            public bool IsEmpty()
            {
                return values.Count == 0;
            }

            public int[] ToArray()
            {
                return values.ToArray();
            }
        }

        private sealed class BitmapContainer : IContainer
        {
            public readonly uint[] LowWords = new uint[1024];
            public readonly uint[] HighWords = new uint[1024];
            public int CardinalityCount = 0;

            public void Set(int lowBits)
            {
                int wordIndex = lowBits >> 6;
                int bitIndex = lowBits & 63;
                if (bitIndex < 32)
                {
                    uint mask = 1U << bitIndex;
                    if ((LowWords[wordIndex] & mask) == 0U)
                    {
                        LowWords[wordIndex] |= mask;
                        CardinalityCount++;
                    }
                }
                else
                {
                    uint mask = 1U << (bitIndex - 32);
                    if ((HighWords[wordIndex] & mask) == 0U)
                    {
                        HighWords[wordIndex] |= mask;
                        CardinalityCount++;
                    }
                }
            }

            public IContainer Add(int lowBits)
            {
                if (Contains(lowBits))
                {
                    return null;
                }

                Set(lowBits);
                return null;
            }

            public IContainer Remove(int lowBits)
            {
                if (!Contains(lowBits))
                {
                    return this;
                }

                int wordIndex = lowBits >> 6;
                int bitIndex = lowBits & 63;
                if (bitIndex < 32)
                {
                    uint mask = 1U << bitIndex;
                    LowWords[wordIndex] &= ~mask;
                }
                else
                {
                    uint mask = 1U << (bitIndex - 32);
                    HighWords[wordIndex] &= ~mask;
                }

                CardinalityCount--;
                if (CardinalityCount <= ArrayContainerThreshold)
                {
                    ArrayContainer array = new ArrayContainer();
                    array.SetValues(ToArray());
                    return array;
                }

                return this;
            }

            public bool Contains(int lowBits)
            {
                int wordIndex = lowBits >> 6;
                int bitIndex = lowBits & 63;
                if (bitIndex < 32)
                {
                    return (LowWords[wordIndex] & (1U << bitIndex)) != 0U;
                }

                return (HighWords[wordIndex] & (1U << (bitIndex - 32))) != 0U;
            }

            public int Cardinality()
            {
                return CardinalityCount;
            }

            public bool IsEmpty()
            {
                return CardinalityCount == 0;
            }

            public int[] ToArray()
            {
                List<int> result = new List<int>();
                for (int wordIter = 0; wordIter < 1024; wordIter++)
                {
                    uint low = LowWords[wordIter];
                    while (low != 0U)
                    {
                        int bit = TrailingZeroCount32(low);
                        result.Add((wordIter << 6) + bit);
                        low &= low - 1U;
                    }

                    uint high = HighWords[wordIter];
                    while (high != 0U)
                    {
                        int bit = 32 + TrailingZeroCount32(high);
                        result.Add((wordIter << 6) + bit);
                        high &= high - 1U;
                    }
                }

                return result.ToArray();
            }
        }
    }

    /// <summary>Java-style iterator over a <see cref="RoaringBitmap"/>.</summary>
    public sealed class RoaringBitmapIterator
    {
        private readonly int[] values;
        private int position;

        internal RoaringBitmapIterator(int[] values)
        {
            this.values = values;
        }

        /// <summary>Reports whether another value is available.</summary>
        public bool HasNext()
        {
            return position < values.Length;
        }

        /// <summary>Returns the next value in ascending order.</summary>
        public int Next()
        {
            if (position >= values.Length)
            {
                throw new InvalidOperationException("Iterator has no more values.");
            }

            int value = values[position];
            position++;
            return value;
        }
    }
}
