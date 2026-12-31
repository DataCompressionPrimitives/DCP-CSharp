using System;

namespace Dcp.Lossy
{
    /// <summary>Quantization grid formats for group-wise quantization.</summary>
    public enum GroupWiseQuantizerFormat
    {
        /// <summary>Symmetric 4-bit integer grid.</summary>
        INT4,

        /// <summary>Symmetric 3-bit integer grid.</summary>
        INT3,

        /// <summary>Normal-float 4-bit (NF4) grid.</summary>
        NF4
    }

    /// <summary>Named quantization format constants mirroring the reference Format object.</summary>
    public static class Format
    {
        /// <summary>Symmetric 4-bit integer format.</summary>
        public const GroupWiseQuantizerFormat INT4 = GroupWiseQuantizerFormat.INT4;

        /// <summary>Symmetric 3-bit integer format.</summary>
        public const GroupWiseQuantizerFormat INT3 = GroupWiseQuantizerFormat.INT3;

        /// <summary>Normal-float 4-bit format.</summary>
        public const GroupWiseQuantizerFormat NF4 = GroupWiseQuantizerFormat.NF4;

        /// <summary>Returns the available format values.</summary>
        public static GroupWiseQuantizerFormat[] Values()
        {
            return new GroupWiseQuantizerFormat[]
            {
                GroupWiseQuantizerFormat.INT4,
                GroupWiseQuantizerFormat.INT3,
                GroupWiseQuantizerFormat.NF4
            };
        }
    }

    /// <summary>Immutable group-wise quantized representation with defensive copies.</summary>
    public sealed class GroupWiseQuantized
    {
        private readonly int valueCountValue;
        private readonly int groupSizeValue;
        private readonly GroupWiseQuantizerFormat formatValue;
        private readonly int outlierLimitValue;
        private readonly double[] scalesValue;
        private readonly int[] codesValue;
        private readonly int[] outlierCountsValue;
        private readonly int[] outlierIndicesValue;
        private readonly double[] outlierValuesValue;

        /// <summary>Creates an immutable quantized group result.</summary>
        public GroupWiseQuantized(
            int valueCount,
            int groupSize,
            GroupWiseQuantizerFormat format,
            int outlierLimit,
            double[] scales,
            int[] codes,
            int[] outlierCounts,
            int[] outlierIndices,
            double[] outlierValues)
        {
            valueCountValue = valueCount;
            groupSizeValue = groupSize;
            formatValue = format;
            outlierLimitValue = outlierLimit;
            scalesValue = LossySupport.CopyNumbers(scales);
            codesValue = LossySupport.CopyIntNumbers(codes);
            outlierCountsValue = LossySupport.CopyIntNumbers(outlierCounts);
            outlierIndicesValue = LossySupport.CopyIntNumbers(outlierIndices);
            outlierValuesValue = LossySupport.CopyNumbers(outlierValues);
        }

        /// <summary>Returns the number of quantized values.</summary>
        public int ValueCount()
        {
            return valueCountValue;
        }

        /// <summary>Returns the configured group size.</summary>
        public int GroupSize()
        {
            return groupSizeValue;
        }

        /// <summary>Returns the quantization format.</summary>
        public GroupWiseQuantizerFormat Format()
        {
            return formatValue;
        }

        /// <summary>Returns the configured outlier limit.</summary>
        public int OutlierLimit()
        {
            return outlierLimitValue;
        }

        /// <summary>Returns the number of groups.</summary>
        public int GroupCount()
        {
            return scalesValue.Length;
        }

        /// <summary>Returns a defensive copy of group scales.</summary>
        public double[] Scales()
        {
            return LossySupport.CopyNumbers(scalesValue);
        }

        /// <summary>Returns a defensive copy of quantization codes.</summary>
        public int[] Codes()
        {
            return LossySupport.CopyIntNumbers(codesValue);
        }

        /// <summary>Returns a defensive copy of per-group outlier counts.</summary>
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

    /// <summary>Group-wise tensor quantization with int4, int3 and normal-float (NF4) formats plus outliers.</summary>
    public static class GroupWiseQuantizer
    {
        /// <summary>Named quantization formats mirroring the reference Format object.</summary>
        public static class Format
        {
            /// <summary>Symmetric 4-bit integer format.</summary>
            public const GroupWiseQuantizerFormat INT4 = GroupWiseQuantizerFormat.INT4;

            /// <summary>Symmetric 3-bit integer format.</summary>
            public const GroupWiseQuantizerFormat INT3 = GroupWiseQuantizerFormat.INT3;

            /// <summary>Normal-float 4-bit format.</summary>
            public const GroupWiseQuantizerFormat NF4 = GroupWiseQuantizerFormat.NF4;

            /// <summary>Returns the available format values.</summary>
            public static GroupWiseQuantizerFormat[] Values()
            {
                return Dcp.Lossy.Format.Values();
            }
        }

        private const double FloatMaxValue = 3.4028234663852886e38;

        private static readonly double[] Nf4Levels = CreateNf4Levels();

        private static double[] CreateNf4Levels()
        {
            double[] raw = new double[]
            {
                -1.0,
                -0.6961928009986877,
                -0.5250730514526367,
                -0.39491748809814453,
                -0.28444138169288635,
                -0.18477343022823334,
                -0.09105003625154495,
                0.0,
                0.07958029955625534,
                0.16093020141124725,
                0.24611230194568634,
                0.33791524171829224,
                0.44070982933044434,
                0.5626170039176941,
                0.7229568362236023,
                1.0
            };
            double[] levels = new double[raw.Length];
            for (int index = 0; index < raw.Length; index++)
            {
                levels[index] = LossySupport.NormalizeFloat(raw[index]);
            }

            return levels;
        }

