using System;

namespace Dcp.Lossy
{
    /// <summary>Matryoshka ordered-prefix vector quantization honoring ProgressiveHint quality layers.</summary>
    public static class MatryoshkaVectorQuantizer
    {
        /// <summary>Quantizes nested vector prefixes in INT4 and returns dequantized allowed layers.</summary>
        public static double[][] Quantize(double[] vector, int[] prefixDimensions, ProgressiveHint hint)
        {
            if (vector == null)
            {
                throw new ArgumentNullException(nameof(vector), "Vector must not be null.");
            }

            if (prefixDimensions == null || prefixDimensions.Length == 0)
            {
                throw new ArgumentException("Prefix dimensions must not be null or empty.", nameof(prefixDimensions));
            }

            if (hint == null)
            {
                throw new ArgumentNullException(nameof(hint), "Progressive hint must not be null.");
            }

            int previous = 0;
            int allowedLayers = 0;
            for (int layer = 0; layer < prefixDimensions.Length; layer++)
            {
                int dimension = prefixDimensions[layer];
                if (dimension <= previous || dimension > vector.Length)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(prefixDimensions),
                        "Invalid prefix dimension at layer " + layer + ": " + dimension);
                }

                previous = dimension;
                if (hint.AllowsQualityLayer(layer))
                {
                    allowedLayers++;
                }
            }

            double[][] result = new double[allowedLayers][];
            for (int layer = 0; layer < allowedLayers; layer++)
            {
                int dimension = prefixDimensions[layer];
                double[] prefix = new double[dimension];
                for (int index = 0; index < dimension; index++)
                {
                    prefix[index] = LossySupport.NormalizeFloat(vector[index]);
                }

                GroupWiseQuantized quantized = GroupWiseQuantizer.Quantize(
                    prefix,
                    Math.Min(dimension, 64),
                    GroupWiseQuantizerFormat.INT4,
                    0);
                result[layer] = GroupWiseQuantizer.Dequantize(quantized);
            }

            return result;
        }
    }
}
