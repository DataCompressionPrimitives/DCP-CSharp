using System;
using System.IO;
using Dcp.IO;

namespace Dcp.Lossy
{
    /// <summary>Logarithmic/exponential range quantizer for strictly positive values spanning many decades.</summary>
    public static class ExponentialRangeTransformer
    {
        /// <summary>Writes the log-range header and fixed-width quantized values.</summary>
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
            double minimumLog = double.PositiveInfinity;
            double maximumLog = double.NegativeInfinity;
            for (int index = 0; index < values.Length; index++)
            {
                double value = values[index];
                if (!(value > 0.0) || !LossySupport.IsFiniteNumber(value))
                {
                    throw new ArgumentException("Exponential range values must be positive finite: " + value, nameof(values));
                }

                double logarithm = Math.Log(value);
                minimumLog = Math.Min(minimumLog, logarithm);
                maximumLog = Math.Max(maximumLog, logarithm);
            }

            if (values.Length == 0)
            {
                minimumLog = 0.0;
                maximumLog = 0.0;
            }

            double levels = Math.Pow(2.0, bits) - 1.0;
            double range = maximumLog - minimumLog;
            LossySupport.WriteInt32(outStream, values.Length);
            LossySupport.WriteInt32(outStream, bits);
            LossySupport.WriteDouble(outStream, minimumLog);
            LossySupport.WriteDouble(outStream, maximumLog);
            for (int index = 0; index < values.Length; index++)
            {
                double quantized = range == 0.0
                    ? 0.0
                    : LossySupport.JavaRound(((Math.Log(values[index]) - minimumLog) / range) * levels);
                LossySupport.WriteUnsigned(outStream, (ulong)quantized, bits);
            }
        }

        /// <summary>Reads the log-range header and reconstructs positive values.</summary>
        public static double[] ReadFrom(IBitInputStream input)
        {
            IBitInputStream source = LossySupport.RequireInput(input);
            int count = LossySupport.ReadInt32(source);
            int bits = LossySupport.ReadInt32(source);
            if (count < 0 || bits < 1 || bits > 32)
            {
                throw new InvalidDataException("Invalid exponential range header.");
            }

            double minimumLog = LossySupport.ReadDouble(source);
            double maximumLog = LossySupport.ReadDouble(source);
            double levels = Math.Pow(2.0, bits) - 1.0;
            double[] result = new double[count];
            for (int index = 0; index < count; index++)
            {
                ulong quantized = LossySupport.ReadUnsigned(source, bits);
                double logarithm = levels == 0.0
                    ? minimumLog
                    : minimumLog + (((double)quantized / levels) * (maximumLog - minimumLog));
                result[index] = Math.Exp(logarithm);
            }

            return result;
        }
    }
}
