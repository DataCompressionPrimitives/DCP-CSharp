using System;

namespace Dcp.Graphics
{
    /// <summary>Numeric helpers shared by graphics primitives.</summary>
    public static class GraphicsSupport
    {
        /// <summary>Rounds a number to the nearest IEEE-754 single-precision value.</summary>
        public static double ToFloat32(double value)
        {
            return (double)(float)value;
        }

        /// <summary>Reports whether a value is a finite number.</summary>
        public static bool IsFiniteNumber(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>Reports whether a value is a finite integer number.</summary>
        public static bool IsIntegerNumber(double value)
        {
            return IsFiniteNumber(value) && Math.Floor(value) == value;
        }

        /// <summary>Creates a defensive copy of an integer array.</summary>
        public static int[] CopyIntArray(int[] values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            int[] result = new int[values.Length];
            Array.Copy(values, result, values.Length);
            return result;
        }

        /// <summary>Creates a defensive single-precision copy of a floating-point array.</summary>
        public static double[] CopyFloatArray(double[] values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            double[] result = new double[values.Length];
            for (int index = 0; index < values.Length; index++)
            {
                result[index] = ToFloat32(values[index]);
            }

            return result;
        }

        /// <summary>Rounds half-up like Java Math.round for finite numbers.</summary>
        internal static double JavaRound(double value)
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
    }
}
