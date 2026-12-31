using System;
using System.IO;
using Dcp.IO;

namespace Dcp.Lossy
{
    /// <summary>Maps values from their observed dynamic range to fixed-width unsigned integers and back.</summary>
    public static class DynamicRangeTransformer
    {
        /// <summary>Writes the dynamic range header and fixed-width quantized values.</summary>
        public static void WriteTo(IBitOutputStream output, double[] values, int bits)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values), "Values must not be null.");
            }

            if (bits < 1 || bits > 32)
            {
                throw new ArgumentOutOfRangeException(nameof(bits), "Bits must be 1-32: " + bits);
            }

            IBitOutputStream outStream = LossySupport.RequireOutput(output);
            double minimum = double.PositiveInfinity;
            double maximum = double.NegativeInfinity;
            for (int index = 0; index < values.Length; index++)
            {
                double value = values[index];
                if (!LossySupport.IsFiniteNumber(value))
                {
                    throw new ArgumentException("Values must be finite.", nameof(values));
                }

                minimum = Math.Min(minimum, value);
                maximum = Math.Max(maximum, value);
            }

            if (values.Length == 0)
            {
                minimum = 0.0;
                maximum = 0.0;
            }

            double levels = Math.Pow(2.0, bits) - 1.0;
            double range = maximum - minimum;
            LossySupport.WriteInt32(outStream, values.Length);
            LossySupport.WriteInt32(outStream, bits);
            LossySupport.WriteDouble(outStream, minimum);
            LossySupport.WriteDouble(outStream, maximum);
            for (int index = 0; index < values.Length; index++)
            {
                double quantized = range == 0.0
                    ? 0.0
                    : LossySupport.JavaRound(((values[index] - minimum) / range) * levels);
                LossySupport.WriteUnsigned(outStream, (ulong)quantized, bits);
            }
        }

        /// <summary>Reads the dynamic range header and reconstructs values.</summary>
        public static double[] ReadFrom(IBitInputStream input)
        {
            IBitInputStream source = LossySupport.RequireInput(input);
            int count = LossySupport.ReadInt32(source);
            int bits = LossySupport.ReadInt32(source);
            if (count < 0 || bits < 1 || bits > 32)
            {
                throw new InvalidDataException("Invalid dynamic range header.");
            }

            double minimum = LossySupport.ReadDouble(source);
            double maximum = LossySupport.ReadDouble(source);
            double levels = Math.Pow(2.0, bits) - 1.0;
            double[] result = new double[count];
            for (int index = 0; index < count; index++)
            {
                ulong quantized = LossySupport.ReadUnsigned(source, bits);
                result[index] = levels == 0.0
                    ? minimum
                    : minimum + (((double)quantized / levels) * (maximum - minimum));
            }

            return result;
        }
    }
}
