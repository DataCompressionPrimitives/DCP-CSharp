using System;
using System.Globalization;

namespace Dcp.Utilities
{
    /// <summary>Numeric helpers matching JavaScript and Java integer rounding semantics.</summary>
    public static class NumericUtil
    {
        private const double MaximumSafeInteger = 9007199254740991.0;
        private const double TwoToThe32 = 4294967296.0;

        /// <summary>Rounds half-up like Java Math.round for finite numbers.</summary>
        public static double JavaRound(double value)
        {
            if (double.IsNaN(value))
            {
                return 0.0;
            }

            if (value >= 4503599627370496.0)
            {
                return value;
            }

            if (value <= -4503599627370496.0)
            {
                return value;
            }

            return Math.Floor(value + 0.5);
        }

        /// <summary>Truncates division toward zero, matching Java integer division.</summary>
        public static double TruncDiv(double dividend, double divisor)
        {
            if (divisor == 0.0)
            {
                throw new DivideByZeroException("Division by zero.");
            }

            bool negative = (dividend < 0.0) != (divisor < 0.0);
            double magnitude = Math.Floor(Math.Abs(dividend) / Math.Abs(divisor));
            return negative ? -magnitude : magnitude;
        }

        /// <summary>Truncates the remainder with the sign of the dividend, matching Java % semantics.</summary>
        public static double TruncMod(double dividend, double divisor)
        {
            return dividend - (TruncDiv(dividend, divisor) * divisor);
        }

        /// <summary>Reports whether a value is a finite integral number.</summary>
        public static bool IsInteger(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && Math.Floor(value) == value;
        }

        /// <summary>Reports whether a value is an integer within the JavaScript safe integer range.</summary>
        public static bool IsSafeInteger(double value)
        {
            return IsInteger(value) && Math.Abs(value) <= MaximumSafeInteger;
        }

        /// <summary>Validates that a value is a safe integer and returns it.</summary>
        public static double AssertSafeInteger(double value, string name)
        {
            if (!IsSafeInteger(value))
            {
                throw new ArgumentOutOfRangeException(name, name + " must be a safe integer. Value: " + value);
            }

            return value;
        }

        /// <summary>Converts a number to a signed 32-bit integer using JavaScript ToInt32 semantics.</summary>
        public static int ToInt32(double value)
        {
            return unchecked((int)ToUint32(value));
        }

        /// <summary>Converts a number to an unsigned 32-bit integer using JavaScript ToUint32 semantics.</summary>
        public static uint ToUint32(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value == 0.0)
            {
                return 0U;
            }

            double truncated = Math.Truncate(value);
            double modulo = truncated % TwoToThe32;
            if (modulo < 0.0)
            {
                modulo += TwoToThe32;
            }

            return (uint)modulo;
        }

        /// <summary>Formats an unsigned 32-bit integer as eight hexadecimal characters.</summary>
        public static string Uint32Hex(double value)
        {
            return ToUint32(value).ToString("x8", CultureInfo.InvariantCulture);
        }

        /// <summary>Returns two raised to the given exponent.</summary>
        public static double Pow2(double exponent)
        {
            return Math.Pow(2.0, exponent);
        }

        /// <summary>Multiplies two values and rejects results outside the safe integer range.</summary>
        public static double SafeMultiply(double first, double second)
        {
            double result = first * second;
            if (!IsSafeInteger(result))
            {
                throw new ArgumentOutOfRangeException(nameof(second), "Integer overflow: " + first + " * " + second);
            }

            return result;
        }
    }
}
