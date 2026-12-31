using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Protobuf/Thrift-style base-128 varint (7 data bits per byte, LSB group first).
    /// </summary>
    public sealed class Base128Varint : IBitStreamSerializable<Base128Varint>, IEquatable<Base128Varint>
    {
        private readonly bool signed;

        /// <summary>Creates an unsigned zero varint.</summary>
        public Base128Varint()
            : this(0UL, false)
        {
        }

        private Base128Varint(ulong value, bool signed)
        {
            UnsignedValue = value;
            this.signed = signed;
        }

        /// <summary>The stored raw (unsigned or ZigZag-encoded) value.</summary>
        public ulong UnsignedValue { get; }

        /// <summary>The decoded signed value when this instance is signed.</summary>
        public long SignedValue
        {
            get { return signed ? ZigZagUtil.ZigZagDecode(UnsignedValue) : checked((long)UnsignedValue); }
        }

        /// <summary>Returns true when this instance uses signed ZigZag encoding.</summary>
        public bool IsSigned
        {
            get { return signed; }
        }

        /// <summary>Writes an unsigned varint.</summary>
        public static void WriteUnsigned(IBitOutputStream output, ulong value)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            ulong remaining = value;
            while (remaining >= 128UL)
            {
                output.WriteByte((byte)((remaining & 0x7FUL) | 0x80UL));
                remaining >>= 7;
            }

            output.WriteByte((byte)remaining);
        }

        /// <summary>Reads an unsigned varint.</summary>
        public static ulong ReadUnsigned(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong result = 0;
            int shift = 0;
            while (shift < 64)
            {
                byte current = input.ReadByte();
                if (shift == 63)
                {
                    if ((current & 0xFE) != 0)
                    {
                        throw new InvalidDataException("Base-128 varint overflows 64 bits.");
                    }

                    result |= (ulong)(current & 1) << 63;
                    if ((current & 0x80) != 0)
                    {
                        throw new InvalidDataException("Base-128 varint is too long.");
                    }

                    return result;
                }

                result |= (ulong)(current & 0x7F) << shift;
                if ((current & 0x80) == 0)
                {
                    return result;
                }

                shift += 7;
            }

            throw new InvalidDataException("Base-128 varint is too long.");
        }

        /// <summary>Writes a ZigZag-encoded signed varint.</summary>
        public static void WriteSigned(IBitOutputStream output, long value)
        {
            WriteUnsigned(output, ZigZagUtil.ZigZagEncode(value));
        }

        /// <summary>Reads and decodes a ZigZag-encoded signed varint.</summary>
        public static long ReadSigned(IBitInputStream input)
        {
            return ZigZagUtil.ZigZagDecode(ReadUnsigned(input));
        }

        /// <summary>Creates an unsigned wrapper.</summary>
        public static Base128Varint FromUnsigned(ulong value)
        {
            return new Base128Varint(value, false);
        }

        /// <summary>Creates a signed wrapper.</summary>
        public static Base128Varint FromSigned(long value)
        {
            return new Base128Varint(ZigZagUtil.ZigZagEncode(value), true);
        }

        /// <inheritdoc />
        public Base128Varint ReadFrom(IBitInputStream input)
        {
            return signed ? FromSigned(ReadSigned(input)) : FromUnsigned(ReadUnsigned(input));
        }

        /// <inheritdoc />
        public void WriteTo(IBitOutputStream output)
        {
            WriteUnsigned(output, UnsignedValue);
        }

        /// <inheritdoc />
        public bool Equals(Base128Varint other)
        {
            return !ReferenceEquals(other, null) && signed == other.signed && UnsignedValue == other.UnsignedValue;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return Equals(obj as Base128Varint);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                return (UnsignedValue.GetHashCode() * 397) ^ signed.GetHashCode();
            }
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return signed ? SignedValue.ToString() : UnsignedValue.ToString();
        }
    }
}
