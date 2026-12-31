using System;
using Dcp.IO;

namespace Dcp.Lossy
{
    /// <summary>Projects points onto a selected subset of dimensions and serializes the sampled matrix.</summary>
    public static class DimensionalSampler
    {
        /// <summary>Samples the requested column indices from each row.</summary>
        public static double[][] Sample(double[][] points, int[] dimensions)
        {
            if (points == null || dimensions == null)
            {
                throw new ArgumentNullException(points == null ? nameof(points) : nameof(dimensions), "Points and dimensions must not be null.");
            }

            double[][] result = new double[points.Length][];
            for (int row = 0; row < points.Length; row++)
            {
                double[] point = points[row];
                if (point == null)
                {
                    throw new ArgumentException("Point row is null.", nameof(points));
                }

                double[] sampledRow = new double[dimensions.Length];
                for (int column = 0; column < dimensions.Length; column++)
                {
                    int dimension = dimensions[column];
                    if (dimension < 0 || dimension >= point.Length)
                    {
                        throw new ArgumentOutOfRangeException(nameof(dimensions), "Dimension out of range: " + dimension);
                    }

                    sampledRow[column] = point[dimension];
                }

                result[row] = sampledRow;
            }

            return result;
        }

        /// <summary>Writes the sampled matrix header and values.</summary>
        public static void WriteTo(IBitOutputStream output, double[][] points, int[] dimensions)
        {
            double[][] sampled = Sample(points, dimensions);
            IBitOutputStream outStream = LossySupport.RequireOutput(output);
            LossySupport.WriteInt32(outStream, sampled.Length);
            LossySupport.WriteInt32(outStream, dimensions.Length);
            for (int index = 0; index < dimensions.Length; index++)
            {
                LossySupport.WriteInt32(outStream, dimensions[index]);
            }

            for (int row = 0; row < sampled.Length; row++)
            {
                for (int column = 0; column < sampled[row].Length; column++)
                {
                    LossySupport.WriteDouble(outStream, sampled[row][column]);
                }
            }
        }

        /// <summary>Reads a sampled matrix, skipping the stored dimension list.</summary>
        public static double[][] ReadFrom(IBitInputStream input)
        {
            IBitInputStream source = LossySupport.RequireInput(input);
            int rows = LossySupport.ReadInt32(source);
            int columns = LossySupport.ReadInt32(source);
            if (rows < 0 || columns < 0)
            {
                throw new System.IO.InvalidDataException("Invalid sampled matrix dimensions.");
            }

            for (int index = 0; index < columns; index++)
            {
                LossySupport.ReadInt32(source);
            }

            double[][] result = new double[rows][];
            for (int row = 0; row < rows; row++)
            {
                double[] sampledRow = new double[columns];
                for (int column = 0; column < columns; column++)
                {
                    sampledRow[column] = LossySupport.ReadDouble(source);
                }

                result[row] = sampledRow;
            }

            return result;
        }

        /// <summary>Reads only the stored dimension indices from a sampled matrix stream.</summary>
        public static int[] ReadDimensions(IBitInputStream input)
        {
            IBitInputStream source = LossySupport.RequireInput(input);
            LossySupport.ReadInt32(source);
            int columns = LossySupport.ReadInt32(source);
            if (columns < 0)
            {
                throw new System.IO.InvalidDataException("Invalid sampled matrix dimensions.");
            }

            int[] dimensions = new int[columns];
            for (int index = 0; index < columns; index++)
            {
                dimensions[index] = LossySupport.ReadInt32(source);
            }

            return dimensions;
        }

        /// <summary>Flattens a rectangular matrix in row-major order.</summary>
        public static double[] Flatten(double[][] values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            int rows = values.Length;
            int columns = rows == 0 ? 0 : values[0].Length;
            double[] result = new double[rows * columns];
            int offset = 0;
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    result[offset++] = values[row][column];
                }
            }

            return result;
        }
    }
}
