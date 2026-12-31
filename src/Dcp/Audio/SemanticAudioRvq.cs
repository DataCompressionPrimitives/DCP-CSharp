using System;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Audio
{
    /// <summary>Semantic-first multi-scale RVQ frame.</summary>
    public sealed class SemanticAudioRvqFrame
    {
        private readonly int dimensionValue;
        private readonly int semanticIndexValue;
        private readonly int[][] scaleIndicesValue;

        /// <summary>Creates a semantic RVQ frame from dimension, semantic index and scale tokens.</summary>
        public SemanticAudioRvqFrame(int dimension, int semanticIndex, int[][] scaleIndices)
        {
            if (dimension <= 0 || dimension > SemanticAudioRvq.MaximumDimension)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(dimension),
                    "Dimension must be in range 1-" + SemanticAudioRvq.MaximumDimension + ".");
            }

            if (semanticIndex < 0 || semanticIndex > SemanticAudioRvq.MaximumIndex)
            {
                throw new ArgumentOutOfRangeException(nameof(semanticIndex), "Semantic index is out of range.");
            }

            if (scaleIndices == null || scaleIndices.Length > SemanticAudioRvq.MaximumCount)
            {
                throw new ArgumentException("Scale token list is invalid.", nameof(scaleIndices));
            }

            int[][] copy = new int[scaleIndices.Length][];
            for (int scale = 0; scale < scaleIndices.Length; scale++)
            {
                int[] scaleList = scaleIndices[scale];
                if (scaleList == null || scaleList.Length > SemanticAudioRvq.MaximumCount)
                {
                    throw new ArgumentException("Scale stage token list is invalid.", nameof(scaleIndices));
                }

                int[] stageCopy = new int[scaleList.Length];
                for (int tokenIndex = 0; tokenIndex < scaleList.Length; tokenIndex++)
                {
                    int token = scaleList[tokenIndex];
                    if (token != FactorizedRvq.Skip
                        && (token < 0 || token > SemanticAudioRvq.MaximumIndex))
                    {
                        throw new ArgumentOutOfRangeException(
                            nameof(scaleIndices),
                            "Scale token is out of range.");
                    }

                    stageCopy[tokenIndex] = token;
                }

                copy[scale] = stageCopy;
            }

            dimensionValue = dimension;
            semanticIndexValue = semanticIndex;
            scaleIndicesValue = copy;
        }

        /// <summary>Returns the frame vector dimension.</summary>
        public int Dimension()
        {
            return dimensionValue;
        }

        /// <summary>Returns the coarse semantic codebook token index.</summary>
        public int SemanticIndex()
        {
            return semanticIndexValue;
        }

        /// <summary>Returns a deep copy of per-scale stage token indices.</summary>
        public int[][] ScaleIndices()
        {
            int[][] copy = new int[scaleIndicesValue.Length][];
            for (int scale = 0; scale < scaleIndicesValue.Length; scale++)
            {
                int[] stageCopy = new int[scaleIndicesValue[scale].Length];
                Array.Copy(scaleIndicesValue[scale], stageCopy, stageCopy.Length);
                copy[scale] = stageCopy;
            }

            return copy;
        }
    }

    /// <summary>
    /// Semantic-first multi-scale audio RVQ frame coding.
    /// A frame selects one coarse semantic token, then each scale refines the residual with a
    /// factorized RVQ stage group so prefixes give coarse-to-fine reconstructions.
    /// </summary>
    public static class SemanticAudioRvq
    {
        private const int DimensionBits = 16;
        private const int TokenBits = 16;
        private const int CountBits = 8;

        /// <summary>Maximum vector dimension.</summary>
        public const int MaximumDimension = (1 << DimensionBits) - 1;

        /// <summary>Maximum count per token list.</summary>
        public const int MaximumCount = (1 << CountBits) - 1;

        /// <summary>Token value used to encode a skipped RVQ stage.</summary>
        public const int SkipToken = MaximumDimension;

        /// <summary>Largest codebook token index.</summary>
        public const int MaximumIndex = SkipToken - 1;

        private static double ToFloat32(double value)
        {
            return (double)(float)value;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>Quantizes a vector into a semantic token plus per-scale RVQ stage indices.</summary>
        public static SemanticAudioRvqFrame QuantizeFrame(
            double[] vector,
            double[][] semanticCodebook,
            double[][][][] scaleCodebooks)
        {
            ValidateVector(vector);
            double[] values = new double[vector.Length];
            for (int index = 0; index < vector.Length; index++)
            {
                values[index] = ToFloat32(vector[index]);
            }

            ValidateSemanticCodebook(values.Length, semanticCodebook);
            ValidateScaleCodebooks(values.Length, scaleCodebooks);
            int semanticIndex = NearestSemantic(values, semanticCodebook);
            double[] residual = new double[values.Length];
            Array.Copy(values, residual, values.Length);
            double[] semanticEntry = semanticCodebook[semanticIndex];
            for (int axis = 0; axis < values.Length; axis++)
            {
                residual[axis] = ToFloat32(
                    residual[axis] - ToFloat32(semanticEntry[axis]));
            }

            int[][] scaleIndices = new int[scaleCodebooks.Length][];
            for (int scale = 0; scale < scaleCodebooks.Length; scale++)
            {
                FactorizedRvqResult result = FactorizedRvq.Quantize(residual, scaleCodebooks[scale]);
                scaleIndices[scale] = result.Indices();
                double[] reconstruction = result.Reconstruction();
                for (int axis = 0; axis < values.Length; axis++)
                {
                    residual[axis] = ToFloat32(
                        residual[axis] - ToFloat32(reconstruction[axis]));
                }
            }

            return new SemanticAudioRvqFrame(values.Length, semanticIndex, scaleIndices);
        }

        /// <summary>Reconstructs the full vector described by a frame and codebooks.</summary>
        public static double[] Reconstruct(
            SemanticAudioRvqFrame frame,
            double[][] semanticCodebook,
            double[][][][] scaleCodebooks)
        {
            double[][] prefixes = ProgressiveReconstruction(frame, semanticCodebook, scaleCodebooks);
            double[] last = prefixes[prefixes.Length - 1];
            double[] copy = new double[last.Length];
            Array.Copy(last, copy, last.Length);
            return copy;
        }

        /// <summary>Reconstructs the vector up to the quality layers allowed by a hint.</summary>
        public static double[] Reconstruct(
            SemanticAudioRvqFrame frame,
            double[][] semanticCodebook,
            double[][][][] scaleCodebooks,
            ProgressiveHint hint)
        {
            if (hint == null)
            {
                throw new ArgumentNullException(nameof(hint), "Progressive hint must not be null.");
            }

            double[][] prefixes = ProgressiveReconstruction(frame, semanticCodebook, scaleCodebooks, hint);
            double[] last = prefixes[prefixes.Length - 1];
            double[] copy = new double[last.Length];
            Array.Copy(last, copy, last.Length);
            return copy;
        }

        /// <summary>Returns coarse-to-fine reconstruction prefixes, one per quality layer.</summary>
        public static double[][] ProgressiveReconstruction(
            SemanticAudioRvqFrame frame,
            double[][] semanticCodebook,
            double[][][][] scaleCodebooks)
        {
            ValidateFrameAndCodebooks(frame, semanticCodebook, scaleCodebooks);
            int[][] scaleIndices = frame.ScaleIndices();
            return ProgressiveReconstructionUpTo(
                frame,
                semanticCodebook,
                scaleCodebooks,
                scaleIndices.Length);
        }

        /// <summary>Returns reconstruction prefixes up to the quality layers allowed by a hint.</summary>
        public static double[][] ProgressiveReconstruction(
            SemanticAudioRvqFrame frame,
            double[][] semanticCodebook,
            double[][][][] scaleCodebooks,
            ProgressiveHint hint)
        {
            if (hint == null)
            {
                throw new ArgumentNullException(nameof(hint), "Progressive hint must not be null.");
            }

            ValidateFrameAndCodebooks(frame, semanticCodebook, scaleCodebooks);
            int[][] scaleIndices = frame.ScaleIndices();
            return ProgressiveReconstructionUpTo(
                frame,
                semanticCodebook,
                scaleCodebooks,
                AllowedScaleCount(scaleIndices.Length, hint));
        }

        /// <summary>Writes a frame as bits.</summary>
        public static void WriteFrame(IBitOutputStream output, SemanticAudioRvqFrame frame)
        {
            WriteFrame(output, frame, null);
        }

        /// <summary>Writes a frame prefix allowed by a hint as bits.</summary>
        public static void WriteFrame(
            IBitOutputStream output,
            SemanticAudioRvqFrame frame,
            ProgressiveHint hint)
        {
            if (frame == null)
            {
                throw new ArgumentNullException(nameof(frame), "Frame must not be null.");
            }

            int scaleLimit = hint == null
                ? frame.ScaleIndices().Length
                : AllowedScaleCount(frame.ScaleIndices().Length, hint);
            WriteFrameUpTo(output, frame, scaleLimit);
        }

        /// <summary>Reads a frame from bits.</summary>
        public static SemanticAudioRvqFrame ReadFrame(IBitInputStream input)
        {
            return ReadFrameUpTo(input, null);
        }

        /// <summary>Reads a frame prefix for the quality layers allowed by a hint.</summary>
        public static SemanticAudioRvqFrame ReadFrame(IBitInputStream input, ProgressiveHint hint)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input), "Input must not be null.");
            }

            if (hint == null)
            {
                throw new ArgumentNullException(nameof(hint), "Progressive hint must not be null.");
            }

            return ReadFrameUpTo(input, hint);
        }

        private static double[][] ProgressiveReconstructionUpTo(
            SemanticAudioRvqFrame frame,
            double[][] semanticCodebook,
            double[][][][] scaleCodebooks,
            int scaleLimit)
        {
            int[][] scaleIndices = frame.ScaleIndices();
            double[][] prefixes = new double[scaleLimit + 1][];
            double[] semanticEntry = semanticCodebook[frame.SemanticIndex()];
            double[] first = new double[semanticEntry.Length];
            for (int axis = 0; axis < semanticEntry.Length; axis++)
            {
                first[axis] = ToFloat32(semanticEntry[axis]);
            }

            prefixes[0] = first;
            for (int scale = 0; scale < scaleLimit; scale++)
            {
                double[] decoded = FactorizedRvq.Reconstruct(scaleIndices[scale], scaleCodebooks[scale]);
                double[] previous = prefixes[scale];
                double[] cumulative = new double[previous.Length];
                for (int axis = 0; axis < previous.Length; axis++)
                {
                    cumulative[axis] = ToFloat32(previous[axis] + ToFloat32(decoded[axis]));
                }

                prefixes[scale + 1] = cumulative;
            }

            return prefixes;
        }

        private static void WriteFrameUpTo(
            IBitOutputStream output,
            SemanticAudioRvqFrame frame,
            int scaleLimit)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output), "Output must not be null.");
            }

            int[][] scaleIndices = frame.ScaleIndices();
            new UnsignedInteger((ulong)frame.Dimension(), DimensionBits).WriteTo(output);
            new UnsignedInteger((ulong)frame.SemanticIndex(), TokenBits).WriteTo(output);
            new UnsignedInteger((ulong)scaleLimit, CountBits).WriteTo(output);
            for (int scale = 0; scale < scaleLimit; scale++)
            {
                int[] stageIndices = scaleIndices[scale];
                new UnsignedInteger((ulong)stageIndices.Length, CountBits).WriteTo(output);
                for (int stage = 0; stage < stageIndices.Length; stage++)
                {
                    int token = stageIndices[stage];
                    ulong encoded = (ulong)(token == FactorizedRvq.Skip ? SkipToken : token);
                    new UnsignedInteger(encoded, TokenBits).WriteTo(output);
                }
            }
        }

        private static SemanticAudioRvqFrame ReadFrameUpTo(
            IBitInputStream input,
            ProgressiveHint hint)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input), "Input must not be null.");
            }

            int dimension = (int)new UnsignedInteger(DimensionBits).ReadFrom(input).Value;
            int semanticIndex = (int)new UnsignedInteger(TokenBits).ReadFrom(input).Value;
            int scaleCount = (int)new UnsignedInteger(CountBits).ReadFrom(input).Value;
            int scaleLimit = hint == null ? scaleCount : AllowedScaleCount(scaleCount, hint);
            int[][] scaleIndices = new int[scaleLimit][];
            for (int scale = 0; scale < scaleLimit; scale++)
            {
                int stageCount = (int)new UnsignedInteger(CountBits).ReadFrom(input).Value;
                int[] stageIndices = new int[stageCount];
                for (int stage = 0; stage < stageCount; stage++)
                {
                    int token = (int)new UnsignedInteger(TokenBits).ReadFrom(input).Value;
                    if (token == SkipToken)
                    {
                        stageIndices[stage] = FactorizedRvq.Skip;
                    }
                    else if (token > MaximumIndex)
                    {
                        throw new System.IO.InvalidDataException("Encoded RVQ token is out of range.");
                    }
                    else
                    {
                        stageIndices[stage] = token;
                    }
                }

                scaleIndices[scale] = stageIndices;
            }

            return new SemanticAudioRvqFrame(dimension, semanticIndex, scaleIndices);
        }

        private static int AllowedScaleCount(int scaleCount, ProgressiveHint hint)
        {
            int allowed = 0;
            for (int scale = 0; scale < scaleCount; scale++)
            {
                if (hint.AllowsQualityLayer(scale + 1))
                {
                    allowed++;
                }
                else
                {
                    break;
                }
            }

            return allowed;
        }

        private static void ValidateFrameAndCodebooks(
            SemanticAudioRvqFrame frame,
            double[][] semanticCodebook,
            double[][][][] scaleCodebooks)
        {
            if (frame == null)
            {
                throw new ArgumentNullException(nameof(frame), "Frame must not be null.");
            }

            ValidateSemanticCodebook(frame.Dimension(), semanticCodebook);
            ValidateScaleCodebooks(frame.Dimension(), scaleCodebooks);
            int[][] scaleIndices = frame.ScaleIndices();
            if (scaleIndices.Length > scaleCodebooks.Length)
            {
                throw new ArgumentException("Frame scale count exceeds available codebooks.", nameof(scaleCodebooks));
            }

            if (frame.SemanticIndex() >= semanticCodebook.Length)
            {
                throw new ArgumentException("Semantic token is outside its codebook.", nameof(semanticCodebook));
            }

            for (int scale = 0; scale < scaleIndices.Length; scale++)
            {
                if (scaleIndices[scale].Length != scaleCodebooks[scale].Length)
                {
                    throw new ArgumentException(
                        "Frame scale stage count does not match codebooks.",
                        nameof(scaleCodebooks));
                }
            }
        }

        private static int NearestSemantic(double[] vector, double[][] codebook)
        {
            int best = -1;
            double bestDistance = double.MaxValue;
            for (int entry = 0; entry < codebook.Length; entry++)
            {
                double distance = 0.0;
                double[] candidate = codebook[entry];
                for (int axis = 0; axis < vector.Length; axis++)
                {
                    double difference = ToFloat32(
                        vector[axis] - ToFloat32(candidate[axis]));
                    distance += difference * difference;
                }

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = entry;
                }
            }

            return best;
        }

        private static void ValidateVector(double[] vector)
        {
            if (vector == null || vector.Length == 0)
            {
                throw new ArgumentException("Vector must not be null or empty.", nameof(vector));
            }

            for (int index = 0; index < vector.Length; index++)
            {
                if (!IsFinite(ToFloat32(vector[index])))
                {
                    throw new ArgumentException("Vector values must be finite.", nameof(vector));
                }
            }
        }

        private static void ValidateSemanticCodebook(int dimension, double[][] semanticCodebook)
        {
            if (semanticCodebook == null || semanticCodebook.Length == 0)
            {
                throw new ArgumentException("Semantic codebook must not be null or empty.", nameof(semanticCodebook));
            }

            for (int entry = 0; entry < semanticCodebook.Length; entry++)
            {
                ValidateEntry(dimension, semanticCodebook[entry], nameof(semanticCodebook));
            }
        }

        private static void ValidateScaleCodebooks(int dimension, double[][][][] scaleCodebooks)
        {
            if (scaleCodebooks == null)
            {
                throw new ArgumentException("Scale codebooks must not be null.", nameof(scaleCodebooks));
            }

            for (int scale = 0; scale < scaleCodebooks.Length; scale++)
            {
                double[][][] stages = scaleCodebooks[scale];
                if (stages == null || stages.Length == 0)
                {
                    throw new ArgumentException("Scale stage list must not be null or empty.", nameof(scaleCodebooks));
                }

                for (int stage = 0; stage < stages.Length; stage++)
                {
                    double[][] stageBook = stages[stage];
                    if (stageBook == null || stageBook.Length == 0)
                    {
                        throw new ArgumentException(
                            "Scale codebook stage must not be null or empty.",
                            nameof(scaleCodebooks));
                    }

                    for (int entry = 0; entry < stageBook.Length; entry++)
                    {
                        ValidateEntry(dimension, stageBook[entry], nameof(scaleCodebooks));
                    }
                }
            }
        }

        private static void ValidateEntry(int dimension, double[] entry, string parameterName)
        {
            if (entry == null || entry.Length != dimension)
            {
                throw new ArgumentException("Codebook entry dimension mismatch.", parameterName);
            }

            for (int index = 0; index < entry.Length; index++)
            {
                if (!IsFinite(ToFloat32(entry[index])))
                {
                    throw new ArgumentException("Codebook values must be finite.", parameterName);
                }
            }
        }
    }
}
