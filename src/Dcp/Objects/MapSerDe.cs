using System;
using System.Collections.Generic;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Objects
{
    /// <summary>An entry view returned by <see cref="MapSerDe{K,V}.EntrySet"/>.</summary>
    public sealed class MapEntry<K, V>
    {
        /// <summary>Creates a map entry view.</summary>
        public MapEntry(K key, V value)
        {
            Key = key;
            Value = value;
        }

        /// <summary>The entry key.</summary>
        public K Key { get; }

        /// <summary>The entry value.</summary>
        public V Value { get; }
    }

    /// <summary>SerDe for maps whose keys and values implement <see cref="IBitStreamSerializable{T}"/>.</summary>
    public sealed class MapSerDe<K, V> : IBitStreamSerializable<MapSerDe<K, V>>
        where K : IBitStreamSerializable<K>
        where V : IBitStreamSerializable<V>
    {
        private readonly K keyPrototype;
        private readonly V valuePrototype;
        private readonly List<K> keys = new List<K>();
        private readonly List<V> values = new List<V>();
        private readonly Dictionary<K, int> indexByKey = new Dictionary<K, int>();

        /// <summary>Creates a map serializer with key and value prototypes.</summary>
        public MapSerDe(K keyPrototype, V valuePrototype)
        {
            if (keyPrototype == null)
            {
                throw new ArgumentNullException(nameof(keyPrototype));
            }

            if (valuePrototype == null)
            {
                throw new ArgumentNullException(nameof(valuePrototype));
            }

            this.keyPrototype = keyPrototype;
            this.valuePrototype = valuePrototype;
        }

        /// <summary>Maps a key to a value and returns the previous value, or default when newly inserted.</summary>
        public V Put(K key, V value)
        {
            if (key == null)
            {
                throw new ArgumentNullException(nameof(key));
            }

            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            int existingIndex;
            if (indexByKey.TryGetValue(key, out existingIndex))
            {
                V previous = values[existingIndex];
                values[existingIndex] = value;
                return previous;
            }

            indexByKey[key] = keys.Count;
            keys.Add(key);
            values.Add(value);
            return default(V);
        }

        /// <summary>Returns the value for a key, or default when absent.</summary>
        public V Get(K key)
        {
            if (key == null)
            {
                return default(V);
            }

            int index;
            return indexByKey.TryGetValue(key, out index) ? values[index] : default(V);
        }

        /// <summary>The number of mappings.</summary>
        public int Size
        {
            get { return keys.Count; }
        }

        /// <summary>Returns insertion-ordered entries.</summary>
        public List<MapEntry<K, V>> EntrySet()
        {
            List<MapEntry<K, V>> entries = new List<MapEntry<K, V>>(keys.Count);
            for (int index = 0; index < keys.Count; index++)
            {
                entries.Add(new MapEntry<K, V>(keys[index], values[index]));
            }

            return entries;
        }

        /// <inheritdoc />
        public MapSerDe<K, V> ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong countValue = BitUtil.ReadUnsigned(input, 32);
            if (countValue > int.MaxValue)
            {
                throw new System.IO.InvalidDataException("Map count out of range: " + countValue);
            }

            MapSerDe<K, V> decoded = new MapSerDe<K, V>(keyPrototype, valuePrototype);
            for (int index = 0; index < (int)countValue; index++)
            {
                K key = keyPrototype.ReadFrom(input);
                V value = valuePrototype.ReadFrom(input);
                decoded.Put(key, value);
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

            BitUtil.WriteUnsigned(output, (ulong)keys.Count, 32);
            for (int index = 0; index < keys.Count; index++)
            {
                keys[index].WriteTo(output);
                values[index].WriteTo(output);
            }
        }
    }
}
