using System;
using System.Collections.Generic;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Arrays
{
    /// <summary>An explicit index/value entry stored by sparse containers.</summary>
    public sealed class SparseEntry<T>
    {
        /// <summary>Creates an entry.</summary>
        public SparseEntry(int key, T value)
        {
            Key = key;
            Value = value;
        }

        /// <summary>The non-negative index key.</summary>
        public int Key { get; }

        /// <summary>The stored value.</summary>
        public T Value { get; }
    }

    /// <summary>Shared sorted sparse-entry serialization and lookup helpers.</summary>
    public static class SparseArraySupport
    {
        /// <summary>Writes sorted entries as a 32-bit count followed by index/value pairs.</summary>
        public static void WriteEntries<T>(IBitOutputStream output, IList<SparseEntry<T>> entries)
            where T : IBitStreamSerializable<T>
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            BitUtil.WriteUnsigned(output, (ulong)entries.Count, 32);
            for (int index = 0; index < entries.Count; index++)
            {
                BitUtil.WriteUnsigned(output, (ulong)entries[index].Key, 32);
                entries[index].Value.WriteTo(output);
            }
        }

        /// <summary>Reads sorted entries and enforces the exclusive index bound.</summary>
        public static List<SparseEntry<T>> ReadEntries<T>(IBitInputStream input, T prototype, int maximumIndexExclusive)
            where T : IBitStreamSerializable<T>
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (prototype == null)
            {
                throw new ArgumentNullException(nameof(prototype));
            }

            ulong countValue = BitUtil.ReadUnsigned(input, 32);
            if (countValue > int.MaxValue)
            {
                throw new System.IO.InvalidDataException("Sparse count out of range: " + countValue);
            }

            List<SparseEntry<T>> entries = new List<SparseEntry<T>>();
            for (int entryIndex = 0; entryIndex < (int)countValue; entryIndex++)
            {
                ulong indexValue = BitUtil.ReadUnsigned(input, 32);
                if (indexValue >= (ulong)maximumIndexExclusive)
                {
                    throw new System.IO.InvalidDataException("Sparse index out of range: " + indexValue);
                }

                T value = prototype.ReadFrom(input);
                Put(entries, (int)indexValue, value);
            }

            return entries;
        }

        /// <summary>Finds an entry by key, or null when absent.</summary>
        public static SparseEntry<T> Find<T>(IList<SparseEntry<T>> entries, int key)
        {
            for (int index = 0; index < entries.Count; index++)
            {
                if (entries[index].Key == key)
                {
                    return entries[index];
                }
            }

            return null;
        }

        /// <summary>Inserts or replaces an entry while preserving ascending key order.</summary>
        public static void Put<T>(List<SparseEntry<T>> entries, int key, T value)
        {
            for (int index = 0; index < entries.Count; index++)
            {
                if (entries[index].Key == key)
                {
                    entries[index] = new SparseEntry<T>(key, value);
                    return;
                }
            }

            entries.Add(new SparseEntry<T>(key, value));
            entries.Sort(delegate (SparseEntry<T> first, SparseEntry<T> second)
            {
                return first.Key.CompareTo(second.Key);
            });
        }

        /// <summary>Removes an entry by key.</summary>
        public static bool Remove<T>(List<SparseEntry<T>> entries, int key, out T value)
        {
            for (int index = 0; index < entries.Count; index++)
            {
                if (entries[index].Key == key)
                {
                    value = entries[index].Value;
                    entries.RemoveAt(index);
                    return true;
                }
            }

            value = default(T);
            return false;
        }

        /// <summary>Returns a copy of the entries.</summary>
        public static List<SparseEntry<T>> CopyEntries<T>(IList<SparseEntry<T>> entries)
        {
            List<SparseEntry<T>> copy = new List<SparseEntry<T>>(entries.Count);
            for (int index = 0; index < entries.Count; index++)
            {
                copy.Add(new SparseEntry<T>(entries[index].Key, entries[index].Value));
            }

            return copy;
        }
    }
}
