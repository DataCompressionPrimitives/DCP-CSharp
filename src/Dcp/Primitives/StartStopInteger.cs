using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Start-Stop (start-step-stop) coded non-negative integer.
    /// </summary>
    public sealed class StartStopInteger : NonNegativeInteger<StartStopInteger>
    {
        private readonly int[] stepBits;
        private readonly int[] stageWidths;
        private readonly ulong[] stageMinimums;
        private readonly ulong[] stageMaximums;

        /// <summary>Creates a start-stop integer with the given value and step-width increments.</summary>
        public StartStopInteger(ulong value, params int[] stepBits)
            : base(value)
        {
            this.stepBits = NormalizeSteps(stepBits);
            stageWidths = new int[this.stepBits.Length];
            stageMinimums = new ulong[this.stepBits.Length];
            stageMaximums = new ulong[this.stepBits.Length];
            int cumulativeWidth = 0;
            ulong cumulativeOffset = 0;
            for (int stage = 0; stage < this.stepBits.Length; stage++)
            {
                int step = this.stepBits[stage];
                if (cumulativeWidth + step > 63)
                {
                    throw new ArgumentOutOfRangeException(nameof(stepBits), "Cumulative width cannot exceed 63. Width: " + (cumulativeWidth + step));
                }

                cumulativeWidth += step;
                stageWidths[stage] = cumulativeWidth;
                stageMinimums[stage] = cumulativeOffset;
                bool lastStage = stage == this.stepBits.Length - 1;
                ulong maxForStage;
                if (cumulativeWidth == 63)
                {
                    if (!lastStage)
                    {
                        throw new ArgumentOutOfRangeException(nameof(stepBits), "A non-final Start-Stop stage cannot have width 63.");
                    }

                    maxForStage = GolombUtil.MaximumValue;
                }
                else
                {
                    ulong rangeSize = 1UL << cumulativeWidth;
                    if (!lastStage)
                    {
                        cumulativeOffset += rangeSize;
                    }

                    if (stageMinimums[stage] > GolombUtil.MaximumValue
                        || rangeSize > (GolombUtil.MaximumValue - stageMinimums[stage]) + 1UL)
                    {
                        maxForStage = GolombUtil.MaximumValue;
                    }
                    else
                    {
                        maxForStage = stageMinimums[stage] + rangeSize - 1UL;
                    }
                }

                stageMaximums[stage] = maxForStage;
            }

            if (value > stageMaximums[stageMaximums.Length - 1])
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Value does not fit in Start-Stop stages. Value: " + value + " Maximum: " + stageMaximums[stageMaximums.Length - 1]);
            }
        }

        /// <summary>The encoded length in bits.</summary>
        public override int SizeInBits
        {
            get
            {
                int stage = FindStage(Value);
                return checked(PrefixLength(stage, stepBits.Length) + stageWidths[stage]);
            }
        }

        /// <summary>Returns the encoded length of a value with the given step widths.</summary>
        public static int SizeInBitsForValue(ulong value, params int[] stepBits)
        {
            StartStopInteger probe = new StartStopInteger(value, stepBits);
            return probe.SizeInBits;
        }

        /// <inheritdoc />
        public override StartStopInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int stageCount = stepBits.Length;
            int stage;
            if (stageCount == 1)
            {
                stage = 0;
            }
            else
            {
                int zeroCount = 0;
                bool foundOne = false;
                while (zeroCount < stageCount - 1)
                {
                    if (input.ReadBit().Value)
                    {
                        foundOne = true;
                        break;
                    }

                    zeroCount++;
                }

                if (foundOne)
                {
                    stage = zeroCount;
                }
                else
                {
                    stage = stageCount - 1;
                }
            }

            ulong dataValue = BitUtil.ReadUnsigned(input, stageWidths[stage]);
            ulong minimum = stageMinimums[stage];
            if (dataValue > stageMaximums[stage] - minimum)
            {
                throw new InvalidDataException("Start-Stop decoded value out of range.");
            }

            return new StartStopInteger(minimum + dataValue, stepBits);
        }

        /// <inheritdoc />
        public override void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            int stage = FindStage(Value);
            int stageCount = stepBits.Length;
            int prefixLength = PrefixLength(stage, stageCount);
            if (stage == stageCount - 1)
            {
                for (int index = 0; index < prefixLength; index++)
                {
                    output.WriteBit(Bit.False);
                }
            }
            else
            {
                for (int index = 0; index < prefixLength - 1; index++)
                {
                    output.WriteBit(Bit.False);
                }

                output.WriteBit(Bit.True);
            }

            ulong dataValue = Value - stageMinimums[stage];
            BitUtil.WriteUnsigned(output, dataValue, stageWidths[stage]);
        }

        private int FindStage(ulong value)
        {
            for (int stage = 0; stage < stageMaximums.Length; stage++)
            {
                if (value <= stageMaximums[stage])
                {
                    return stage;
                }
            }

            throw new ArgumentOutOfRangeException(nameof(value), "Value does not fit in Start-Stop stages.");
        }

        private static int PrefixLength(int stage, int stageCount)
        {
            return stage == stageCount - 1 ? stageCount - 1 : stage + 1;
        }

        private static int[] NormalizeSteps(int[] stepBits)
        {
            if (stepBits == null || stepBits.Length == 0)
            {
                throw new ArgumentException("At least one step width is required.", nameof(stepBits));
            }

            int[] result = new int[stepBits.Length];
            for (int index = 0; index < stepBits.Length; index++)
            {
                int step = stepBits[index];
                if (step < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(stepBits), "Step width cannot be negative. Step: " + step);
                }

                result[index] = step;
            }

            return result;
        }
    }
}
