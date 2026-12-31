using System;
using System.IO;
using Dcp.IO;

namespace Dcp.Lossy
{
    /// <summary>Linear regression transformer fitting y = intercept + slope * x and reconstructing the line.</summary>
    public static class RegressionTransformer
    {
        /// <summary>Fits intercept and slope coefficients by least squares over integer indices.</summary>
        public static double[] FitLinear(double[] values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values), "Values must not be null.");
            }

            int count = values.Length;
            double meanX = (count - 1) / 2.0;
            double meanY = 0.0;
            for (int index = 0; index < count; index++)
            {
                meanY += values[index];
            }

            meanY = count == 0 ? 0.0 : meanY / count;
            double covariance = 0.0;
            double varianceX = 0.0;
            for (int index = 0; index < count; index++)
            {
                double dx = index - meanX;
                covariance += dx * (values[index] - meanY);
                varianceX += dx * dx;
            }

            double slope = varianceX == 0.0 ? 0.0 : covariance / varianceX;
            double intercept = meanY - (slope * meanX);
            return new double[] { intercept, slope };
        }

        /// <summary>Writes the count, intercept and slope.</summary>
        public static void WriteTo(IBitOutputStream output, double[] values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values), "Values must not be null.");
            }

            double[] coefficients = FitLinear(values);
            IBitOutputStream outStream = LossySupport.RequireOutput(output);
            LossySupport.WriteInt32(outStream, values.Length);
            LossySupport.WriteDouble(outStream, coefficients[0]);
            LossySupport.WriteDouble(outStream, coefficients[1]);
        }

        /// <summary>Reads a fitted line and evaluates it at integer indices.</summary>
        public static double[] ReadFrom(IBitInputStream input)
        {
            IBitInputStream source = LossySupport.RequireInput(input);
            int count = LossySupport.ReadInt32(source);
            double intercept = LossySupport.ReadDouble(source);
            double slope = LossySupport.ReadDouble(source);
            if (count < 0)
            {
                throw new InvalidDataException("Invalid regression count.");
            }

            double[] result = new double[count];
            for (int index = 0; index < count; index++)
            {
                result[index] = intercept + (slope * index);
            }

            return result;
        }
    }
}
