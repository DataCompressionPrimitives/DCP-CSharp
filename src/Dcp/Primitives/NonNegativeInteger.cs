using System;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Base class for non-negative variable-length integer primitives.
    /// </summary>
    /// <typeparam name="T">The concrete primitive type.</typeparam>
    public abstract class NonNegativeInteger<T> : IBitStreamSerializable<T>, IEquatable<T>
        where T : NonNegativeInteger<T>
    {
        /// <summary>Creates a primitive with a validated non-negative value.</summary>
        protected NonNegativeInteger(ulong value)
        {
            GolombUtil.ValidateValue(value);
            Value = value;
        }

        /// <summary>The non-negative integral value.</summary>
        public ulong Value { get; }

        /// <summary>The encoded size in bits for this value and its parameters.</summary>
        public abstract int SizeInBits { get; }

        /// <inheritdoc />
        public abstract T ReadFrom(IBitInputStream input);

        /// <inheritdoc />
        public abstract void WriteTo(IBitOutputStream output);

        /// <inheritdoc />
        public bool Equals(T other)
        {
            return !ReferenceEquals(other, null) && Value == other.Value;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return Equals(obj as T);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            return Value.GetHashCode();
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return Value.ToString();
        }
    }
}
