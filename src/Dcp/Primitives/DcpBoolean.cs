using System;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Bit-stream serializable boolean primitive.
    /// </summary>
    public sealed class DcpBoolean : IBitStreamSerializable<DcpBoolean>, IEquatable<DcpBoolean>
    {
        private readonly bool bitValue;

        /// <summary>Creates a boolean with the given value (default false).</summary>
        public DcpBoolean(bool value = false)
        {
            bitValue = value;
        }

        /// <summary>Creates a boolean from a <see cref="Bit"/>.</summary>
        public DcpBoolean(Bit value)
        {
            bitValue = value.Value;
        }

        /// <summary>The boolean value.</summary>
        public bool Value
        {
            get { return bitValue; }
        }

        /// <inheritdoc />
        public DcpBoolean ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            return new DcpBoolean(input.ReadBit());
        }

        /// <inheritdoc />
        public void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            output.WriteBit(bitValue ? Bit.True : Bit.False);
        }

        /// <inheritdoc />
        public bool Equals(DcpBoolean other)
        {
            return !ReferenceEquals(other, null) && bitValue == other.bitValue;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return Equals(obj as DcpBoolean);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            return bitValue ? 1 : 0;
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return bitValue ? "true" : "false";
        }
    }
}
