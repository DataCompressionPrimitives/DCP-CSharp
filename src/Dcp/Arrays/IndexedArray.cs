using System;
using System.Collections.Generic;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Arrays
{
    /// <summary>Sparse indexing array mapping non-negative integer indices to serializable values.</summary>
    public sealed class IndexedArray<T> : IBitStreamSerializable<IndexedArray<T>>
        where T : IBitStreamSerializable<T>
    {
        private readonly T prototype;
        private readonly List<SparseEntry<T>> entries = new List<SparseEntry<T>>();

        /// <summary>Creates an indexed array with the given prototype.</summary>
        public IndexedArray(T prototype)
        {
            if (prototype == null)
            {
                throw new ArgumentNullException(nameof(prototype));
            }

            this.prototype = prototype;
        }

        /// <summary>Stores a value at a non-negative index.</summary>
        public void Put(int index, T value)
        {
            if (index < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(index), "Index cannot be negative: " + index);
            }

            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            SparseArraySupport.Put(entries, index, value);
        }

        /// <summary>Returns the value at the index, or default when absent.</summary>
        public T Get(int index)
        {
            SparseEntry<T> entry = SparseArraySupport.Find(entries, index);
            return entry == null ? default(T) : entry.Value;
        }

        /// <summary>Removes the entry at the index.</summary>
        public bool Remove(int index, out T value)
        {
            return SparseArraySupport.Remove(entries, index, out value);
        }

        /// <summary>Reports whether the index has an explicit entry.</summary>
        public bool ContainsIndex(int index)
        {
            return SparseArraySupport.Find(entries, index) != null;
        }

        /// <summary>The number of explicit entries.</summary>
        public int Size
        {
            get { return entries.Count; }
        }

        /// <summary>Returns entries ordered by ascending index.</summary>
        public List<SparseEntry<T>> Entries()
        {
            return SparseArraySupport.CopyEntries(entries);
        }

        /// <inheritdoc />
        public IndexedArray<T> ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            IndexedArray<T> decoded = new IndexedArray<T>(prototype);
            List<SparseEntry<T>> decodedEntries = SparseArraySupport.ReadEntries(input, prototype, int.MaxValue);
            for (int index = 0; index < decodedEntries.Count; index++)
            {
                SparseArraySupport.Put(decoded.entries, decodedEntries[index].Key, decodedEntries[index].Value);
            }

            return decoded;
        }

        /// <inheritdoc />
        public void WriteTo(IBitOutputStream output)
        {
            SparseArraySupport.WriteEntries(output, entries);
        }
    }
}
