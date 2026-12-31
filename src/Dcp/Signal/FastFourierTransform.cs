using System;

namespace Dcp.Signal
{
    /// <summary>Radix-2 Cooley-Tukey Fast Fourier Transform for power-of-two arrays.</summary>
    public static class FastFourierTransform
    {
        /// <summary>In-place forward FFT using the negative exponent.</summary>
        public static void Forward(double[] real, double[] imaginary)
        {
            Transform(real, imaginary, false);
        }

        /// <summary>In-place inverse FFT using the positive exponent and length normalization.</summary>
        public static void Inverse(double[] real, double[] imaginary)
        {
            Transform(real, imaginary, true);
        }

        private static void Transform(double[] real, double[] imaginary, bool inverse)
        {
            if (real == null)
            {
                throw new ArgumentNullException(nameof(real));
            }

            if (imaginary == null)
            {
                throw new ArgumentNullException(nameof(imaginary));
            }

            if (real.Length != imaginary.Length)
            {
                throw new ArgumentException("Real and imaginary arrays must have the same length.");
            }

            int length = real.Length;
            if (length == 0)
            {
                return;
            }

            if ((length & (length - 1)) != 0)
            {
                throw new ArgumentException("FFT length must be a power of two: " + length, nameof(real));
            }

            int reversed = 0;
            for (int index = 0; index < length; index++)
            {
                if (index < reversed)
                {
                    double tempReal = real[index];
                    real[index] = real[reversed];
                    real[reversed] = tempReal;
                    double tempImaginary = imaginary[index];
                    imaginary[index] = imaginary[reversed];
                    imaginary[reversed] = tempImaginary;
                }

                int bit = length >> 1;
                while (bit > 0 && (reversed & bit) != 0)
                {
                    reversed ^= bit;
                    bit >>= 1;
                }

                reversed ^= bit;
            }

            int halfLength = length / 2;
            double[] cosine = new double[halfLength];
            double[] sine = new double[halfLength];
            double direction = inverse ? 2.0 : -2.0;
            for (int index = 0; index < halfLength; index++)
            {
                double angle = direction * Math.PI * index / length;
                cosine[index] = Math.Cos(angle);
                sine[index] = Math.Sin(angle);
            }

            for (int span = 2; span <= length; span *= 2)
            {
                int half = span / 2;
                int twiddleStep = length / span;
                for (int offset = 0; offset < length; offset += span)
                {
                    for (int butterfly = 0; butterfly < half; butterfly++)
                    {
                        int even = offset + butterfly;
                        int odd = even + half;
                        int tableIndex = butterfly * twiddleStep;
                        double twiddleReal = cosine[tableIndex];
                        double twiddleImaginary = sine[tableIndex];
                        double oddReal = real[odd] * twiddleReal - imaginary[odd] * twiddleImaginary;
                        double oddImaginary = real[odd] * twiddleImaginary + imaginary[odd] * twiddleReal;
                        real[odd] = real[even] - oddReal;
                        imaginary[odd] = imaginary[even] - oddImaginary;
                        real[even] += oddReal;
                        imaginary[even] += oddImaginary;
                    }
                }
            }

            if (inverse)
            {
                for (int index = 0; index < length; index++)
                {
                    real[index] /= length;
                    imaginary[index] /= length;
                }
            }
        }
    }
}
