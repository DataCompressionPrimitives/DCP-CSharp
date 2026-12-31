using System;

namespace Dcp.Graphics
{
    /// <summary>Pose-space deformation matrix blending and point transformation helpers.</summary>
    public static class PoseSpaceDeformation
    {
        private const int MatrixEntries = 16;

        /// <summary>Blends 4x4 pose matrices using normalized non-negative weights.</summary>
        public static double[] BlendMatrices(double[][] matrices, double[] weights)
        {
            if (matrices == null
                || weights == null
                || matrices.Length == 0
                || matrices.Length != weights.Length)
            {
                throw new ArgumentException("Matrices and weights must be non-empty and equal length.");
            }

            double[][] matrixValues = new double[matrices.Length][];
            double[] weightValues = new double[weights.Length];
            double totalWeight = 0.0;
            for (int matrix = 0; matrix < matrices.Length; matrix++)
            {
                double[] row = matrices[matrix];
                if (row == null || row.Length != MatrixEntries)
                {
                    throw new ArgumentException("Pose matrices must contain 16 entries.");
                }

                double weight = GraphicsSupport.ToFloat32(weights[matrix]);
                if (!GraphicsSupport.IsFiniteNumber(weight) || weight < 0.0)
                {
                    throw new ArgumentException("Pose weights must be finite and non-negative.");
                }

                totalWeight = GraphicsSupport.ToFloat32(totalWeight + weight);
                weightValues[matrix] = weight;
                double[] rowValues = new double[MatrixEntries];
                for (int entry = 0; entry < MatrixEntries; entry++)
                {
                    rowValues[entry] = GraphicsSupport.ToFloat32(row[entry]);
                }

                matrixValues[matrix] = rowValues;
            }

            if (totalWeight <= 0.0)
            {
                throw new ArgumentException("Pose weight sum must be positive.");
            }

            double[] blended = new double[MatrixEntries];
            for (int entry = 0; entry < MatrixEntries; entry++)
            {
                double sum = 0.0;
                for (int matrix = 0; matrix < matrices.Length; matrix++)
                {
                    double weight = GraphicsSupport.ToFloat32(weightValues[matrix] / totalWeight);
                    double value = matrixValues[matrix][entry];
                    if (!GraphicsSupport.IsFiniteNumber(value))
                    {
                        throw new ArgumentException("Pose matrix entries must be finite.");
                    }

                    sum = GraphicsSupport.ToFloat32(
                        sum + GraphicsSupport.ToFloat32(value * weight));
                }

                blended[entry] = sum;
            }

            return blended;
        }

        /// <summary>Transforms a point by a 4x4 matrix with perspective division.</summary>
        public static double[] TransformPoint(double[] matrix, double x, double y, double z)
        {
            if (matrix == null || matrix.Length != MatrixEntries)
            {
                throw new ArgumentException("Pose matrix must contain 16 entries.", nameof(matrix));
            }

            double fx = GraphicsSupport.ToFloat32(x);
            double fy = GraphicsSupport.ToFloat32(y);
            double fz = GraphicsSupport.ToFloat32(z);
            double m10 = GraphicsSupport.ToFloat32(matrix[10]);
            double m11 = GraphicsSupport.ToFloat32(matrix[11]);
            double w = GraphicsSupport.ToFloat32(GraphicsSupport.ToFloat32(matrix[12]) * fx);
            w = GraphicsSupport.ToFloat32(w + GraphicsSupport.ToFloat32(GraphicsSupport.ToFloat32(matrix[13]) * fy));
            w = GraphicsSupport.ToFloat32(w + GraphicsSupport.ToFloat32(GraphicsSupport.ToFloat32(matrix[14]) * fz));
            w = GraphicsSupport.ToFloat32(w + GraphicsSupport.ToFloat32(matrix[15]));
            if (w == 0.0)
            {
                throw new ArgumentException("Point transforms to w=0.", nameof(matrix));
            }

            double xValue = GraphicsSupport.ToFloat32(GraphicsSupport.ToFloat32(matrix[0]) * fx);
            xValue = GraphicsSupport.ToFloat32(xValue + GraphicsSupport.ToFloat32(GraphicsSupport.ToFloat32(matrix[1]) * fy));
            xValue = GraphicsSupport.ToFloat32(xValue + GraphicsSupport.ToFloat32(GraphicsSupport.ToFloat32(matrix[2]) * fz));
            xValue = GraphicsSupport.ToFloat32(xValue + GraphicsSupport.ToFloat32(matrix[3]));
            double yValue = GraphicsSupport.ToFloat32(GraphicsSupport.ToFloat32(matrix[4]) * fx);
            yValue = GraphicsSupport.ToFloat32(yValue + GraphicsSupport.ToFloat32(GraphicsSupport.ToFloat32(matrix[5]) * fy));
            yValue = GraphicsSupport.ToFloat32(yValue + GraphicsSupport.ToFloat32(GraphicsSupport.ToFloat32(matrix[6]) * fz));
            yValue = GraphicsSupport.ToFloat32(yValue + GraphicsSupport.ToFloat32(matrix[7]));
            double zValue = GraphicsSupport.ToFloat32(GraphicsSupport.ToFloat32(matrix[8]) * fx);
            zValue = GraphicsSupport.ToFloat32(zValue + GraphicsSupport.ToFloat32(GraphicsSupport.ToFloat32(matrix[9]) * fy));
            zValue = GraphicsSupport.ToFloat32(zValue + GraphicsSupport.ToFloat32(m10 * fz));
            zValue = GraphicsSupport.ToFloat32(zValue + GraphicsSupport.ToFloat32(m11));
            return new double[]
            {
                GraphicsSupport.ToFloat32(xValue / w),
                GraphicsSupport.ToFloat32(yValue / w),
                GraphicsSupport.ToFloat32(zValue / w)
            };
        }

        /// <summary>Returns a new 4x4 identity matrix.</summary>
        public static double[] Identity()
        {
            return new double[]
            {
                1, 0, 0, 0,
                0, 1, 0, 0,
                0, 0, 1, 0,
                0, 0, 0, 1
            };
        }
    }
}
