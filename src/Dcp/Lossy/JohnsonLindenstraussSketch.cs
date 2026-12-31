using System;
using Dcp.Codecs;
using Int64 = Dcp.Codecs.Int64;

namespace Dcp.Lossy
{
    /// <summary>
    /// Seeded sparse-sign Johnson-Lindenstrauss sketching for dimensionality reduction.
    /// Double overloads use double-precision hashing; float overloads and SketchFloats use
    /// single-precision hashing.
    /// </summary>
    public static class JohnsonLindenstraussSketch
    {
        private static readonly LongBits ZeroBits = new LongBits(0U, 0U);

        private static LongBits DoubleBits(double value)
        {
            return value == 0.0 ? ZeroBits : Int64.DoubleToRawWords(value);
        }

        private static LongBits FloatBits(double value)
        {
            if (value == 0.0)
            {
                return ZeroBits;
            }

            uint raw = Int64.FloatToRaw32((float)value);
            uint hi = (raw & 0x80000000U) != 0U ? 0xffffffffU : 0U;
            return new LongBits(hi, raw);
        }

        private static void ValidateDimension(int dimensions, int nonzerosPerCoordinate)
        {
            if (dimensions <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(dimensions), "Sketch dimensions must be positive: " + dimensions);
            }

            if (nonzerosPerCoordinate <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(nonzerosPerCoordinate),
                    "Nonzeros per coordinate must be positive: " + nonzerosPerCoordinate);
            }
        }

        private static double[] SketchDouble(double[] vector, int dimensions, int nonzerosPerCoordinate, LongBits seed)
        {
            ValidateDimension(dimensions, nonzerosPerCoordinate);
            double[] result = new double[dimensions];
            double scale = 1.0 / Math.Sqrt(nonzerosPerCoordinate);
            for (int index = 0; index < vector.Length; index++)
            {
                double value = vector[index];
                LongBits bits = DoubleBits(value);
                LongBits indexShifted = LossySupport.ShiftLeftLongBits(LossySupport.ToLongBits((long)index), 32);
                LongBits state = LossySupport.Mix(
                    LossySupport.XorLongBits(seed, LossySupport.Mix(LossySupport.XorLongBits(indexShifted, bits))));
                for (int nonzero = 0; nonzero < nonzerosPerCoordinate; nonzero++)
                {
                    state = LossySupport.Mix(
                        LossySupport.AddLongBits(
                            LossySupport.AddLongBits(state, LossySupport.Gamma),
                            LossySupport.ToLongBits((long)nonzero)));
                    int bucket = LossySupport.BoundedInt(state, dimensions);
                    double sign = ((state.Hi >> 31) & 1U) == 0U ? 1.0 : -1.0;
                    result[bucket] += value * sign * scale;
                }
            }

            return result;
        }

        private static double[] SketchFloat(double[] vector, int dimensions, int nonzerosPerCoordinate, LongBits seed)
        {
            ValidateDimension(dimensions, nonzerosPerCoordinate);
            double[] result = new double[dimensions];
            double scale = LossySupport.NormalizeFloat(1.0 / Math.Sqrt(nonzerosPerCoordinate));
            for (int index = 0; index < vector.Length; index++)
            {
                double value = LossySupport.NormalizeFloat(vector[index]);
                LongBits bits = FloatBits(value);
                LongBits indexShifted = LossySupport.ShiftLeftLongBits(LossySupport.ToLongBits((long)index), 32);
                LongBits state = LossySupport.Mix(
                    LossySupport.XorLongBits(seed, LossySupport.Mix(LossySupport.XorLongBits(indexShifted, bits))));
                for (int nonzero = 0; nonzero < nonzerosPerCoordinate; nonzero++)
                {
                    state = LossySupport.Mix(
                        LossySupport.AddLongBits(
                            LossySupport.AddLongBits(state, LossySupport.Gamma),
                            LossySupport.ToLongBits((long)nonzero)));
                    int bucket = LossySupport.BoundedInt(state, dimensions);
                    double sign = ((state.Hi >> 31) & 1U) == 0U ? 1.0 : -1.0;
                    double signed = LossySupport.NormalizeFloat(value * sign);
                    double term = LossySupport.NormalizeFloat(signed * scale);
                    result[bucket] = LossySupport.NormalizeFloat(result[bucket] + term);
                }
            }

            return result;
        }

        private static double[] ConvertFloats(float[] vector)
        {
            if (vector == null)
            {
                throw new ArgumentNullException(nameof(vector), "Vector must not be null.");
            }

            double[] values = new double[vector.Length];
            for (int index = 0; index < vector.Length; index++)
            {
                values[index] = vector[index];
            }

            return values;
        }

        /// <summary>Sketches a double-precision vector with two nonzeros and the default GAMMA seed.</summary>
        public static double[] Sketch(double[] vector, int dimensions)
        {
            return Sketch(vector, dimensions, 2, LossySupport.Gamma);
        }

        /// <summary>Sketches a double-precision vector with the default GAMMA seed.</summary>
        public static double[] Sketch(double[] vector, int dimensions, int nonzerosPerCoordinate)
        {
            return Sketch(vector, dimensions, nonzerosPerCoordinate, LossySupport.Gamma);
        }

        /// <summary>Sketches a double-precision vector with a safe-integer seed.</summary>
        public static double[] Sketch(double[] vector, int dimensions, int nonzerosPerCoordinate, long seed)
        {
            return Sketch(vector, dimensions, nonzerosPerCoordinate, LossySupport.ToLongBits(seed));
        }

        /// <summary>Sketches a double-precision vector with an explicit 64-bit seed.</summary>
        public static double[] Sketch(double[] vector, int dimensions, int nonzerosPerCoordinate, LongBits seed)
        {
            if (vector == null)
            {
                throw new ArgumentNullException(nameof(vector), "Vector must not be null.");
            }

            return SketchDouble(vector, dimensions, nonzerosPerCoordinate, seed);
        }

        /// <summary>Sketches a single-precision vector with two nonzeros and the default GAMMA seed.</summary>
        public static double[] Sketch(float[] vector, int dimensions)
        {
            return Sketch(vector, dimensions, 2, LossySupport.Gamma);
        }

        /// <summary>Sketches a single-precision vector with the default GAMMA seed.</summary>
        public static double[] Sketch(float[] vector, int dimensions, int nonzerosPerCoordinate)
        {
            return Sketch(vector, dimensions, nonzerosPerCoordinate, LossySupport.Gamma);
        }

        /// <summary>Sketches a single-precision vector with a safe-integer seed.</summary>
        public static double[] Sketch(float[] vector, int dimensions, int nonzerosPerCoordinate, long seed)
        {
            return Sketch(vector, dimensions, nonzerosPerCoordinate, LossySupport.ToLongBits(seed));
        }

        /// <summary>Sketches a single-precision vector with an explicit 64-bit seed.</summary>
        public static double[] Sketch(float[] vector, int dimensions, int nonzerosPerCoordinate, LongBits seed)
        {
            return SketchFloat(ConvertFloats(vector), dimensions, nonzerosPerCoordinate, seed);
        }

        /// <summary>Always applies single-precision float sketching semantics.</summary>
        public static double[] SketchFloats(double[] vector, int dimensions)
        {
            return SketchFloats(vector, dimensions, 2, LossySupport.Gamma);
        }

        /// <summary>Always applies single-precision float sketching semantics.</summary>
        public static double[] SketchFloats(double[] vector, int dimensions, int nonzerosPerCoordinate)
        {
            return SketchFloats(vector, dimensions, nonzerosPerCoordinate, LossySupport.Gamma);
        }

        /// <summary>Always applies single-precision float sketching semantics.</summary>
        public static double[] SketchFloats(double[] vector, int dimensions, int nonzerosPerCoordinate, long seed)
        {
            return SketchFloats(vector, dimensions, nonzerosPerCoordinate, LossySupport.ToLongBits(seed));
        }

        /// <summary>Always applies single-precision float sketching semantics.</summary>
        public static double[] SketchFloats(double[] vector, int dimensions, int nonzerosPerCoordinate, LongBits seed)
        {
            if (vector == null)
            {
                throw new ArgumentNullException(nameof(vector), "Vector must not be null.");
            }

            return SketchFloat(vector, dimensions, nonzerosPerCoordinate, seed);
        }

        /// <summary>Always applies single-precision float sketching semantics to a float vector.</summary>
        public static double[] SketchFloats(float[] vector, int dimensions, int nonzerosPerCoordinate, long seed)
        {
            return SketchFloats(ConvertFloats(vector), dimensions, nonzerosPerCoordinate, LossySupport.ToLongBits(seed));
        }

        /// <summary>Always applies double-precision sketching semantics.</summary>
        public static double[] SketchDoubles(double[] vector, int dimensions)
        {
            return SketchDoubles(vector, dimensions, 2, LossySupport.Gamma);
        }

        /// <summary>Always applies double-precision sketching semantics.</summary>
        public static double[] SketchDoubles(double[] vector, int dimensions, int nonzerosPerCoordinate)
        {
            return SketchDoubles(vector, dimensions, nonzerosPerCoordinate, LossySupport.Gamma);
        }

        /// <summary>Always applies double-precision sketching semantics.</summary>
        public static double[] SketchDoubles(double[] vector, int dimensions, int nonzerosPerCoordinate, long seed)
        {
            return SketchDoubles(vector, dimensions, nonzerosPerCoordinate, LossySupport.ToLongBits(seed));
        }

        /// <summary>Always applies double-precision sketching semantics.</summary>
        public static double[] SketchDoubles(double[] vector, int dimensions, int nonzerosPerCoordinate, LongBits seed)
        {
            if (vector == null)
            {
                throw new ArgumentNullException(nameof(vector), "Vector must not be null.");
            }

            return SketchDouble(vector, dimensions, nonzerosPerCoordinate, seed);
        }
    }
}
