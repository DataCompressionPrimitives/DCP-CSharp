using System;

namespace Dcp.Graphics
{
    /// <summary>Immutable 2D splat attribute atlas with per-channel CDF 5/3 wavelet transforms.</summary>
    public sealed class SplatAttributeAtlas
    {
        private readonly int atlasWidth;
        private readonly int atlasHeight;
        private readonly int atlasChannels;
        private readonly double[][] channelPlanes;

        /// <summary>Creates an atlas from row-major channel planes using defensive copies.</summary>
        public SplatAttributeAtlas(int width, int height, int channels, double[][] planes)
        {
            if (width <= 0 || height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Atlas dimensions must be positive.");
            }

            if (channels <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(channels), "Atlas channel count must be positive.");
            }

            if (planes == null || planes.Length != channels)
            {
                throw new ArgumentException("Atlas plane count must match channels.", nameof(planes));
            }

            int pixels = checked(width * height);
            atlasWidth = width;
            atlasHeight = height;
            atlasChannels = channels;
            channelPlanes = new double[channels][];
            for (int channel = 0; channel < channels; channel++)
            {
                double[] plane = planes[channel];
                if (plane == null || plane.Length != pixels)
                {
                    throw new ArgumentException("Atlas plane has invalid length.", nameof(planes));
                }

                channelPlanes[channel] = GraphicsSupport.CopyFloatArray(plane);
            }
        }

        /// <summary>Builds a 10-channel atlas from splat position, scale, opacity and SH attributes.</summary>
        public static SplatAttributeAtlas FromSplats(GaussianSplatLod.Splat[] splats)
        {
            if (splats == null)
            {
                throw new ArgumentNullException(nameof(splats));
            }

            int width = 1;
            int count = Math.Max(1, splats.Length);
            while (width * width < count)
            {
                width <<= 1;
            }

            int height = Math.Max(1, (splats.Length + width - 1) / width);
            double[][] planes = new double[10][];
            for (int channel = 0; channel < 10; channel++)
            {
                planes[channel] = new double[width * height];
            }

            for (int index = 0; index < splats.Length; index++)
            {
                GaussianSplatLod.Splat splat = splats[index];
                if (splat == null)
                {
                    throw new ArgumentException("Splat must not be null.", nameof(splats));
                }

                double[] position = splat.Position();
                double[] scale = splat.Scale();
                double[] harmonics = splat.SphericalHarmonics();
                for (int axis = 0; axis < 3; axis++)
                {
                    planes[axis][index] = position[axis];
                    planes[3 + axis][index] = scale[axis];
                }

                planes[6][index] = splat.Opacity();
                int harmonicLimit = Math.Min(3, harmonics.Length);
                for (int harmonic = 0; harmonic < harmonicLimit; harmonic++)
                {
                    planes[7 + harmonic][index] = harmonics[harmonic];
                }
            }

            return new SplatAttributeAtlas(width, height, 10, planes);
        }

        /// <summary>Returns the atlas width.</summary>
        public int Width()
        {
            return atlasWidth;
        }

        /// <summary>Returns the atlas height.</summary>
        public int Height()
        {
            return atlasHeight;
        }

        /// <summary>Returns the channel count.</summary>
        public int Channels()
        {
            return atlasChannels;
        }

        /// <summary>Returns a copy of one channel plane.</summary>
        public double[] Plane(int channel)
        {
            if (channel < 0 || channel >= atlasChannels)
            {
                throw new ArgumentOutOfRangeException(nameof(channel), "Atlas channel out of range: " + channel);
            }

            double[] copy = new double[channelPlanes[channel].Length];
            Array.Copy(channelPlanes[channel], copy, copy.Length);
            return copy;
        }

        /// <summary>Applies the CDF 5/3 lifting forward transform to every even-length plane.</summary>
        public SplatAttributeAtlas WaveletForward()
        {
            return Transform(true);
        }

        /// <summary>Applies the inverse CDF 5/3 lifting transform to every even-length plane.</summary>
        public SplatAttributeAtlas WaveletInverse()
        {
            return Transform(false);
        }

        private static double[] Lift53Forward(double[] input)
        {
            int half = input.Length / 2;
            double[] even = new double[half];
            double[] odd = new double[half];
            for (int index = 0; index < half; index++)
            {
                even[index] = input[2 * index];
                odd[index] = input[(2 * index) + 1];
            }

            for (int index = 0; index < half; index++)
            {
                odd[index] -= 0.5 * (even[index] + even[(index + 1) % half]);
            }

            for (int index = 0; index < half; index++)
            {
                even[index] += 0.25 * (odd[(index - 1 + half) % half] + odd[index]);
            }

            double[] result = new double[input.Length];
            for (int index = 0; index < half; index++)
            {
                result[index] = even[index];
            }

            for (int index = 0; index < half; index++)
            {
                result[half + index] = odd[index];
            }

            return result;
        }

        private static double[] Lift53Inverse(double[] transformed)
        {
            int half = transformed.Length / 2;
            double[] even = new double[half];
            double[] odd = new double[half];
            for (int index = 0; index < half; index++)
            {
                even[index] = transformed[index];
                odd[index] = transformed[half + index];
            }

            for (int index = 0; index < half; index++)
            {
                even[index] -= 0.25 * (odd[(index - 1 + half) % half] + odd[index]);
            }

            for (int index = 0; index < half; index++)
            {
                odd[index] += 0.5 * (even[index] + even[(index + 1) % half]);
            }

            double[] result = new double[transformed.Length];
            for (int index = 0; index < half; index++)
            {
                result[2 * index] = even[index];
                result[(2 * index) + 1] = odd[index];
            }

            return result;
        }

        private SplatAttributeAtlas Transform(bool forward)
        {
            double[][] result = new double[atlasChannels][];
            int pixels = atlasWidth * atlasHeight;
            for (int channel = 0; channel < atlasChannels; channel++)
            {
                double[] plane = channelPlanes[channel];
                if ((plane.Length & 1) != 0)
                {
                    double[] copy = new double[plane.Length];
                    Array.Copy(plane, copy, plane.Length);
                    result[channel] = copy;
                    continue;
                }

                double[] transformed = forward ? Lift53Forward(plane) : Lift53Inverse(plane);
                double[] output = new double[pixels];
                for (int index = 0; index < pixels; index++)
                {
                    output[index] = GraphicsSupport.ToFloat32(transformed[index]);
                }

                result[channel] = output;
            }

            return new SplatAttributeAtlas(atlasWidth, atlasHeight, atlasChannels, result);
        }
    }
}
