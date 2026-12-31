using System;
using System.IO;
using Dcp.IO;

namespace Dcp.Lossy
{
    /// <summary>Uniform scalar quantizer with a fixed step size.</summary>
    public static class ScalarQuantizer
    {
        private static void ValidateStep(double stepSize)
        {
            if (!(stepSize > 0.0) || !LossySupport.IsFiniteNumber(stepSize))
            {
                throw new ArgumentOutOfRangeException(nameof(stepSize), "Step size must be positive and finite.");
            }
        }

        private static int QuantizeScalar(double value, double stepSize)
        {
            if (!LossySupport.IsFiniteNumber(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Value must be finite: " + value);
            }

            double quantized = LossySupport.JavaRound(value / stepSize);
            if (quantized < -2147483648.0 || quantized > 2147483647.0)
            {
                throw new OverflowException("Quantized value out of range: " + quantized);
            }

            return (int)quantized;
        }

        /// <summary>Quantizes one value to a signed 32-bit level.</summary>
        public static int Quantize(double value, double stepSize)
        {
            ValidateStep(stepSize);
            return QuantizeScalar(value, stepSize);
        }

        /// <summary>Quantizes an array of values to signed 32-bit levels.</summary>
        public static int[] Quantize(double[] values, double stepSize)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values), "Values must not be null.");
            }

            ValidateStep(stepSize);
            int[] result = new int[values.Length];
            for (int index = 0; index < values.Length; index++)
            {
                result[index] = QuantizeScalar(values[index], stepSize);
            }

            return result;
        }

        /// <summary>Dequantizes one level with the step size.</summary>
        public static double Dequantize(double quantized, double stepSize)
        {
            ValidateStep(stepSize);
            return quantized * stepSize;
        }

        /// <summary>Dequantizes an array of levels with the step size.</summary>
        public static double[] Dequantize(double[] quantized, double stepSize)
        {
            if (quantized == null)
            {
                throw new ArgumentNullException(nameof(quantized), "Quantized values must not be null.");
            }

            ValidateStep(stepSize);
            double[] result = new double[quantized.Length];
            for (int index = 0; index < quantized.Length; index++)
            {
                result[index] = quantized[index] * stepSize;
            }

            return result;
        }

        /// <summary>Writes the count, step size and quantized levels.</summary>
        public static void WriteTo(IBitOutputStream output, double[] values, double stepSize)
        {
            int[] quantized = Quantize(values, stepSize);
            IBitOutputStream outStream = LossySupport.RequireOutput(output);
            LossySupport.WriteInt32(outStream, quantized.Length);
            LossySupport.WriteDouble(outStream, stepSize);
            for (int index = 0; index < quantized.Length; index++)
            {
                LossySupport.WriteInt32(outStream, quantized[index]);
            }
        }

        /// <summary>Reads a quantized level sequence and dequantizes it.</summary>
        public static double[] ReadFrom(IBitInputStream input)
        {
            IBitInputStream source = LossySupport.RequireInput(input);
            int count = LossySupport.ReadInt32(source);
            double stepSize = LossySupport.ReadDouble(source);
            if (count < 0 || !(stepSize > 0.0))
            {
                throw new InvalidDataException("Invalid scalar quantizer header.");
            }

            double[] result = new double[count];
            for (int index = 0; index < count; index++)
            {
                result[index] = LossySupport.ReadInt32(source) * stepSize;
            }

            return result;
        }
    }
}
