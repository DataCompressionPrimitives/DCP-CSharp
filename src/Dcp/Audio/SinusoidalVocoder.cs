using System;
using System.Collections.Generic;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Audio
{
    /// <summary>A single sinusoidal component of a vocoder frame.</summary>
    public sealed class SinusoidalVocoderSinusoid
    {
        private readonly double amplitudeValue;
        private readonly double frequencyHzValue;
        private readonly double phaseRadiansValue;

        /// <summary>Creates a sinusoid with amplitude, frequency and phase.</summary>
        public SinusoidalVocoderSinusoid(double amplitude, double frequencyHz, double phaseRadians)
        {
            if (!(amplitude >= 0.0) || double.IsNaN(amplitude) || double.IsInfinity(amplitude))
            {
                throw new ArgumentException("Amplitude must be finite and non-negative.", nameof(amplitude));
            }

            if (!(frequencyHz >= 0.0) || double.IsNaN(frequencyHz) || double.IsInfinity(frequencyHz))
            {
                throw new ArgumentException("Frequency must be finite and non-negative.", nameof(frequencyHz));
            }

            if (double.IsNaN(phaseRadians) || double.IsInfinity(phaseRadians))
            {
                throw new ArgumentException("Phase must be finite.", nameof(phaseRadians));
            }

            amplitudeValue = amplitude;
            frequencyHzValue = frequencyHz;
            phaseRadiansValue = phaseRadians;
        }

        /// <summary>Returns the component amplitude in sample units.</summary>
        public double Amplitude()
        {
            return amplitudeValue;
        }

        /// <summary>Returns the component frequency in Hz.</summary>
        public double FrequencyHz()
        {
            return frequencyHzValue;
        }

        /// <summary>Returns the component phase in radians.</summary>
        public double PhaseRadians()
        {
            return phaseRadiansValue;
        }
    }

    /// <summary>Analyzed or decoded sinusoidal vocoder frame.</summary>
    public sealed class SinusoidalVocoderFrame
    {
        private readonly int sampleRateValue;
        private readonly int sampleCountValue;
        private readonly SinusoidalVocoderSinusoid[] sinusoidValues;

        /// <summary>Creates a frame from sample rate, sample count and sinusoids.</summary>
        public SinusoidalVocoderFrame(
            int sampleRate,
            int sampleCount,
            SinusoidalVocoderSinusoid[] sinusoids)
        {
            if (sampleRate < 1 || sampleRate > SinusoidalVocoder.MaximumSampleRate)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(sampleRate),
                    "Sample rate must be in range 1-" + SinusoidalVocoder.MaximumSampleRate + " Hz.");
            }

            if (sampleCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(sampleCount), "Sample count must be positive.");
            }

            if (sinusoids == null || sinusoids.Length > SinusoidalVocoder.MaximumSinusoids)
            {
                throw new ArgumentException(
                    "Sinusoid list must not be null or exceed "
                        + SinusoidalVocoder.MaximumSinusoids
                        + " entries.",
                    nameof(sinusoids));
            }

            SinusoidalVocoderSinusoid[] copy = new SinusoidalVocoderSinusoid[sinusoids.Length];
            for (int index = 0; index < sinusoids.Length; index++)
            {
                SinusoidalVocoderSinusoid sinusoid = sinusoids[index];
                if (sinusoid == null)
                {
                    throw new ArgumentException("Sinusoid entries must not be null.", nameof(sinusoids));
                }

                copy[index] = sinusoid;
            }

            sampleRateValue = sampleRate;
            sampleCountValue = sampleCount;
            sinusoidValues = copy;
        }

        /// <summary>Returns the sample rate in Hz.</summary>
        public int SampleRate()
        {
            return sampleRateValue;
        }

        /// <summary>Returns the frame sample count.</summary>
        public int SampleCount()
        {
            return sampleCountValue;
        }

        /// <summary>Returns a copy of the frame sinusoid list.</summary>
        public SinusoidalVocoderSinusoid[] Sinusoids()
        {
            SinusoidalVocoderSinusoid[] copy = new SinusoidalVocoderSinusoid[sinusoidValues.Length];
            Array.Copy(sinusoidValues, copy, sinusoidValues.Length);
            return copy;
        }
    }

    /// <summary>
    /// Sinusoidal vocoder frame analysis, synthesis and compact parameter framing.
    /// Each frame is modeled as a sum of sinusoids; analysis picks spectral peaks from a real DFT,
    /// synthesis regenerates the waveform, and parameters are quantized into a compact bitstream.
    /// </summary>
    public static class SinusoidalVocoder
    {
        /// <summary>Maximum number of sinusoids representable in one frame.</summary>
        public const int MaximumSinusoids = 64;

        /// <summary>Maximum supported sample rate in Hz.</summary>
        public const int MaximumSampleRate = 1000000;

        private const int AmplitudeBits = 16;
        private const int FrequencyBits = 32;
        private const int PhaseBits = 16;
        private const int CountBits = 8;
        private const double AmplitudeQuantizationMax = 65535.0;
        private const double PhaseQuantizationMax = 65535.0;
        private const double DecihertzPerHertz = 10.0;
        private const double FullTurn = 2.0 * Math.PI;

        private static double StableHypot(double first, double second)
        {
            double absFirst = Math.Abs(first);
            double absSecond = Math.Abs(second);
            double maximum = Math.Max(absFirst, absSecond);
            if (maximum == 0.0)
            {
                return 0.0;
            }

            double ratio = Math.Min(absFirst, absSecond) / maximum;
            return maximum * Math.Sqrt(1.0 + (ratio * ratio));
        }

        /// <summary>Analyzes samples into the strongest sinusoidal spectral peaks.</summary>
        public static SinusoidalVocoderFrame Analyze(
            short[] samples,
            int sampleRate,
            int sinusoidCount)
        {
            if (samples == null || samples.Length == 0)
            {
                throw new ArgumentException("Samples must not be null or empty.", nameof(samples));
            }

            if (sampleRate < 1 || sampleRate > MaximumSampleRate)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(sampleRate),
                    "Sample rate must be in range 1-" + MaximumSampleRate + " Hz.");
            }

            int maximumBins = (samples.Length / 2) + 1;
            if (sinusoidCount < 1
                || sinusoidCount > MaximumSinusoids
                || sinusoidCount > maximumBins)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(sinusoidCount),
                    "Invalid sinusoid count for the frame.");
            }

            int length = samples.Length;
            double[] real = new double[maximumBins];
            double[] imaginary = new double[maximumBins];
            for (int bin = 0; bin < maximumBins; bin++)
            {
                double sumReal = 0.0;
                double sumImaginary = 0.0;
                for (int sample = 0; sample < length; sample++)
                {
                    double angle = (-2.0 * Math.PI * bin * sample) / length;
                    double value = samples[sample];
                    sumReal += value * Math.Cos(angle);
                    sumImaginary += value * Math.Sin(angle);
                }

                real[bin] = sumReal;
                imaginary[bin] = sumImaginary;
            }

            double[] magnitude = new double[maximumBins];
            for (int bin = 0; bin < maximumBins; bin++)
            {
                magnitude[bin] = StableHypot(real[bin], imaginary[bin]);
            }

            List<int> peaks = new List<int>();
            for (int bin = 0; bin < maximumBins; bin++)
            {
                double left = bin > 0 ? magnitude[bin - 1] : -1.0;
                double right = bin + 1 < maximumBins ? magnitude[bin + 1] : -1.0;
                if (magnitude[bin] > 0.0 && magnitude[bin] >= left && magnitude[bin] >= right)
                {
                    peaks.Add(bin);
                }
            }

            peaks.Sort(delegate (int first, int second)
            {
                double firstMagnitude = magnitude[first];
                double secondMagnitude = magnitude[second];
                if (firstMagnitude > secondMagnitude)
                {
                    return -1;
                }

                if (firstMagnitude < secondMagnitude)
                {
                    return 1;
                }

                return first - second;
            });

            List<int> selected = new List<int>();
            for (int index = 0; index < peaks.Count; index++)
            {
                if (selected.Count >= sinusoidCount)
                {
                    break;
                }

                int bin = peaks[index];
                bool nearExisting = false;
                for (int existingIndex = 0; existingIndex < selected.Count; existingIndex++)
                {
                    if (Math.Abs(selected[existingIndex] - bin) <= 1)
                    {
                        nearExisting = true;
                        break;
                    }
                }

                if (!nearExisting)
                {
                    selected.Add(bin);
                }
            }

            if (selected.Count < sinusoidCount)
            {
                for (int index = 0; index < peaks.Count; index++)
                {
                    if (selected.Count >= sinusoidCount)
                    {
                        break;
                    }

                    if (selected.IndexOf(peaks[index]) < 0)
                    {
                        selected.Add(peaks[index]);
                    }
                }
            }

            SinusoidalVocoderSinusoid[] sinusoids = new SinusoidalVocoderSinusoid[selected.Count];
            for (int index = 0; index < selected.Count; index++)
            {
                int bin = selected[index];
                double scale = bin == 0 || bin == maximumBins - 1
                    ? 1.0 / length
                    : 2.0 / length;
                double amplitude = magnitude[bin] * scale;
                double frequency = ((double)bin * sampleRate) / length;
                double phase = Math.Atan2(imaginary[bin], real[bin]);
                sinusoids[index] = new SinusoidalVocoderSinusoid(amplitude, frequency, phase);
            }

            return new SinusoidalVocoderFrame(sampleRate, length, sinusoids);
        }

        /// <summary>Synthesizes samples from a frame of sinusoids.</summary>
        public static short[] Synthesize(SinusoidalVocoderFrame frame)
        {
            if (frame == null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            int sampleCount = frame.SampleCount();
            int sampleRate = frame.SampleRate();
            SinusoidalVocoderSinusoid[] sinusoids = frame.Sinusoids();
            short[] samples = new short[sampleCount];
            for (int sample = 0; sample < sampleCount; sample++)
            {
                double value = 0.0;
                for (int index = 0; index < sinusoids.Length; index++)
                {
                    SinusoidalVocoderSinusoid sinusoid = sinusoids[index];
                    double angle =
                        ((2.0 * Math.PI * sinusoid.FrequencyHz() * sample) / sampleRate)
                        + sinusoid.PhaseRadians();
                    value += sinusoid.Amplitude() * Math.Cos(angle);
                }

                double rounded = JavaRound(value);
                double clamped = Math.Max(-32768.0, Math.Min(32767.0, rounded));
                samples[sample] = (short)clamped;
            }

            return samples;
        }

        /// <summary>Writes a frame's quantized parameters to the output stream.</summary>
        public static void EncodeTo(IBitOutputStream output, SinusoidalVocoderFrame frame)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (frame == null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            new UnsignedInteger((ulong)frame.SampleRate(), 32).WriteTo(output);
            new UnsignedInteger((ulong)frame.SampleCount(), 32).WriteTo(output);
            SinusoidalVocoderSinusoid[] sinusoids = frame.Sinusoids();
            new UnsignedInteger((ulong)sinusoids.Length, CountBits).WriteTo(output);
            for (int index = 0; index < sinusoids.Length; index++)
            {
                SinusoidalVocoderSinusoid sinusoid = sinusoids[index];
                long amplitude = (long)JavaRound(
                    Math.Min(AmplitudeQuantizationMax, sinusoid.Amplitude()));
                long frequency = (long)JavaRound(
                    sinusoid.FrequencyHz() * DecihertzPerHertz);
                double wrappedPhase = sinusoid.PhaseRadians()
                    - (2.0 * Math.PI * Math.Floor(
                        (sinusoid.PhaseRadians() + Math.PI) / (2.0 * Math.PI)));
                long phase = ((long)JavaRound(
                    ((wrappedPhase + Math.PI) / FullTurn) * PhaseQuantizationMax)) & 0xffffL;
                new UnsignedInteger((ulong)amplitude, AmplitudeBits).WriteTo(output);
                new UnsignedInteger((ulong)frequency, FrequencyBits).WriteTo(output);
                new UnsignedInteger((ulong)phase, PhaseBits).WriteTo(output);
            }
        }

        /// <summary>Reads quantized frame parameters from the input stream.</summary>
        public static SinusoidalVocoderFrame DecodeFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int sampleRate = (int)new UnsignedInteger(32).ReadFrom(input).Value;
            int sampleCount = (int)new UnsignedInteger(32).ReadFrom(input).Value;
            int count = (int)new UnsignedInteger(CountBits).ReadFrom(input).Value;
            if (count > MaximumSinusoids)
            {
                throw new System.IO.InvalidDataException("Encoded sinusoid count exceeds the maximum.");
            }

            SinusoidalVocoderSinusoid[] sinusoids = new SinusoidalVocoderSinusoid[count];
            for (int index = 0; index < count; index++)
            {
                double amplitude = new UnsignedInteger(AmplitudeBits).ReadFrom(input).Value;
                double frequency = new UnsignedInteger(FrequencyBits).ReadFrom(input).Value / DecihertzPerHertz;
                int phaseValue = (int)new UnsignedInteger(PhaseBits).ReadFrom(input).Value;
                double phase = ((phaseValue * FullTurn) / PhaseQuantizationMax) - Math.PI;
                sinusoids[index] = new SinusoidalVocoderSinusoid(amplitude, frequency, phase);
            }

            return new SinusoidalVocoderFrame(sampleRate, sampleCount, sinusoids);
        }

        private static double JavaRound(double value)
        {
            if (double.IsNaN(value))
            {
                return 0.0;
            }

            if (value >= 4503599627370496.0)
            {
                return value;
            }

            if (value <= -4503599627370496.0)
            {
                return value;
            }

            return Math.Floor(value + 0.5);
        }
    }
}
