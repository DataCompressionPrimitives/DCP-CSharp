using System;
using System.IO;
using System.Text.RegularExpressions;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>Arbitrary precision decimal with fixed-width signed serialization.</summary>
    public sealed class BigDecimal : IBitStreamSerializable<BigDecimal>, IEquatable<BigDecimal>
    {
        private readonly string unscaled;
        private readonly int decimalScale;
        private readonly int valueBits;
        private readonly int scaleBits;

        /// <summary>Creates zero with the given value and scale widths.</summary>
        public BigDecimal(int valueBits, int scaleBits)
            : this("0", 0, valueBits, scaleBits)
        {
        }

        /// <summary>Creates a decimal from a text value.</summary>
        public BigDecimal(string value, int valueBits, int scaleBits)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            int scale;
            string parsedUnscaled = Parse(value, out scale);
            this.unscaled = parsedUnscaled;
            decimalScale = scale;
            this.valueBits = ValidateWidth(valueBits, "Value");
            this.scaleBits = ValidateWidth(scaleBits, "Scale");
            new BigInteger(this.unscaled, this.valueBits);
            if (Math.Abs((long)scale) >= (1L << (this.scaleBits - 1)))
            {
                throw new ArgumentOutOfRangeException(nameof(scaleBits), "Scale does not fit in given size. Scale: " + scale + " Size: " + this.scaleBits);
            }
        }

        /// <summary>Creates a decimal from unscaled and scale parts.</summary>
        public BigDecimal(string unscaled, int scale, int valueBits, int scaleBits)
        {
            if (unscaled == null)
            {
                throw new ArgumentNullException(nameof(unscaled));
            }

            this.unscaled = unscaled == "-0" ? "0" : unscaled;
            decimalScale = scale;
            this.valueBits = ValidateWidth(valueBits, "Value");
            this.scaleBits = ValidateWidth(scaleBits, "Scale");
            new BigInteger(this.unscaled, this.valueBits);
            if (Math.Abs((long)scale) >= (1L << (this.scaleBits - 1)))
            {
                throw new ArgumentOutOfRangeException(nameof(scaleBits), "Scale does not fit in given size. Scale: " + scale + " Size: " + this.scaleBits);
            }
        }

        /// <summary>The unscaled integer value as a decimal string.</summary>
        public string UnscaledValue
        {
            get { return unscaled; }
        }

        /// <summary>The decimal scale (digits to the right of the decimal point).</summary>
        public int Scale
        {
            get { return decimalScale; }
        }

        /// <summary>The width of the unscaled value field.</summary>
        public int ValueBits
        {
            get { return valueBits; }
        }

        /// <summary>The width of the scale field.</summary>
        public int ScaleBits
        {
            get { return scaleBits; }
        }

        /// <summary>The total encoded size in bits.</summary>
        public int SizeInBits
        {
            get { return valueBits + scaleBits; }
        }

        /// <summary>Returns the plain decimal string representation.</summary>
        public string ToPlainString()
        {
            bool negative = unscaled.Length > 0 && unscaled[0] == '-';
            string digits = negative ? unscaled.Substring(1) : unscaled;
            string result;
            if (decimalScale <= 0)
            {
                result = digits + new string('0', -decimalScale);
            }
            else if (digits.Length > decimalScale)
            {
                result = digits.Substring(0, digits.Length - decimalScale) + "." + digits.Substring(digits.Length - decimalScale);
            }
            else
            {
                result = "0." + new string('0', decimalScale - digits.Length) + digits;
            }

            return (negative ? "-" : string.Empty) + result;
        }

        /// <inheritdoc />
        public BigDecimal ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            string decodedUnscaled = new BigInteger(valueBits).ReadFrom(input).Value.ToString();
            BigInteger decodedScale = new BigInteger(scaleBits).ReadFrom(input);
            if (decodedScale.Value < int.MinValue || decodedScale.Value > int.MaxValue)
            {
                throw new InvalidDataException("Decoded scale out of range. Scale: " + decodedScale.Value);
            }

            return new BigDecimal(decodedUnscaled, (int)decodedScale.Value, valueBits, scaleBits);
        }

        /// <inheritdoc />
        public void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            new BigInteger(unscaled, valueBits).WriteTo(output);
            new BigInteger(decimalScale, scaleBits).WriteTo(output);
        }

        /// <inheritdoc />
        public bool Equals(BigDecimal other)
        {
            return !ReferenceEquals(other, null) && unscaled == other.unscaled && decimalScale == other.decimalScale;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return Equals(obj as BigDecimal);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                return (unscaled.GetHashCode() * 397) ^ decimalScale;
            }
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return ToPlainString();
        }

        private static string Parse(string value, out int scale)
        {
            string text = value.Trim();
            if (!Regex.IsMatch(text, @"^[+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?$"))
            {
                throw new FormatException("Invalid decimal value: " + value);
            }

            bool negative = false;
            if (text[0] == '-' || text[0] == '+')
            {
                negative = text[0] == '-';
                text = text.Substring(1);
            }

            int exponent = 0;
            int exponentIndex = text.IndexOfAny(new char[] { 'e', 'E' });
            if (exponentIndex >= 0)
            {
                exponent = int.Parse(text.Substring(exponentIndex + 1), System.Globalization.CultureInfo.InvariantCulture);
                text = text.Substring(0, exponentIndex);
            }

            int parsedScale = 0;
            int dotIndex = text.IndexOf('.');
            if (dotIndex >= 0)
            {
                parsedScale = text.Length - dotIndex - 1;
                text = text.Substring(0, dotIndex) + text.Substring(dotIndex + 1);
            }

            parsedScale -= exponent;
            text = text.TrimStart('0');
            if (text.Length == 0)
            {
                text = "0";
                negative = false;
            }

            scale = parsedScale;
            return (negative ? "-" : string.Empty) + text;
        }

        private static int ValidateWidth(int width, string label)
        {
            if (width < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(width), label + " size must be at least 1. Size: " + width);
            }

            return width;
        }
    }
}
