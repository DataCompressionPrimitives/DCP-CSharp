using System;

namespace Dcp.Graphics
{
    /// <summary>Octahedral unit-normal mapping with configurable per-component quantization.</summary>
    public static class OctahedralNormal
    {
        /// <summary>Minimum bits per octahedral component.</summary>
        public const int MinimumBits = 2;

        /// <summary>Maximum bits per octahedral component.</summary>
        public const int MaximumBits = 15;

        /// <summary>Default bits per octahedral component.</summary>
        public const int DefaultBits = 10;

        private static double Sign(double value)
        {
            return value >= 0.0 ? 1.0 : -1.0;
        }

        private static int PackCoordinates(double octX, double octY, int bits)
        {
            int mask = (1 << bits) - 1;
            double scaledX = GraphicsSupport.ToFloat32(octX + 1.0);
            scaledX = GraphicsSupport.ToFloat32(scaledX * 0.5);
            scaledX = GraphicsSupport.ToFloat32(scaledX * mask);
            double scaledY = GraphicsSupport.ToFloat32(octY + 1.0);
            scaledY = GraphicsSupport.ToFloat32(scaledY * 0.5);
            scaledY = GraphicsSupport.ToFloat32(scaledY * mask);
            double roundedX = GraphicsSupport.JavaRound(scaledX);
            double roundedY = GraphicsSupport.JavaRound(scaledY);
            int qx = (int)Math.Max(0.0, Math.Min(mask, roundedX));
            int qy = (int)Math.Max(0.0, Math.Min(mask, roundedY));
            return qx | (qy << bits);
        }

        /// <summary>Packs a unit normal into octahedral coordinates stored in the low 2 * bits bits.</summary>
        public static int Pack(double x, double y, double z, int bits)
        {
            ValidateBits(bits);
            double fx = GraphicsSupport.ToFloat32(x);
            double fy = GraphicsSupport.ToFloat32(y);
            double fz = GraphicsSupport.ToFloat32(z);
            if (!GraphicsSupport.IsFiniteNumber(fx)
                || !GraphicsSupport.IsFiniteNumber(fy)
                || !GraphicsSupport.IsFiniteNumber(fz))
            {
                throw new ArgumentException("Normal components must be finite.");
            }

            double length = GraphicsSupport.ToFloat32(Math.Abs(fx) + Math.Abs(fy));
            length = GraphicsSupport.ToFloat32(length + Math.Abs(fz));
            if (length == 0.0)
            {
                return PackCoordinates(0.0, 0.0, bits);
            }

            double octX = GraphicsSupport.ToFloat32(fx / length);
            double octY = GraphicsSupport.ToFloat32(fy / length);
            if (fz < 0.0)
            {
                double oldX = octX;
                octX = GraphicsSupport.ToFloat32(
                    GraphicsSupport.ToFloat32(1.0 - Math.Abs(octY)) * Sign(oldX));
                octY = GraphicsSupport.ToFloat32(
                    GraphicsSupport.ToFloat32(1.0 - Math.Abs(oldX)) * Sign(octY));
            }

            return PackCoordinates(octX, octY, bits);
        }

        /// <summary>Unpacks octahedral coordinates into a normalized unit normal.</summary>
        public static double[] Unpack(int packed, int bits)
        {
            ValidateBits(bits);
            int mask = (1 << bits) - 1;
            uint bitsValue = unchecked((uint)packed);
            int qx = (int)(bitsValue & (uint)mask);
            int qy = (int)((bitsValue >> bits) & (uint)mask);
            double x = GraphicsSupport.ToFloat32(
                GraphicsSupport.ToFloat32(
                    GraphicsSupport.ToFloat32((double)qx / mask) * 2.0) - 1.0);
            double y = GraphicsSupport.ToFloat32(
                GraphicsSupport.ToFloat32(
                    GraphicsSupport.ToFloat32((double)qy / mask) * 2.0) - 1.0);
            double z = GraphicsSupport.ToFloat32(
                GraphicsSupport.ToFloat32(1.0 - Math.Abs(x)) - Math.Abs(y));
            if (z < 0.0)
            {
                double oldX = x;
                x = GraphicsSupport.ToFloat32(
                    GraphicsSupport.ToFloat32(1.0 - Math.Abs(y)) * Sign(oldX));
                y = GraphicsSupport.ToFloat32(
                    GraphicsSupport.ToFloat32(1.0 - Math.Abs(oldX)) * Sign(y));
            }

            double length = GraphicsSupport.ToFloat32(Math.Sqrt((x * x) + (y * y) + (z * z)));
            if (length == 0.0)
            {
                return new double[] { 0.0, 0.0, 1.0 };
            }

            return new double[]
            {
                GraphicsSupport.ToFloat32(x / length),
                GraphicsSupport.ToFloat32(y / length),
                GraphicsSupport.ToFloat32(z / length)
            };
        }

        private static void ValidateBits(int bits)
        {
            if (bits < MinimumBits || bits > MaximumBits)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(bits),
                    "Octahedral bits must be in range " + MinimumBits + "-" + MaximumBits + ": " + bits);
            }
        }
    }
}
