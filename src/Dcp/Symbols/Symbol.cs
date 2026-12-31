using System;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Symbols
{
    /// <summary>Abstract base type for unique derivable symbols.</summary>
    public abstract class Symbol : IBitStreamSerializable<Symbol>
    {
        private readonly int index;
        private int occurrences;

        /// <summary>Creates a symbol with the given integer index.</summary>
        protected Symbol(int indexValue)
        {
            index = indexValue;
        }

        /// <summary>The immutable symbol index.</summary>
        public int IndexValue
        {
            get { return index; }
        }

        /// <summary>Increments and returns the occurrence counter.</summary>
        public int IncrementAndGet()
        {
            return ++occurrences;
        }

        /// <summary>The occurrence counter.</summary>
        public int NumberOfOccurrences
        {
            get { return occurrences; }
        }

        /// <summary>Key identifying this symbol's distinct value within its type.</summary>
        public int Key
        {
            get { return index; }
        }

        /// <inheritdoc />
        public abstract Symbol ReadFrom(IBitInputStream input);

        /// <inheritdoc />
        public abstract void WriteTo(IBitOutputStream output);
    }
}
