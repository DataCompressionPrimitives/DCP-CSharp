using System;
using System.Collections.Generic;

namespace Dcp.Symbols
{
    /// <summary>Multiton registry for unique Symbol instances.</summary>
    public sealed class SymbolMultiton<K, S>
        where S : Symbol
    {
        private readonly Func<K, S> creator;
        private readonly List<K> keys = new List<K>();
        private readonly List<S> symbolsList = new List<S>();
        private readonly Dictionary<K, int> indexByKey;

        /// <summary>Creates a multiton with the given symbol creator.</summary>
        public SymbolMultiton(Func<K, S> creator)
        {
            if (creator == null)
            {
                throw new ArgumentNullException(nameof(creator));
            }

            this.creator = creator;
            indexByKey = new Dictionary<K, int>();
        }

        /// <summary>Returns the existing symbol for a key or creates and registers a new one.</summary>
        public S Intern(K key)
        {
            if (key == null)
            {
                throw new ArgumentNullException(nameof(key));
            }

            int existingIndex;
            if (indexByKey.TryGetValue(key, out existingIndex))
            {
                return symbolsList[existingIndex];
            }

            S created = creator(key);
            if (created == null)
            {
                throw new InvalidOperationException("Symbol creator returned null.");
            }

            if (symbolsList.Contains(created))
            {
                throw new InvalidOperationException("Symbol creator reused an existing symbol.");
            }

            indexByKey[key] = symbolsList.Count;
            keys.Add(key);
            symbolsList.Add(created);
            return created;
        }

        /// <summary>Returns the symbol registered for a key, or null when absent.</summary>
        public S Get(K key)
        {
            int index;
            return key != null && indexByKey.TryGetValue(key, out index) ? symbolsList[index] : null;
        }

        /// <summary>Returns the key associated with a registered symbol instance.</summary>
        public K KeyOf(S symbol)
        {
            int index = symbolsList.IndexOf(symbol);
            if (index < 0)
            {
                throw new ArgumentException("Symbol is not registered in this multiton.", nameof(symbol));
            }

            return keys[index];
        }

        /// <summary>Reports whether this exact symbol instance is registered.</summary>
        public bool Contains(S symbol)
        {
            return symbolsList.Contains(symbol);
        }

        /// <summary>Reports whether a key is registered.</summary>
        public bool ContainsKey(K key)
        {
            return key != null && indexByKey.ContainsKey(key);
        }

        /// <summary>The number of registered symbols.</summary>
        public int Size
        {
            get { return symbolsList.Count; }
        }

        /// <summary>Returns a copy of the registered symbols in insertion order.</summary>
        public List<S> Symbols()
        {
            return new List<S>(symbolsList);
        }
    }
}
