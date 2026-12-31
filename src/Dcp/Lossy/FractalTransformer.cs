using System;
using System.IO;
using Dcp.IO;

namespace Dcp.Lossy
{
    /// <summary>Self-similar decimation transformer: stores a coarse sample and interpolates the signal.</summary>
    public static class FractalTransformer
    {
        /// <summary>Writes the length, stride and decimated coarse samples.</summary>
        public static void WriteTo(IBitOutputStream output, double[] values, int stride)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values), "Values must not be null.");
            }

            if (stride < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(stride), "Stride must be >= 1: " + stride);
            }

            IBitOutputStream outStream = LossySupport.RequireOutput(output);
            int coarseLength = values.Length == 0
                ? 0
                : ((values.Length - 1) / stride) + 1;
            double[] coarse = new double[coarseLength];
            for (int index = 0; index < coarseLength; index++)
            {
                coarse[index] = values[index * stride];
            }

            LossySupport.WriteInt32(outStream, values.Length);
            LossySupport.WriteInt32(outStream, stride);
            LossySupport.WriteDoubles(outStream, coarse);
        }

        /// <summary>Reads a decimated signal and linearly interpolates the missing samples.</summary>
        public static double[] ReadFrom(IBitInputStream input)
        {
            IBitInputStream source = LossySupport.RequireInput(input);
            int length = LossySupport.ReadInt32(source);
            int stride = LossySupport.ReadInt32(source);
            double[] coarse = LossySupport.ReadDoubles(source);
            if (length < 0 || stride < 1)
            {
                throw new InvalidDataException("Invalid fractal transform header.");
            }

            double[] result = new double[length];
            for (int index = 0; index < length; index++)
            {
                int coarseIndex = index / stride;
                if (coarseIndex >= coarse.Length)
                {
                    throw new InvalidDataException("Fractal coarse index out of range.");
                }

                if (coarseIndex + 1 >= coarse.Length)
                {
                    result[index] = coarse[coarseIndex];
                }
                else
                {
                    double fraction = (double)(index % stride) / stride;
                    result[index] = coarse[coarseIndex]
                        + (fraction * (coarse[coarseIndex + 1] - coarse[coarseIndex]));
                }
            }

            return result;
        }
    }
}
