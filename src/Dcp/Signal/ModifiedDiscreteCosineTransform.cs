using System;

namespace Dcp.Signal
{
    /// <summary>Modified Discrete Cosine Transform (MDCT) and inverse MDCT for lapped audio blocks.</summary>
    public static class ModifiedDiscreteCosineTransform
    {
        /// <summary>Fast MDCT using a 4N-point FFT when N is a power of two.</summary>
        public static double[] ForwardFast(double[] frame)
        {
            ValidateFrame(frame);
            int coefficients = frame.Length / 2;
            if ((coefficients & (coefficients - 1)) != 0)
            {
                return Forward(frame);
            }

            int transformLength = 4 * coefficients;
            double[] real = new double[transformLength];
            double[] imaginary = new double[transformLength];
            for (int index = 0; index < frame.Length; index++)
            {
                real[index] = frame[index];
            }

            FastFourierTransform.Forward(real, imaginary);
            double[] spectrum = new double[coefficients];
            for (int k = 0; k < coefficients; k++)
            {
                int bin = (2 * k) + 1;
                double phase = Math.PI * (coefficients + 1) * bin / (4.0 * coefficients);
                spectrum[k] = (real[bin] * Math.Cos(phase)) + (imaginary[bin] * Math.Sin(phase));
            }

            return spectrum;
        }

        /// <summary>Fast inverse MDCT using a 4N-point FFT when N is a power of two.</summary>
        public static double[] InverseFast(double[] spectrum)
        {
            ValidateSpectrum(spectrum);
            int coefficients = spectrum.Length;
            if ((coefficients & (coefficients - 1)) != 0)
            {
                return Inverse(spectrum);
            }

            int transformLength = 4 * coefficients;
            double[] real = new double[transformLength];
            double[] imaginary = new double[transformLength];
            for (int k = 0; k < coefficients; k++)
            {
                int bin = (2 * k) + 1;
                double phase = Math.PI * (coefficients + 1) * bin / (4.0 * coefficients);
                double scaled = 4.0 * spectrum[k];
                double cosine = Math.Cos(phase);
                double sine = Math.Sin(phase);
                real[bin] = scaled * cosine;
                imaginary[bin] = scaled * sine;
                real[transformLength - bin] = scaled * cosine;
                imaginary[transformLength - bin] = -scaled * sine;
            }

            FastFourierTransform.Inverse(real, imaginary);
            double[] frame = new double[2 * coefficients];
            for (int index = 0; index < frame.Length; index++)
            {
                frame[index] = real[index];
            }

            return frame;
        }

        /// <summary>Direct MDCT of a 2N-sample frame producing N spectral coefficients.</summary>
        public static double[] Forward(double[] frame)
        {
            ValidateFrame(frame);
            int coefficients = frame.Length / 2;
            double[] spectrum = new double[coefficients];
            double scale = Math.PI / coefficients;
            for (int k = 0; k < coefficients; k++)
            {
                double sum = 0.0;
                for (int n = 0; n < frame.Length; n++)
                {
                    sum += frame[n] * Math.Cos(scale * (n + 0.5 + (coefficients / 2.0)) * (k + 0.5));
                }

                spectrum[k] = sum;
            }

            return spectrum;
        }

        /// <summary>Direct inverse MDCT of N spectral coefficients producing a 2N-sample frame.</summary>
        public static double[] Inverse(double[] spectrum)
        {
            ValidateSpectrum(spectrum);
            int coefficients = spectrum.Length;
            double[] frame = new double[2 * coefficients];
            double scale = Math.PI / coefficients;
            double normalization = 2.0 / coefficients;
            for (int n = 0; n < frame.Length; n++)
            {
                double sum = 0.0;
                for (int k = 0; k < coefficients; k++)
                {
                    sum += spectrum[k] * Math.Cos(scale * (n + 0.5 + (coefficients / 2.0)) * (k + 0.5));
                }

                frame[n] = normalization * sum;
            }

            return frame;
        }

        /// <summary>Generates a sine window of the requested positive frame length.</summary>
        public static double[] SineWindow(int frameLength)
        {
            if (frameLength <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(frameLength), "Window length must be positive: " + frameLength);
            }

            double[] window = new double[frameLength];
            for (int index = 0; index < frameLength; index++)
            {
                window[index] = Math.Sin((Math.PI / frameLength) * (index + 0.5));
            }

            return window;
        }

        private static void ValidateFrame(double[] frame)
        {
            if (frame == null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            if ((frame.Length & 1) != 0 || frame.Length == 0)
            {
                throw new ArgumentException("MDCT frame length must be a positive even number.", nameof(frame));
            }
        }

        private static void ValidateSpectrum(double[] spectrum)
        {
            if (spectrum == null)
            {
                throw new ArgumentNullException(nameof(spectrum));
            }

            if (spectrum.Length == 0)
            {
                throw new ArgumentException("MDCT spectrum must not be empty.", nameof(spectrum));
            }
        }
    }
}
