using System;

namespace Dcp.Graphics
{
    /// <summary>Smallest-three 10-bit quantized quaternion packing helper.</summary>
    public static class SmallestThreeQuaternion
    {
        /// <summary>Bits used for each stored component.</summary>
        public const int ComponentBits = 10;

        private const int ComponentMask = (1 << ComponentBits) - 1;
        private static readonly double ComponentMax = GraphicsSupport.ToFloat32(1.0 / Math.Sqrt(2.0));
        private static readonly double TwoComponentMax = GraphicsSupport.ToFloat32(2.0 * ComponentMax);

        private static void ValidateFinite(double x, double y, double z, double w)
        {
            if (!GraphicsSupport.IsFiniteNumber(x)
                || !GraphicsSupport.IsFiniteNumber(y)
                || !GraphicsSupport.IsFiniteNumber(z)
                || !GraphicsSupport.IsFiniteNumber(w))
            {
                throw new ArgumentException("Quaternion components must be finite.");
            }
        }

        /// <summary>Packs a quaternion into a 32-bit signed integer value.</summary>
        public static int Pack(double x, double y, double z, double w)
        {
            double fx = GraphicsSupport.ToFloat32(x);
            double fy = GraphicsSupport.ToFloat32(y);
            double fz = GraphicsSupport.ToFloat32(z);
            double fw = GraphicsSupport.ToFloat32(w);
            ValidateFinite(fx, fy, fz, fw);
            double norm = Math.Sqrt((fx * fx) + (fy * fy) + (fz * fz) + (fw * fw));
            if (norm == 0.0)
            {
                throw new ArgumentException("Quaternion must have non-zero norm.");
            }

            double[] components = new double[4];
            components[0] = GraphicsSupport.ToFloat32(fx / norm);
            components[1] = GraphicsSupport.ToFloat32(fy / norm);
            components[2] = GraphicsSupport.ToFloat32(fz / norm);
            components[3] = GraphicsSupport.ToFloat32(fw / norm);
            int largest = 0;
            for (int index = 1; index < 4; index++)
            {
                if (Math.Abs(components[index]) > Math.Abs(components[largest]))
                {
                    largest = index;
                }
            }

            if (components[largest] < 0.0)
            {
                for (int index = 0; index < 4; index++)
                {
                    components[index] = GraphicsSupport.ToFloat32(-components[index]);
                }
            }

            int packed = largest & 3;
            int shift = 2;
            for (int index = 0; index < 4; index++)
            {
                if (index == largest)
                {
                    continue;
                }

                int quantized = Quantize(components[index]);
                packed |= quantized << shift;
                shift += ComponentBits;
            }

            return packed;
        }

        /// <summary>Unpacks a packed quaternion into filtered x, y, z, w components.</summary>
        public static double[] Unpack(int packed)
        {
            int largest = packed & 3;
            double[] components = new double[4];
            double sumSquares = 0.0;
            int shift = 2;
            uint bits = unchecked((uint)packed);
            for (int index = 0; index < 4; index++)
            {
                if (index == largest)
                {
                    continue;
                }

                int quantized = (int)((bits >> shift) & (uint)ComponentMask);
                double value = Dequantize(quantized);
                components[index] = value;
                sumSquares += value * value;
                shift += ComponentBits;
            }

            components[largest] = GraphicsSupport.ToFloat32(
                Math.Sqrt(Math.Max(0.0, 1.0 - sumSquares)));
            return components;
        }

        private static int Quantize(double value)
        {
            double clamped = value;
            if (clamped < -ComponentMax)
            {
                clamped = -ComponentMax;
            }
            else if (clamped > ComponentMax)
            {
                clamped = ComponentMax;
            }

            double shifted = GraphicsSupport.ToFloat32(clamped + ComponentMax);
            double normalized = GraphicsSupport.ToFloat32(shifted / TwoComponentMax);
            double scaled = GraphicsSupport.ToFloat32(normalized * ComponentMask);
            double rounded = GraphicsSupport.JavaRound(scaled);
            if (rounded < 0.0)
            {
                return 0;
            }

            if (rounded > ComponentMask)
            {
                return ComponentMask;
            }

            return (int)rounded;
        }

        private static double Dequantize(int value)
        {
            double normalized = GraphicsSupport.ToFloat32((double)value / ComponentMask);
            double scaled = GraphicsSupport.ToFloat32(normalized * TwoComponentMax);
            return GraphicsSupport.ToFloat32(scaled - ComponentMax);
        }
    }
}
