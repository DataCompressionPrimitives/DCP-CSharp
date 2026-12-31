using System;

namespace Dcp.Signal
{
    /// <summary>1D Haar, LeGall 5/3 and CDF 9/7 lifting wavelet transforms.</summary>
    public static class DiscreteWaveletTransform
    {
        private const double Cdf97Alpha = -1.586134342059924;
        private const double Cdf97Beta = -0.052980118572961;
        private const double Cdf97Gamma = 0.882911075530934;
        private const double Cdf97Delta = 0.443506852043971;
        private const double Cdf97K = 1.230174104914001;

        /// <summary>Haar forward transform for an even-length floating-point signal.</summary>
        public static double[] HaarForward(double[] input)
        {
            ValidateEven(input);
            int half = input.Length / 2;
            double[] even = new double[half];
            double[] odd = new double[half];
            for (int index = 0; index < half; index++)
            {
                even[index] = input[2 * index];
                odd[index] = input[(2 * index) + 1] - even[index];
                even[index] += 0.5 * odd[index];
            }

            return Pack(even, odd);
        }

        /// <summary>Haar inverse transform reconstructing the original interleaved signal.</summary>
        public static double[] HaarInverse(double[] transformed)
        {
            ValidateEven(transformed);
            int half = transformed.Length / 2;
            double[] even = new double[half];
            double[] odd = new double[half];
            for (int index = 0; index < half; index++)
            {
                even[index] = transformed[index] - (0.5 * transformed[half + index]);
                odd[index] = transformed[half + index] + even[index];
            }

            return Unpack(even, odd);
        }

        /// <summary>Reversible integer Haar forward transform for even-length signals.</summary>
        public static int[] HaarForwardInt(int[] input)
        {
            ValidateEven(input);
            int half = input.Length / 2;
            int[] even = new int[half];
            int[] odd = new int[half];
            unchecked
            {
                for (int index = 0; index < half; index++)
                {
                    even[index] = input[2 * index];
                    odd[index] = input[(2 * index) + 1] - even[index];
                    even[index] = even[index] + (odd[index] >> 1);
                }
            }

            return PackInt(even, odd);
        }

        /// <summary>Reversible integer Haar inverse transform.</summary>
        public static int[] HaarInverseInt(int[] transformed)
        {
            ValidateEven(transformed);
            int half = transformed.Length / 2;
            int[] even = new int[half];
            int[] odd = new int[half];
            unchecked
            {
                for (int index = 0; index < half; index++)
                {
                    even[index] = transformed[index];
                    odd[index] = transformed[half + index];
                }

                for (int index = 0; index < half; index++)
                {
                    even[index] = even[index] - (odd[index] >> 1);
                }

                for (int index = 0; index < half; index++)
                {
                    odd[index] = odd[index] + even[index];
                }
            }

            return UnpackInt(even, odd);
        }

        /// <summary>LeGall 5/3 floating-point lifting forward transform.</summary>
        public static double[] Lift53Forward(double[] input)
        {
            ValidateEven(input);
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

            return Pack(even, odd);
        }

        /// <summary>LeGall 5/3 floating-point lifting inverse transform.</summary>
        public static double[] Lift53Inverse(double[] transformed)
        {
            ValidateEven(transformed);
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

            return Unpack(even, odd);
        }

        /// <summary>Reversible integer LeGall 5/3 lifting forward transform.</summary>
        public static int[] Lift53ForwardInt(int[] input)
        {
            ValidateEven(input);
            int half = input.Length / 2;
            int[] even = new int[half];
            int[] odd = new int[half];
            unchecked
            {
                for (int index = 0; index < half; index++)
                {
                    even[index] = input[2 * index];
                    odd[index] = input[(2 * index) + 1];
                }

                for (int index = 0; index < half; index++)
                {
                    odd[index] = odd[index] - ((even[index] + even[(index + 1) % half]) >> 1);
                }

                for (int index = 0; index < half; index++)
                {
                    even[index] = even[index] + ((odd[(index - 1 + half) % half] + odd[index] + 2) >> 2);
                }
            }

            return PackInt(even, odd);
        }

