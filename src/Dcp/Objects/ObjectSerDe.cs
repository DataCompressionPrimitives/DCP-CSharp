using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Objects
{
    /// <summary>Self-describing SerDe for common simple object types using bit-stream primitives.</summary>
    public static class ObjectSerDe
    {
        private const int TagNull = 0;
        private const int TagBoolean = 1;
        private const int TagInteger = 2;
        private const int TagLong = 3;
        private const int TagDouble = 4;
        private const int TagString = 5;
        private const int TagBytes = 6;
        private const int LongValueBits = 65;

        /// <summary>Builds a signed 64-bit BigInteger suitable for long encoding.</summary>
        public static Dcp.Primitives.BigInteger LongValue(long value)
        {
            return new Dcp.Primitives.BigInteger(value, LongValueBits);
        }

        /// <summary>Writes a tagged value to the output stream.</summary>
        public static void WriteTo(IBitOutputStream output, object value)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (value == null)
            {
                BitUtil.WriteUnsigned(output, TagNull, 8);
                return;
            }

            if (value is bool)
            {
                BitUtil.WriteUnsigned(output, TagBoolean, 8);
                new DcpBoolean((bool)value).WriteTo(output);
                return;
            }

            if (value is int)
            {
                BitUtil.WriteUnsigned(output, TagInteger, 8);
                new Integer((int)value, 33).WriteTo(output);
                return;
            }

            if (value is long)
            {
                BitUtil.WriteUnsigned(output, TagLong, 8);
                new Dcp.Primitives.BigInteger((long)value, LongValueBits).WriteTo(output);
                return;
            }

            if (value is Dcp.Primitives.BigInteger)
            {
                Dcp.Primitives.BigInteger big = (Dcp.Primitives.BigInteger)value;
                if (big.Value < long.MinValue || big.Value > long.MaxValue)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), "Long value is out of range: " + big.Value);
                }

                BitUtil.WriteUnsigned(output, TagLong, 8);
                new Dcp.Primitives.BigInteger(big.Value, LongValueBits).WriteTo(output);
                return;
            }

            if (value is float || value is double)
            {
                BitUtil.WriteUnsigned(output, TagDouble, 8);
                new Dcp.Primitives.Decimal(Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture)).WriteTo(output);
                return;
            }

            if (value is string)
            {
                BitUtil.WriteUnsigned(output, TagString, 8);
                byte[] textBytes = TextCodec.EncodeUtf8((string)value);
                BitUtil.WriteUnsigned(output, (ulong)textBytes.Length, 32);
                output.WriteBytes(textBytes, 0, textBytes.Length);
                return;
            }

            byte[] bytes = value as byte[];
            if (bytes != null)
            {
                BitUtil.WriteUnsigned(output, TagBytes, 8);
                BitUtil.WriteUnsigned(output, (ulong)bytes.Length, 32);
                output.WriteBytes(bytes, 0, bytes.Length);
                return;
            }

            throw new ArgumentException("Unsupported object type: " + value.GetType().FullName, nameof(value));
        }

        /// <summary>Reads a tagged value from the input stream.</summary>
        public static object ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int tag = (int)BitUtil.ReadUnsigned(input, 8);
            switch (tag)
            {
                case TagNull:
                    return null;
                case TagBoolean:
                    return new DcpBoolean().ReadFrom(input).Value;
                case TagInteger:
                    return (int)new Integer(33).ReadFrom(input).Value;
                case TagLong:
                    Dcp.Primitives.BigInteger longValue = new Dcp.Primitives.BigInteger(LongValueBits).ReadFrom(input);
                    if (longValue.Value < long.MinValue || longValue.Value > long.MaxValue)
                    {
                        throw new InvalidDataException("Long value out of range: " + longValue.Value);
                    }

                    return longValue;
                case TagDouble:
                    return new Dcp.Primitives.Decimal().ReadFrom(input).DoubleValue();
                case TagString:
                case TagBytes:
                    ulong lengthValue = BitUtil.ReadUnsigned(input, 32);
                    if (lengthValue > int.MaxValue)
                    {
                        throw new InvalidDataException("Length out of range: " + lengthValue);
                    }

                    byte[] bytes = new byte[(int)lengthValue];
                    input.ReadBytes(bytes, 0, bytes.Length);
                    return tag == TagString ? (object)TextCodec.DecodeUtf8(bytes) : bytes;
                default:
                    throw new InvalidDataException("Unknown object tag: " + tag);
            }
        }
    }
}
