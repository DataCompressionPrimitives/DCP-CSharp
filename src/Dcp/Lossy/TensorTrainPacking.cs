using System;
using System.IO;
using Dcp.IO;

namespace Dcp.Lossy
{
    /// <summary>Immutable rank-3 MPS core in row-major order [left, physical, right].</summary>
    public sealed class TensorTrainPackingCore
    {
        private readonly int leftRankValue;
        private readonly int physicalSizeValue;
        private readonly int rightRankValue;
        private readonly double[] valuesValue;

        /// <summary>Creates a validated immutable tensor-train core.</summary>
        public TensorTrainPackingCore(int leftRank, int physicalSize, int rightRank, double[] values)
        {
            if (leftRank <= 0 || physicalSize <= 0 || rightRank <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(leftRank), "Core dimensions must be positive.");
            }

            long expectedCount = (long)leftRank * physicalSize * rightRank;
            if (values == null || values.Length != expectedCount)
            {
                throw new ArgumentException("Core value count does not match dimensions.", nameof(values));
            }

            leftRankValue = leftRank;
            physicalSizeValue = physicalSize;
            rightRankValue = rightRank;
            valuesValue = LossySupport.CopyNumbers(values);
        }

        /// <summary>Returns the left rank.</summary>
        public int LeftRank()
        {
            return leftRankValue;
        }

        /// <summary>Returns the physical dimension size.</summary>
        public int PhysicalSize()
        {
            return physicalSizeValue;
        }

        /// <summary>Returns the right rank.</summary>
        public int RightRank()
        {
            return rightRankValue;
        }

        /// <summary>Returns a defensive copy of all core values.</summary>
        public double[] Values()
        {
            return LossySupport.CopyNumbers(valuesValue);
        }

        /// <summary>Returns one core element with bounds validation.</summary>
        public double Value(int left, int physical, int right)
        {
            if (left < 0
                || left >= leftRankValue
                || physical < 0
                || physical >= physicalSizeValue
                || right < 0
                || right >= rightRankValue)
            {
                throw new ArgumentOutOfRangeException(nameof(left), "Core index out of bounds.");
            }

            return RawValue(left, physical, right);
        }

