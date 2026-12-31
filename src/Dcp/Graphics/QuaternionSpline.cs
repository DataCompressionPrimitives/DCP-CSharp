using System;

namespace Dcp.Graphics
{
    /// <summary>Unit-quaternion spherical linear interpolation for rotation splines.</summary>
    public static class QuaternionSpline
    {
        private const int Components = 4;
        private const double LinearBlendThreshold = 0.9995;

        private static double[] ReadQuaternion(double[] quaternion)
        {
            if (quaternion == null || quaternion.Length != Components)
            {
                throw new ArgumentException("Quaternions must be 4-element arrays.", nameof(quaternion));
            }

            double[] result = new double[Components];
            for (int index = 0; index < Components; index++)
            {
                result[index] = GraphicsSupport.ToFloat32(quaternion[index]);
            }

            return result;
        }

        private static double[] Normalize(double[] quaternion)
        {
            double norm = 0.0;
            for (int index = 0; index < Components; index++)
            {
                double component = quaternion[index];
                if (!GraphicsSupport.IsFiniteNumber(component))
                {
                    throw new ArgumentException("Quaternion components must be finite.");
                }

                norm += component * component;
            }

            if (norm == 0.0)
            {
                throw new ArgumentException("Quaternion must have non-zero norm.");
            }

            double length = Math.Sqrt(norm);
            double[] normalized = new double[Components];
            for (int index = 0; index < Components; index++)
            {
                normalized[index] = quaternion[index] / length;
            }

            return normalized;
        }

        private static double[] NormalizeFloat(double[] quaternion)
        {
            double[] normalized = Normalize(quaternion);
            double[] result = new double[Components];
            for (int index = 0; index < Components; index++)
            {
                result[index] = GraphicsSupport.ToFloat32(normalized[index]);
            }

            return result;
        }

        /// <summary>Interpolates between two unit quaternions with shortest-arc slerp.</summary>
        public static double[] Slerp(double[] start, double[] end, double t)
        {
            double[] startValues = ReadQuaternion(start);
            double[] endValues = ReadQuaternion(end);
            if (!(t >= 0.0) || !(t <= 1.0))
            {
                throw new ArgumentException("Interpolation parameter must be in [0, 1].", nameof(t));
            }

            double[] a = Normalize(startValues);
            double[] b = Normalize(endValues);
            double dot = (a[0] * b[0]) + (a[1] * b[1]) + (a[2] * b[2]) + (a[3] * b[3]);
            double clampedDot = Math.Max(-1.0, Math.Min(1.0, dot));
            double[] adjusted = clampedDot < 0.0
                ? new double[] { -b[0], -b[1], -b[2], -b[3] }
                : b;
            double adjacency = Math.Abs(clampedDot);
            double[] result = new double[Components];
            if (adjacency > LinearBlendThreshold)
            {
                for (int index = 0; index < Components; index++)
                {
                    result[index] = GraphicsSupport.ToFloat32(
                        a[index] + (t * (adjusted[index] - a[index])));
                }

                return NormalizeFloat(result);
            }

            double theta = Math.Acos(clampedDot);
            double sinTheta = Math.Sin(theta);
            double weightA = Math.Sin((1.0 - t) * theta) / sinTheta;
            double weightB = Math.Sin(t * theta) / sinTheta;
            for (int index = 0; index < Components; index++)
            {
                result[index] = GraphicsSupport.ToFloat32(
                    (weightA * a[index]) + (weightB * adjusted[index]));
            }

            return NormalizeFloat(result);
        }
    }
}
