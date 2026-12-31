using System;
using System.IO;
using Dcp.IO;

namespace Dcp.Lossy
{
    /// <summary>Periodic wave transformer: averages each residue class modulo a period and repeats it.</summary>
    public static class PeriodicWaveTransformer
    {
        /// <summary>Writes the length, period and averaged wave pattern.</summary>
        public static void WriteTo(IBitOutputStream output, double[] values, int period)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values), "Values must not be null.");
            }

            if (period < 1 || period > 65536)
            {
                throw new ArgumentOutOfRangeException(nameof(period), "Period must be 1-65536: " + period);
            }

            IBitOutputStream outStream = LossySupport.RequireOutput(output);
            double[] sums = new double[period];
            int[] counts = new int[period];
            for (int index = 0; index < values.Length; index++)
            {
                int residue = index % period;
                sums[residue] += values[index];
                counts[residue]++;
            }

            double[] pattern = new double[period];
            for (int residue = 0; residue < period; residue++)
            {
                pattern[residue] = counts[residue] == 0 ? 0.0 : sums[residue] / counts[residue];
            }

            LossySupport.WriteInt32(outStream, values.Length);
            LossySupport.WriteInt32(outStream, period);
            LossySupport.WriteDoubles(outStream, pattern);
        }

        /// <summary>Reads a periodic pattern and repeats it to the stored length.</summary>
        public static double[] ReadFrom(IBitInputStream input)
        {
            IBitInputStream source = LossySupport.RequireInput(input);
            int length = LossySupport.ReadInt32(source);
            int period = LossySupport.ReadInt32(source);
            double[] pattern = LossySupport.ReadDoubles(source);
            if (length < 0 || period < 1 || pattern.Length != period)
            {
                throw new InvalidDataException("Invalid periodic wave header.");
            }

            double[] result = new double[length];
            for (int index = 0; index < length; index++)
            {
                result[index] = pattern[index % period];
            }

            return result;
        }
    }
}
