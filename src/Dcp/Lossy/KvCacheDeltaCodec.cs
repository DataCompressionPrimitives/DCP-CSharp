using System;

namespace Dcp.Lossy
{
    /// <summary>Immutable KV-cache delta coding configuration.</summary>
    public sealed class KvCacheDeltaHint
    {
        private readonly int channelsValue;
        private readonly int outlierLimitValue;

        /// <summary>Creates a KV-cache delta hint after validating channel and outlier limits.</summary>
        public KvCacheDeltaHint(int channels, int outlierLimit)
        {
            if (channels <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(channels), "Channels must be positive: " + channels);
            }

            if (outlierLimit < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(outlierLimit), "Outlier limit must be non-negative: " + outlierLimit);
            }

            channelsValue = channels;
            outlierLimitValue = outlierLimit;
        }

        /// <summary>Returns the channel count.</summary>
        public int Channels()
        {
            return channelsValue;
        }

        /// <summary>Returns the per-position outlier limit.</summary>
        public int OutlierLimit()
        {
            return outlierLimitValue;
        }
    }

    /// <summary>Immutable delta-coded KV-cache result.</summary>
    public sealed class KvCacheDeltaResult
    {
        private readonly int sequenceLengthValue;
        private readonly int channelsValue;
        private readonly int outlierLimitValue;
        private readonly double[] channelScalesValue;
        private readonly int[] codesValue;
        private readonly int[] outlierCountsValue;
        private readonly int[] outlierIndicesValue;
        private readonly double[] outlierValuesValue;

        /// <summary>Creates an immutable KV-cache delta result.</summary>
        public KvCacheDeltaResult(
            int sequenceLength,
            int channels,
            int outlierLimit,
            double[] channelScales,
            int[] codes,
            int[] outlierCounts,
            int[] outlierIndices,
            double[] outlierValues)
        {
            sequenceLengthValue = sequenceLength;
            channelsValue = channels;
            outlierLimitValue = outlierLimit;
            channelScalesValue = LossySupport.CopyNumbers(channelScales);
            codesValue = LossySupport.CopyIntNumbers(codes);
            outlierCountsValue = LossySupport.CopyIntNumbers(outlierCounts);
            outlierIndicesValue = LossySupport.CopyIntNumbers(outlierIndices);
            outlierValuesValue = LossySupport.CopyNumbers(outlierValues);
        }

        /// <summary>Returns the sequence length.</summary>
        public int SequenceLength()
        {
            return sequenceLengthValue;
        }

        /// <summary>Returns the channel count.</summary>
        public int Channels()
        {
            return channelsValue;
        }

        /// <summary>Returns the outlier limit.</summary>
        public int OutlierLimit()
        {
            return outlierLimitValue;
        }

        /// <summary>Returns a defensive copy of per-channel scales.</summary>
        public double[] ChannelScales()
        {
            return LossySupport.CopyNumbers(channelScalesValue);
        }

        /// <summary>Returns a defensive copy of quantized delta codes.</summary>
        public int[] Codes()
        {
            return LossySupport.CopyIntNumbers(codesValue);
        }

        /// <summary>Returns a defensive copy of per-position outlier counts.</summary>
        public int[] OutlierCounts()
        {
            return LossySupport.CopyIntNumbers(outlierCountsValue);
        }

        /// <summary>Returns a defensive copy of outlier flat indices.</summary>
        public int[] OutlierIndices()
        {
            return LossySupport.CopyIntNumbers(outlierIndicesValue);
        }

        /// <summary>Returns a defensive copy of exact outlier values.</summary>
        public double[] OutlierValues()
        {
            return LossySupport.CopyNumbers(outlierValuesValue);
        }
    }

    /// <summary>Sequence-axis KV-cache delta coding with per-channel int4 quantization and outlier escapes.</summary>
    public static class KvCacheDeltaCodec
    {
        private const int MaximumQuantized = 7;

        /// <summary>Encodes a flattened sequence of token channels into deltas, codes and outlier lanes.</summary>
        public static KvCacheDeltaResult Encode(double[] values, KvCacheDeltaHint hint)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values), "Values must not be null.");
            }

            if (hint == null)
            {
                throw new ArgumentNullException(nameof(hint), "Hint must not be null.");
            }

            int channels = hint.Channels();
            if (values.Length % channels != 0)
            {
                throw new ArgumentException("Value count must be a multiple of channels.", nameof(values));
            }

            int sequenceLength = values.Length / channels;
            int outlierLimit = hint.OutlierLimit();
            double[] source = LossySupport.CopyFloats(values);
            double[] deltas = new double[source.Length];
            for (int token = 0; token < sequenceLength; token++)
            {
                for (int channel = 0; channel < channels; channel++)
                {
                    int index = (token * channels) + channel;
                    double previous = token == 0 ? 0.0 : source[index - channels];
                    deltas[index] = LossySupport.NormalizeFloat(source[index] - previous);
                }
            }

            int[] outlierCounts = new int[sequenceLength];
            int outlierSlots = sequenceLength * outlierLimit;
            int[] outlierIndices = new int[outlierSlots];
            double[] outlierValues = new double[outlierSlots];
            bool[] isOutlier = new bool[source.Length];
            for (int token = 0; token < sequenceLength; token++)
            {
                int baseIndex = token * channels;
                int found = 0;
                int selectionLimit = Math.Min(outlierLimit, channels);
                for (int selected = 0; selected < selectionLimit; selected++)
                {
                    int best = -1;
                    double bestAbs = 0.0;
                    for (int channel = 0; channel < channels; channel++)
                    {
                        int index = baseIndex + channel;
                        if (isOutlier[index])
                        {
                            continue;
                        }

                        double magnitude = Math.Abs(deltas[index]);
                        if (magnitude > bestAbs)
                        {
                            bestAbs = magnitude;
                            best = index;
                        }
                    }

                    if (best < 0 || bestAbs == 0.0)
                    {
                        break;
                    }

                    isOutlier[best] = true;
                    int slot = (token * outlierLimit) + found;
                    outlierIndices[slot] = best;
                    outlierValues[slot] = source[best];
                    found++;
                }

                outlierCounts[token] = found;
            }

            double[] scales = new double[channels];
            for (int channel = 0; channel < channels; channel++)
            {
                double maximum = 0.0;
                for (int token = 0; token < sequenceLength; token++)
                {
                    int index = (token * channels) + channel;
                    if (!isOutlier[index])
                    {
                        maximum = Math.Max(maximum, Math.Abs(deltas[index]));
                    }
                }

                scales[channel] = LossySupport.NormalizeFloat(maximum / MaximumQuantized);
            }

            int[] codes = new int[source.Length];
            for (int token = 0; token < sequenceLength; token++)
            {
                for (int channel = 0; channel < channels; channel++)
                {
                    int index = (token * channels) + channel;
                    if (isOutlier[index])
                    {
                        continue;
                    }

                    double scale = scales[channel];
                    if (scale == 0.0)
                    {
                        continue;
                    }

                    double ratio = LossySupport.NormalizeFloat(deltas[index] / scale);
                    double quantized = Math.Max(
                        -MaximumQuantized,
                        Math.Min(MaximumQuantized, LossySupport.JavaRound(ratio)));
                    codes[index] = (int)quantized;
                }
            }

            return new KvCacheDeltaResult(
                sequenceLength,
                channels,
                outlierLimit,
                scales,
                codes,
                outlierCounts,
                outlierIndices,
                outlierValues);
        }

        /// <summary>Decodes a delta-coded result back into flattened float values.</summary>
        public static double[] Decode(KvCacheDeltaResult result)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result), "Result must not be null.");
            }

            int channels = result.Channels();
            int sequenceLength = result.SequenceLength();
            int outlierLimit = result.OutlierLimit();
            int[] codes = result.Codes();
            double[] scales = result.ChannelScales();
            int[] outlierCounts = result.OutlierCounts();
            int[] outlierIndices = result.OutlierIndices();
            double[] outlierValues = result.OutlierValues();
            double[] restored = new double[sequenceLength * channels];
            for (int token = 0; token < sequenceLength; token++)
            {
                for (int channel = 0; channel < channels; channel++)
                {
                    int index = (token * channels) + channel;
                    double delta = LossySupport.NormalizeFloat(codes[index] * scales[channel]);
                    double previous = token == 0 ? 0.0 : restored[index - channels];
                    restored[index] = LossySupport.NormalizeFloat(previous + delta);
                }

                for (int entry = 0; entry < outlierCounts[token]; entry++)
                {
                    int slot = (token * outlierLimit) + entry;
                    restored[outlierIndices[slot]] = outlierValues[slot];
                }
            }

            return restored;
        }
    }
}
