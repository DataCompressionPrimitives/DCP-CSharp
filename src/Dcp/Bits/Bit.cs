using System;

namespace Dcp.Bits
{
    /// <summary>
    /// A single immutable bit value with boolean and integer helpers.
    /// </summary>
    public readonly struct Bit : IEquatable<Bit>
    {
        /// <summary>The zero bit.</summary>
        public static readonly Bit False = new Bit(false);

        /// <summary>The one bit.</summary>
        public static readonly Bit True = new Bit(true);

        private readonly bool value;

        private Bit(bool value)
        {
            this.value = value;
        }

        /// <summary>The boolean value of this bit.</summary>
        public bool Value
        {
            get { return value; }
        }

        /// <summary>Returns 0 for <see cref="False"/> and 1 for <see cref="True"/>.</summary>
        public int IntValue
        {
            get { return value ? 1 : 0; }
        }

        /// <summary>Creates a bit from a boolean.</summary>
        public static Bit FromBoolean(bool value)
        {
            return value ? True : False;
        }

        /// <summary>Parses a bit from "0" or "1".</summary>
        public static Bit Parse(string value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            if (value.Length == 1)
            {
                if (value[0] == '0')
                {
                    return False;
                }

                if (value[0] == '1')
                {
                    return True;
                }
            }

            throw new FormatException("Value should be 0 or 1. Value: " + value);
        }

        /// <summary>Creates a bit from an integer that must be 0 or 1.</summary>
        public static Bit FromInt32(int value)
        {
            if (value == 0)
            {
                return False;
            }

            if (value == 1)
            {
                return True;
            }

            throw new ArgumentOutOfRangeException(nameof(value), "Value should be 0 or 1. Value: " + value);
        }

        /// <summary>Converts a boolean to a bit.</summary>
        public static implicit operator Bit(bool value)
        {
            return FromBoolean(value);
        }

        /// <summary>Converts a bit to a boolean.</summary>
        public static implicit operator bool(Bit bit)
        {
            return bit.value;
        }

        /// <summary>Returns "0" or "1".</summary>
        public override string ToString()
        {
            return value ? "1" : "0";
        }

        /// <inheritdoc />
        public bool Equals(Bit other)
        {
            return value == other.value;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return obj is Bit && Equals((Bit)obj);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            return value ? 1 : 0;
        }

        /// <summary>Compares two bits for equality.</summary>
        public static bool operator ==(Bit left, Bit right)
        {
            return left.Equals(right);
        }

        /// <summary>Compares two bits for inequality.</summary>
        public static bool operator !=(Bit left, Bit right)
        {
            return !left.Equals(right);
        }
    }
}