        /// <summary>Reversible integer LeGall 5/3 lifting inverse transform.</summary>
        public static int[] Lift53InverseInt(int[] transformed)
        {
            ValidateEven(transformed);
            int half = transformed.Length / 2;
            int[] even = new int[half];
            int[] odd = new int[half];
            unchecked
            {
                for (int index = 0; index < half; index++)
                {
                    even[index] = transformed[index];
                    odd[index] = transformed[half + index];
                }

                for (int index = 0; index < half; index++)
                {
                    even[index] = even[index] - ((odd[(index - 1 + half) % half] + odd[index] + 2) >> 2);
                }

                for (int index = 0; index < half; index++)
                {
                    odd[index] = odd[index] + ((even[index] + even[(index + 1) % half]) >> 1);
                }
            }

            return UnpackInt(even, odd);
        }

        /// <summary>CDF 9/7 floating-point lifting forward transform.</summary>
        public static double[] Lift97Forward(double[] input)
        {
            ValidateEven(input);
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
                odd[index] += Cdf97Alpha * (even[index] + even[(index + 1) % half]);
            }

            for (int index = 0; index < half; index++)
            {
                even[index] += Cdf97Beta * (odd[index] + odd[(index - 1 + half) % half]);
            }

            for (int index = 0; index < half; index++)
            {
                odd[index] += Cdf97Gamma * (even[index] + even[(index + 1) % half]);
            }

            for (int index = 0; index < half; index++)
            {
                even[index] += Cdf97Delta * (odd[index] + odd[(index - 1 + half) % half]);
            }

            for (int index = 0; index < half; index++)
            {
                even[index] /= Cdf97K;
                odd[index] *= Cdf97K;
            }

            return Pack(even, odd);
        }

        /// <summary>CDF 9/7 floating-point lifting inverse transform.</summary>
        public static double[] Lift97Inverse(double[] transformed)
        {
            ValidateEven(transformed);
            int half = transformed.Length / 2;
            double[] even = new double[half];
            double[] odd = new double[half];
            for (int index = 0; index < half; index++)
            {
                even[index] = transformed[index] * Cdf97K;
                odd[index] = transformed[half + index] / Cdf97K;
            }

            for (int index = 0; index < half; index++)
            {
                even[index] -= Cdf97Delta * (odd[index] + odd[(index - 1 + half) % half]);
            }

            for (int index = 0; index < half; index++)
            {
                odd[index] -= Cdf97Gamma * (even[index] + even[(index + 1) % half]);
            }

            for (int index = 0; index < half; index++)
            {
                even[index] -= Cdf97Beta * (odd[index] + odd[(index - 1 + half) % half]);
            }

            for (int index = 0; index < half; index++)
            {
                odd[index] -= Cdf97Alpha * (even[index] + even[(index + 1) % half]);
            }

            return Unpack(even, odd);
        }

        private static double[] Pack(double[] even, double[] odd)
        {
            double[] result = new double[even.Length + odd.Length];
            for (int index = 0; index < even.Length; index++)
            {
                result[index] = even[index];
            }

            for (int index = 0; index < odd.Length; index++)
            {
                result[even.Length + index] = odd[index];
            }

            return result;
        }

        private static double[] Unpack(double[] even, double[] odd)
        {
            double[] result = new double[even.Length + odd.Length];
            for (int index = 0; index < even.Length; index++)
            {
                result[2 * index] = even[index];
                result[(2 * index) + 1] = odd[index];
            }

            return result;
        }

        private static int[] PackInt(int[] even, int[] odd)
        {
            int[] result = new int[even.Length + odd.Length];
            for (int index = 0; index < even.Length; index++)
            {
                result[index] = even[index];
            }

            for (int index = 0; index < odd.Length; index++)
            {
                result[even.Length + index] = odd[index];
            }

            return result;
        }

        private static int[] UnpackInt(int[] even, int[] odd)
        {
            int[] result = new int[even.Length + odd.Length];
            for (int index = 0; index < even.Length; index++)
            {
                result[2 * index] = even[index];
                result[(2 * index) + 1] = odd[index];
            }

            return result;
        }

        private static void ValidateEven(double[] input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if ((input.Length & 1) != 0)
            {
                throw new ArgumentException("Wavelet transform length must be even: " + input.Length, nameof(input));
            }
        }

        private static void ValidateEven(int[] input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if ((input.Length & 1) != 0)
            {
                throw new ArgumentException("Wavelet transform length must be even: " + input.Length, nameof(input));
            }
        }
    }
}