        /// <summary>Returns one core element without repeated bounds checks.</summary>
        public double RawValue(int left, int physical, int right)
        {
            int index = ((left * physicalSizeValue) + physical) * rightRankValue + right;
            return valuesValue[index];
        }
    }

    /// <summary>Matrix-product-state (tensor-train) core packing and contraction.</summary>
    public static class TensorTrainPacking
    {
        /// <summary>Serializes tensor-train cores with 32-bit counts and double values.</summary>
        public static void Pack(IBitOutputStream output, TensorTrainPackingCore[] cores)
        {
            IBitOutputStream outStream = LossySupport.RequireOutput(output);
            if (cores == null)
            {
                throw new ArgumentNullException(nameof(cores), "Cores must not be null.");
            }

            LossySupport.WriteInt32(outStream, cores.Length);
            for (int index = 0; index < cores.Length; index++)
            {
                TensorTrainPackingCore core = cores[index];
                if (core == null)
                {
                    throw new ArgumentException("Core must not be null.", nameof(cores));
                }

                LossySupport.WriteInt32(outStream, core.LeftRank());
                LossySupport.WriteInt32(outStream, core.PhysicalSize());
                LossySupport.WriteInt32(outStream, core.RightRank());
                double[] values = core.Values();
                for (int valueIndex = 0; valueIndex < values.Length; valueIndex++)
                {
                    LossySupport.WriteDouble(outStream, values[valueIndex]);
                }
            }
        }

        /// <summary>Restores tensor-train cores from a bit stream.</summary>
        public static TensorTrainPackingCore[] Unpack(IBitInputStream input)
        {
            IBitInputStream source = LossySupport.RequireInput(input);
            int coreCount = LossySupport.ReadInt32(source);
            if (coreCount < 0)
            {
                throw new InvalidDataException("Negative tensor-train core count.");
            }

            TensorTrainPackingCore[] cores = new TensorTrainPackingCore[coreCount];
            for (int coreIndex = 0; coreIndex < coreCount; coreIndex++)
            {
                int leftRank = LossySupport.ReadInt32(source);
                int physicalSize = LossySupport.ReadInt32(source);
                int rightRank = LossySupport.ReadInt32(source);
                if (leftRank <= 0 || physicalSize <= 0 || rightRank <= 0)
                {
                    throw new InvalidDataException("Invalid tensor-train core dimensions.");
                }

                long valueCount;
                try
                {
                    valueCount = checked((long)leftRank * physicalSize * rightRank);
                }
                catch (OverflowException)
                {
                    throw new InvalidDataException("Tensor-train core is too large.");
                }

                if (valueCount > 2147483647L)
                {
                    throw new InvalidDataException("Tensor-train core is too large.");
                }

                double[] values = new double[(int)valueCount];
                for (int index = 0; index < values.Length; index++)
                {
                    values[index] = LossySupport.ReadDouble(source);
                }

                cores[coreIndex] = new TensorTrainPackingCore(leftRank, physicalSize, rightRank, values);
            }

            return cores;
        }

        /// <summary>Contracts a chain of cores into its dense vector.</summary>
        public static double[] Contract(TensorTrainPackingCore[] cores)
        {
            if (cores == null)
            {
                throw new ArgumentNullException(nameof(cores), "Cores must not be null.");
            }

            if (cores.Length == 0)
            {
                return new double[0];
            }

            ValidateCores(cores);
            return ContractGeneral(cores);
        }

        /// <summary>
        /// Evaluates one tensor element at fixed physical coordinates. Coordinates may be passed as
        /// a coordinate array or as individual values.
        /// </summary>
        public static double ContractAt(TensorTrainPackingCore[] cores, params double[] coordinates)
        {
            if (cores == null)
            {
                throw new ArgumentNullException(nameof(cores), "Cores must not be null.");
            }

            if (coordinates == null)
            {
                throw new ArgumentNullException(nameof(coordinates), "Coordinates must not be null.");
            }

            if (cores.Length == 0 || coordinates.Length != cores.Length)
            {
                throw new ArgumentException("One coordinate per core is required.", nameof(coordinates));
            }

            ValidateCores(cores);
            double[] state = new double[] { 1.0 };
            int currentRank = 1;
            for (int coreIndex = 0; coreIndex < cores.Length; coreIndex++)
            {
                TensorTrainPackingCore core = cores[coreIndex];
                double physicalDouble = coordinates[coreIndex];
                if (!LossySupport.IsFiniteNumber(physicalDouble)
                    || Math.Floor(physicalDouble) != physicalDouble
                    || physicalDouble < 0.0
                    || physicalDouble >= core.PhysicalSize())
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(coordinates),
                        "Tensor-train coordinate out of range at core " + coreIndex + ": " + physicalDouble);
                }

                int physical = (int)physicalDouble;
                double[] next = new double[core.RightRank()];
                for (int left = 0; left < currentRank; left++)
                {
                    double stateValue = state[left];
                    if (stateValue == 0.0)
                    {
                        continue;
                    }

                    for (int right = 0; right < core.RightRank(); right++)
                    {
                        next[right] += stateValue * core.RawValue(left, physical, right);
                    }
                }

                state = next;
                currentRank = core.RightRank();
            }

            return state[0];
        }

        private static void ValidateCores(TensorTrainPackingCore[] cores)
        {
            for (int index = 0; index < cores.Length; index++)
            {
                TensorTrainPackingCore core = cores[index];
                if (core == null)
                {
                    throw new ArgumentException("Core must not be null.", nameof(cores));
                }

                if (index == 0 && core.LeftRank() != 1)
                {
                    throw new ArgumentException("First MPS core left rank must be 1.", nameof(cores));
                }

                if (index > 0 && core.LeftRank() != cores[index - 1].RightRank())
                {
                    throw new ArgumentException("Adjacent MPS core ranks do not match.", nameof(cores));
                }
            }

            if (cores[cores.Length - 1].RightRank() != 1)
            {
                throw new ArgumentException("Last MPS core right rank must be 1.", nameof(cores));
            }
        }

        private static double[] ContractGeneral(TensorTrainPackingCore[] cores)
        {
            long maximumStateSize = 1;
            long accumulatedDimensions = 1;
            for (int index = 0; index < cores.Length; index++)
            {
                TensorTrainPackingCore core = cores[index];
                long nextDimensions = accumulatedDimensions * core.PhysicalSize();
                long nextStateSize = nextDimensions * core.RightRank();
                if (nextDimensions > 2147483647L || nextStateSize > 2147483647L)
                {
                    throw new ArgumentException("Tensor-train contraction state is too large.", nameof(cores));
                }

                accumulatedDimensions = nextDimensions;
                maximumStateSize = Math.Max(maximumStateSize, nextStateSize);
            }

            double[] state = new double[(int)maximumStateSize];
            double[] next = new double[(int)maximumStateSize];
            state[0] = 1.0;
            accumulatedDimensions = 1;
            int currentRank = 1;
            int currentStateSize = 1;
            for (int coreIndex = 0; coreIndex < cores.Length; coreIndex++)
            {
                TensorTrainPackingCore core = cores[coreIndex];
                int physical = core.PhysicalSize();
                long nextStateSizeLong = accumulatedDimensions * physical * core.RightRank();
                int nextStateSize = (int)nextStateSizeLong;
                for (int index = 0; index < nextStateSize; index++)
                {
                    next[index] = 0.0;
                }

                for (int prefix = 0; prefix < accumulatedDimensions; prefix++)
                {
                    for (int physicalValue = 0; physicalValue < physical; physicalValue++)
                    {
                        for (int left = 0; left < currentRank; left++)
                        {
                            double stateValue = state[(prefix * currentRank) + left];
                            if (stateValue == 0.0)
                            {
                                continue;
                            }

                            int baseIndex = ((prefix * physical) + physicalValue) * core.RightRank();
                            for (int right = 0; right < core.RightRank(); right++)
                            {
                                next[baseIndex + right] +=
                                    stateValue * core.RawValue(left, physicalValue, right);
                            }
                        }
                    }
                }

                accumulatedDimensions *= physical;
                currentRank = core.RightRank();
                currentStateSize = nextStateSize;
                double[] swap = state;
                state = next;
                next = swap;
            }

            double[] result = new double[currentStateSize];
            Array.Copy(state, result, currentStateSize);
            return result;
        }
    }
}
