using System;
using Dcp.IO;

namespace Dcp.Lossy
{
    /// <summary>Differential transformer: stores successive differences and reconstructs by integration.</summary>
    public static class DifferentialTransformer
    {
        /// <summary>Computes first differences from an initial value of zero.</summary>
        public static double[] Transform(double[] values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values), "Values must not be null.");
            }

            double[] deltas = new double[values.Length];
            double previous = 0.0;
            for (int index = 0; index < values.Length; index++)
            {
                deltas[index] = values[index] - previous;
                previous = values[index];
            }

            return deltas;
        }

        /// <summary>Reconstructs values from successive differences.</summary>
        public static double[] Inverse(double[] deltas)
        {
            if (deltas == null)
            {
                throw new ArgumentNullException(nameof(deltas), "Deltas must not be null.");
            }

            double[] values = new double[deltas.Length];
            double running = 0.0;
            for (int index = 0; index < deltas.Length; index++)
            {
                running += deltas[index];
                values[index] = running;
            }

            return values;
        }

        /// <summary>Writes the framed difference sequence.</summary>
        public static void WriteTo(IBitOutputStream output, double[] values)
        {
            double[] deltas = Transform(values);
            IBitOutputStream outStream = LossySupport.RequireOutput(output);
            LossySupport.WriteDoubles(outStream, deltas);
        }

        /// <summary>Reads a framed difference sequence and integrates it.</summary>
        public static double[] ReadFrom(IBitInputStream input)
        {
            return Inverse(LossySupport.ReadDoubles(LossySupport.RequireInput(input)));
        }
    }
}
