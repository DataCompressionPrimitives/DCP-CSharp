using System;
using System.IO;
using Dcp.IO;

namespace Dcp.Lossy
{
    /// <summary>Quantizes values into fixed-width bands and reconstructs band midpoints.</summary>
    public static class BandingTransformer
    {
        /// <summary>Writes the count, origin, band width and quantized bands to the stream.</summary>
        public static void WriteTo(IBitOutputStream output, double[] values, double bandWidth)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values), "Values must not be null.");
            }

            if (!(bandWidth > 0.0) || !LossySupport.IsFiniteNumber(bandWidth))
            {
                throw new ArgumentOutOfRangeException(nameof(bandWidth), "Band width must be positive and finite.");
            }

            IBitOutputStream outStream = LossySupport.RequireOutput(output);
            double origin = 0.0;
            if (values.Length > 0)
            {
                origin = values[0];
                for (int index = 0; index < values.Length; index++)
                {
                    origin = Math.Min(origin, values[index]);
                }
            }

            LossySupport.WriteInt32(outStream, values.Length);
            LossySupport.WriteDouble(outStream, origin);
            LossySupport.WriteDouble(outStream, bandWidth);
            for (int index = 0; index < values.Length; index++)
            {
                double rounded = LossySupport.JavaRound((values[index] - origin) / bandWidth);
                LossySupport.WriteInt32(outStream, unchecked((int)(long)rounded));
            }
        }

        /// <summary>Reads a banded sequence and reconstructs band midpoints.</summary>
        public static double[] ReadFrom(IBitInputStream input)
        {
            IBitInputStream source = LossySupport.RequireInput(input);
            int count = LossySupport.ReadInt32(source);
            double origin = LossySupport.ReadDouble(source);
            double bandWidth = LossySupport.ReadDouble(source);
            if (count < 0 || !(bandWidth > 0.0))
            {
                throw new InvalidDataException("Invalid banding header.");
            }

            double[] result = new double[count];
            for (int index = 0; index < count; index++)
            {
                int band = LossySupport.ReadInt32(source);
                result[index] = origin + (band + 0.5) * bandWidth;
            }

            return result;
        }
    }
}
