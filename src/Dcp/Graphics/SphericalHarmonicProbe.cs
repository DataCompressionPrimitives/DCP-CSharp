using System;

namespace Dcp.Graphics
{
    /// <summary>Order-2 real spherical-harmonic lightmap probe with 9 immutable coefficients.</summary>
    public sealed class SphericalHarmonicProbe
    {
        /// <summary>Number of real SH coefficients.</summary>
        public const int CoefficientCount = 9;

        private readonly double[] coefficientValues;

        /// <summary>Creates a probe from nine finite spherical-harmonic coefficients.</summary>
        public SphericalHarmonicProbe(double[] coefficients)
        {
            if (coefficients == null || coefficients.Length != CoefficientCount)
            {
                throw new ArgumentException("Spherical-harmonic probe requires 9 coefficients.", nameof(coefficients));
            }

            double[] values = new double[CoefficientCount];
            for (int index = 0; index < CoefficientCount; index++)
            {
                double value = GraphicsSupport.ToFloat32(coefficients[index]);
                if (!GraphicsSupport.IsFiniteNumber(value))
                {
                    throw new ArgumentException("Probe coefficients must be finite.", nameof(coefficients));
                }

                values[index] = value;
            }

            coefficientValues = values;
        }

        /// <summary>Returns a copy of the nine coefficients.</summary>
        public double[] Coefficients()
        {
            double[] copy = new double[coefficientValues.Length];
            Array.Copy(coefficientValues, copy, coefficientValues.Length);
            return copy;
        }

        /// <summary>Evaluates irradiance along a direction normalized internally.</summary>
        public double Evaluate(double x, double y, double z)
        {
            double fx = GraphicsSupport.ToFloat32(x);
            double fy = GraphicsSupport.ToFloat32(y);
            double fz = GraphicsSupport.ToFloat32(z);
            if (!GraphicsSupport.IsFiniteNumber(fx)
                || !GraphicsSupport.IsFiniteNumber(fy)
                || !GraphicsSupport.IsFiniteNumber(fz))
            {
                throw new ArgumentException("Probe direction must be finite.");
            }

            double length = Math.Sqrt((fx * fx) + (fy * fy) + (fz * fz));
            if (length == 0.0)
            {
                throw new ArgumentException("Probe direction must be non-zero.");
            }

            double nx = fx / length;
            double ny = fy / length;
            double nz = fz / length;
            double[] coefficients = coefficientValues;
            double value = coefficients[0] * 0.28209479177387814;
            value += coefficients[1] * 0.4886025119029199 * ny;
            value += coefficients[2] * 0.4886025119029199 * nz;
            value += coefficients[3] * 0.4886025119029199 * nx;
            value += coefficients[4] * 1.0925484305920792 * nx * ny;
            value += coefficients[5] * 1.0925484305920792 * ny * nz;
            value += coefficients[6] * 0.31539156525252005 * ((3.0 * nz * nz) - 1.0);
            value += coefficients[7] * 1.0925484305920792 * nx * nz;
            value += coefficients[8] * 0.5462742152960396 * ((nx * nx) - (ny * ny));
            return value;
        }
    }
}
