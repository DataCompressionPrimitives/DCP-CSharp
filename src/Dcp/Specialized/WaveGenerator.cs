using System;

namespace Dcp.Specialized
{
    /// <summary>Generates common periodic waveforms as double samples.</summary>
    public static class WaveGenerator
    {
        /// <summary>Generates a sine wave amplitude * sin(2*pi*f*n/fs).</summary>
        public static double[] GenerateSine(int samples, double frequency, double sampleRate, double amplitude)
        {
            Validate(samples, frequency, sampleRate);
            double[] result = new double[samples];
            for (int index = 0; index < samples; index++)
            {
                result[index] = amplitude * Math.Sin(2.0 * Math.PI * frequency * index / sampleRate);
            }

            return result;
        }

        /// <summary>Generates a bipolar square wave with a 50 percent duty cycle.</summary>
        public static double[] GenerateSquare(int samples, double frequency, double sampleRate, double amplitude)
        {
            Validate(samples, frequency, sampleRate);
            double[] result = new double[samples];
            for (int index = 0; index < samples; index++)
            {
                double cycles = frequency * index / sampleRate;
                double phase = cycles - Math.Floor(cycles);
                result[index] = phase < 0.5 ? amplitude : -amplitude;
            }

            return result;
        }

        /// <summary>Generates a bipolar triangle wave with a range of -amplitude to amplitude.</summary>
        public static double[] GenerateTriangle(int samples, double frequency, double sampleRate, double amplitude)
        {
            Validate(samples, frequency, sampleRate);
            double[] result = new double[samples];
            for (int index = 0; index < samples; index++)
            {
                double phase = (frequency * index / sampleRate) % 1.0;
                if (phase < 0.0)
                {
                    phase += 1.0;
                }

                result[index] = amplitude * (phase < 0.5 ? (4.0 * phase) - 1.0 : 3.0 - (4.0 * phase));
            }

            return result;
        }

        private static void Validate(int samples, double frequency, double sampleRate)
        {
            if (samples < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(samples), "Samples cannot be negative: " + samples);
            }

            if (!(sampleRate > 0.0) || double.IsNaN(sampleRate) || double.IsInfinity(sampleRate))
            {
                throw new ArgumentOutOfRangeException(nameof(sampleRate), "Sample rate must be positive and finite.");
            }

            if (double.IsNaN(frequency) || double.IsInfinity(frequency))
            {
                throw new ArgumentOutOfRangeException(nameof(frequency), "Frequency must be finite.");
            }
        }
    }
}
