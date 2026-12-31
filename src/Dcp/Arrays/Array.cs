using System;
using System.Collections.Generic;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Arrays
{
    /// <summary>Fixed-sequence array of bit-stream serializable elements with binary SerDe.</summary>
    public sealed class Array<T> : IBitStreamSerializable<Array<T>>, IEnumerable<T>
        where T : IBitStreamSerializable<T>
    {
        private readonly T prototype;
        private readonly List<T> items;

        /// <summary>Creates an array from a prototype and values.</summary>
        public Array(T prototype, params T[] values)
            : this(prototype, values == null ? null : (IEnumerable<T>)values)
        {
        }

        /// <summary>Creates an array from a prototype and values.</summary>
        public Array(T prototype, IEnumerable<T> values)
        {
            if (prototype == null)
            {
                throw new ArgumentNullException(nameof(prototype));
            }

            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            this.prototype = prototype;
            items = new List<T>(values);
        }

        /// <summary>The number of elements.</summary>
        public int Size
        {
            get { return items.Count; }
        }

        /// <summary>Returns the element at the given index.</summary>
        public T Get(int index)
        {
            if (index < 0 || index >= items.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index), "Index out of range. Index: " + index + " Size: " + items.Count);
            }

            return items[index];
        }

        /// <summary>Appends a non-null value.</summary>
        public void Add(T value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            items.Add(value);
        }

        /// <summary>Returns a copy of the contained values in order.</summary>
        public List<T> Values()
        {
            return new List<T>(items);
        }

        /// <inheritdoc />
        public Array<T> ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong countValue = BitUtil.ReadUnsigned(input, 32);
            if (countValue > int.MaxValue)
            {
                throw new System.IO.InvalidDataException("Array count out of range: " + countValue);
            }

            List<T> decoded = new List<T>((int)countValue);
            for (int index = 0; index < (int)countValue; index++)
            {
                decoded.Add(prototype.ReadFrom(input));
            }

            return new Array<T>(prototype, decoded);
        }

        /// <inheritdoc />
        public void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            BitUtil.WriteUnsigned(output, (ulong)items.Count, 32);
            for (int index = 0; index < items.Count; index++)
            {
                items[index].WriteTo(output);
            }
        }

        /// <inheritdoc />
        public IEnumerator<T> GetEnumerator()
        {
            return items.GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
