using System;
using System.Collections.Generic;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Arrays
{
    /// <summary>Sparse fixed-length array with a default value and serialized non-default entries.</summary>
    public sealed class SparseArray<T> : IBitStreamSerializable<SparseArray<T>>
        where T : IBitStreamSerializable<T>
    {
        private readonly T prototype;
        private readonly int lengthValue;
        private readonly T defaultValue;
        private readonly List<SparseEntry<T>> entries = new List<SparseEntry<T>>();

        /// <summary>Creates a sparse array using the prototype as its default value.</summary>
        public SparseArray(T prototype, int length = 0)
            : this(prototype, length, prototype)
        {
        }

        /// <summary>Creates a sparse array with an explicit default value.</summary>
        public SparseArray(T prototype, int length, T defaultValue)
        {
            if (prototype == null)
            {
                throw new ArgumentNullException(nameof(prototype));
            }

            if (defaultValue == null)
            {
                throw new ArgumentNullException(nameof(defaultValue));
            }

            if (length < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(length), "Length cannot be negative: " + length);
            }

            this.prototype = prototype;
            lengthValue = length;
            this.defaultValue = defaultValue;
        }

        /// <summary>The fixed array length.</summary>
        public int Length
        {
            get { return lengthValue; }
        }

        /// <summary>Returns the explicit value or the default value at the index.</summary>
        public T Get(int index)
        {
            ValidateIndex(index);
            SparseEntry<T> entry = SparseArraySupport.Find(entries, index);
            return entry == null ? defaultValue : entry.Value;
        }

        /// <summary>Stores a value, removing the entry when it equals the default.</summary>
        public void Set(int index, T value)
        {
            ValidateIndex(index);
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            if (EqualityComparer<T>.Default.Equals(value, defaultValue))
            {
                T removed;
                SparseArraySupport.Remove(entries, index, out removed);
            }
            else
            {
                SparseArraySupport.Put(entries, index, value);
            }
        }

        /// <summary>The number of non-default entries.</summary>
        public int SparseSize
        {
            get { return entries.Count; }
        }

        /// <summary>Returns a copy of the non-default entries ordered by index.</summary>
        public List<SparseEntry<T>> Entries()
        {
            return SparseArraySupport.CopyEntries(entries);
        }

        /// <inheritdoc />
        public SparseArray<T> ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong lengthValueRaw = BitUtil.ReadUnsigned(input, 32);
            if (lengthValueRaw > int.MaxValue)
            {
                throw new System.IO.InvalidDataException("Sparse array length out of range: " + lengthValueRaw);
            }

            T decodedDefault = prototype.ReadFrom(input);
            if (decodedDefault == null)
            {
                throw new System.IO.InvalidDataException("Default must not be null.");
            }

            List<SparseEntry<T>> decodedEntries = SparseArraySupport.ReadEntries(input, prototype, (int)lengthValueRaw);
            SparseArray<T> decoded = new SparseArray<T>(prototype, (int)lengthValueRaw, decodedDefault);
            for (int index = 0; index < decodedEntries.Count; index++)
            {
                SparseArraySupport.Put(decoded.entries, decodedEntries[index].Key, decodedEntries[index].Value);
            }

            return decoded;
        }

        /// <inheritdoc />
        public void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            BitUtil.WriteUnsigned(output, (ulong)lengthValue, 32);
            defaultValue.WriteTo(output);
            SparseArraySupport.WriteEntries(output, entries);
        }

        private void ValidateIndex(int index)
        {
            if (index < 0 || index >= lengthValue)
            {
                throw new ArgumentOutOfRangeException(nameof(index), "Index out of range. Index: " + index + " Length: " + lengthValue);
            }
        }
    }
}