        private static bool IsValidFormat(GroupWiseQuantizerFormat format)
        {
            return format == GroupWiseQuantizerFormat.INT4
                || format == GroupWiseQuantizerFormat.INT3
                || format == GroupWiseQuantizerFormat.NF4;
        }

        private static int NearestNf4Index(double value)
        {
            int best = 0;
            double bestDistance = FloatMaxValue;
            for (int index = 0; index < Nf4Levels.Length; index++)
            {
                double distance = Math.Abs(LossySupport.NormalizeFloat(value - Nf4Levels[index]));
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = index;
                }
            }

            return best;
        }

        /// <summary>Quantizes values in fixed-size groups with optional exact outlier escape lanes.</summary>
        public static GroupWiseQuantized Quantize(
            double[] values,
            int groupSize,
            GroupWiseQuantizerFormat format,
            int outlierLimit)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values), "Values must not be null.");
            }

            if (!IsValidFormat(format))
            {
                throw new ArgumentOutOfRangeException(nameof(format), "Invalid quantization format: " + format);
            }

            if (groupSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(groupSize), "Group size must be positive: " + groupSize);
            }

            if (outlierLimit < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(outlierLimit), "Outlier limit must be non-negative: " + outlierLimit);
            }

            double[] source = LossySupport.CopyFloats(values);
            int groupCount = source.Length == 0
                ? 0
                : (source.Length + groupSize - 1) / groupSize;
            double[] scales = new double[groupCount];
            int[] codes = new int[source.Length];
            int[] outlierCounts = new int[groupCount];
            int[] outlierIndices = new int[source.Length];
            double[] outlierValues = new double[source.Length];
            int maximumQuantized = format == GroupWiseQuantizerFormat.INT3 ? 3 : 7;
            for (int group = 0; group < groupCount; group++)
            {
                int start = group * groupSize;
                int end = Math.Min(source.Length, start + groupSize);
                int length = end - start;
                bool[] isOutlier = new bool[length];
                int outlierPosition = 0;
                int selectionLimit = Math.Min(outlierLimit, length);
                for (int selected = 0; selected < selectionLimit; selected++)
                {
                    int best = -1;
                    double bestAbs = 0.0;
                    for (int index = 0; index < length; index++)
                    {
                        if (isOutlier[index])
                        {
                            continue;
                        }

                        double magnitude = Math.Abs(source[start + index]);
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
                    outlierIndices[start + outlierPosition] = start + best;
                    outlierValues[start + outlierPosition] = source[start + best];
                    outlierPosition++;
                }

                outlierCounts[group] = outlierPosition;
                double maximum = 0.0;
                for (int index = 0; index < length; index++)
                {
                    if (!isOutlier[index])
                    {
                        maximum = Math.Max(maximum, Math.Abs(source[start + index]));
                    }
                }

                if (format == GroupWiseQuantizerFormat.NF4)
                {
                    scales[group] = maximum;
                    for (int index = 0; index < length; index++)
                    {
                        if (isOutlier[index])
                        {
                            continue;
                        }

                        double normalized = maximum == 0.0
                            ? 0.0
                            : LossySupport.NormalizeFloat(source[start + index] / maximum);
                        codes[start + index] = NearestNf4Index(normalized);
                    }
                }
                else
                {
                    double scale = maximum == 0.0
                        ? 0.0
                        : LossySupport.NormalizeFloat(maximum / maximumQuantized);
                    scales[group] = scale;
                    for (int index = 0; index < length; index++)
                    {
                        if (isOutlier[index])
                        {
                            continue;
                        }

                        int quantized = 0;
                        if (scale != 0.0)
                        {
                            double ratio = LossySupport.NormalizeFloat(source[start + index] / scale);
                            double rounded = Math.Max(
                                -maximumQuantized,
                                Math.Min(maximumQuantized, LossySupport.JavaRound(ratio)));
                            quantized = (int)rounded;
                        }

                        codes[start + index] = quantized;
                    }
                }
            }

            return new GroupWiseQuantized(
                source.Length,
                groupSize,
                format,
                outlierLimit,
                scales,
                codes,
                outlierCounts,
                outlierIndices,
                outlierValues);
        }

        /// <summary>Dequantizes a group-wise result and restores exact outlier values.</summary>
        public static double[] Dequantize(GroupWiseQuantized quantized)
        {
            if (quantized == null)
            {
                throw new ArgumentNullException(nameof(quantized), "Quantized values must not be null.");
            }

            int valueCount = quantized.ValueCount();
            int groupSize = quantized.GroupSize();
            GroupWiseQuantizerFormat format = quantized.Format();
            double[] scales = quantized.Scales();
            int[] codes = quantized.Codes();
            int[] counts = quantized.OutlierCounts();
            int[] indices = quantized.OutlierIndices();
            double[] values = quantized.OutlierValues();
            double[] result = new double[valueCount];
            int groupCount = scales.Length;
            for (int group = 0; group < groupCount; group++)
            {
                int start = group * groupSize;
                int end = Math.Min(valueCount, start + groupSize);
                double scale = scales[group];
                for (int index = start; index < end; index++)
                {
                    if (format == GroupWiseQuantizerFormat.NF4)
                    {
                        result[index] = LossySupport.NormalizeFloat(Nf4Levels[codes[index] & 0xff] * scale);
                    }
                    else
                    {
                        result[index] = LossySupport.NormalizeFloat(codes[index] * scale);
                    }
                }

                for (int entry = 0; entry < counts[group]; entry++)
                {
                    int flat = start + entry;
                    result[indices[flat]] = values[flat];
                }
            }

            return result;
        }
    }
}
