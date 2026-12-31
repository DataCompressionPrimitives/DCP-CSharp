using System;
using System.Collections.Generic;

namespace Dcp.Symbols
{
    /// <summary>Lazily interns a key iterator through a <see cref="SymbolMultiton{K,S}"/>.</summary>
    public sealed class SymbolIterator<K, S>
        where S : Symbol
    {
        private readonly SymbolMultiton<K, S> multiton;
        private readonly IEnumerator<K> keys;

        /// <summary>Creates an iterator over keys interned by the multiton.</summary>
        public SymbolIterator(SymbolMultiton<K, S> multiton, IEnumerable<K> keys)
        {
            if (multiton == null)
            {
                throw new ArgumentNullException(nameof(multiton));
            }

            if (keys == null)
            {
                throw new ArgumentNullException(nameof(keys));
            }

            this.multiton = multiton;
            this.keys = keys.GetEnumerator();
        }

        /// <summary>Reports whether more keys remain.</summary>
        public bool HasNext()
        {
            return keys.MoveNext();
        }

        /// <summary>Returns the interned symbol for the next key.</summary>
        public S Next()
        {
            return multiton.Intern(keys.Current);
        }
    }
}
