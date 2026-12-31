using System;

namespace Dcp.Radio
{
    /// <summary>APRS Base-91 telemetry/coordinate digit encoding using ASCII 33..123.</summary>
    public static class AprsBase91
    {
        private const int Base = 91;
        private const int MinimumChar = 33;
        private const int MaximumChar = 123;

        /// <summary>Encodes a non-negative 64-bit value into the requested number of Base-91 characters.</summary>
        public static string Encode(long value, int digits)
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Base-91 value must be non-negative.");
            }

            if (digits < 1 || digits > 10)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(digits),
                    "Base-91 digits must be in range 1-10.");
            }

            long maximum = 1;
            for (int index = 0; index < digits; index++)
            {
                if (maximum > long.MaxValue / Base)
                {
                    throw new ArgumentOutOfRangeException(nameof(digits), "Base-91 digit count is too large.");
                }

                maximum *= Base;
            }

            if (value >= maximum)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    "Value does not fit in requested Base-91 digits.");
            }

            char[] characters = new char[digits];
            long remaining = value;
            for (int index = digits - 1; index >= 0; index--)
            {
                characters[index] = (char)(MinimumChar + (int)(remaining % Base));
                remaining /= Base;
            }

            return new string(characters);
        }

        /// <summary>Decodes a Base-91 string into a signed 64-bit value.</summary>
        public static long Decode(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text), "Base-91 text must not be null or empty.");
            }

            if (text.Length == 0)
            {
                throw new ArgumentException("Base-91 text must not be null or empty.", nameof(text));
            }

            if (text.Length > 10)
            {
                throw new ArgumentException("Base-91 text is too long.", nameof(text));
            }

            long value = 0;
            for (int index = 0; index < text.Length; index++)
            {
                int character = text[index];
                if (character < MinimumChar || character > MaximumChar)
                {
                    throw new ArgumentException("Invalid Base-91 character: " + character, nameof(text));
                }

                int digit = character - MinimumChar;
                if (value > (long.MaxValue - digit) / Base)
                {
                    throw new OverflowException("Base-91 value overflows long.");
                }

                value = (value * Base) + digit;
            }

            return value;
        }
    }
}
