using System;

namespace Dcp
{
    /// <summary>
    /// Immutable hint for progressive decoders: a logical unit count plus optional bit and quality-layer cutoffs.
    /// </summary>
    public sealed class ProgressiveHint : IEquatable<ProgressiveHint>
    {
        /// <summary>Sentinel value for an unbounded bit or quality-layer limit.</summary>
        public const int Unbounded = -1;

        /// <summary>Creates a hint with optional cutoffs; <see cref="Unbounded"/> means no cutoff.</summary>
        public ProgressiveHint(int logicalUnitCount, int maxBitsToRead = Unbounded, int maxQualityLayer = Unbounded)
        {
            if (logicalUnitCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(logicalUnitCount), "Logical unit count must be non-negative.");
            }

            if (maxBitsToRead < Unbounded)
            {
                throw new ArgumentOutOfRangeException(nameof(maxBitsToRead), "Max bits to read must be non-negative or Unbounded.");
            }

            if (maxQualityLayer < Unbounded)
            {
                throw new ArgumentOutOfRangeException(nameof(maxQualityLayer), "Max quality layer must be non-negative or Unbounded.");
            }

            LogicalUnitCount = logicalUnitCount;
            MaxBitsToRead = maxBitsToRead;
            MaxQualityLayer = maxQualityLayer;
        }

        /// <summary>The number of logical units the decoder may consume.</summary>
        public int LogicalUnitCount { get; }

        /// <summary>The maximum number of bits to read, or <see cref="Unbounded"/>.</summary>
        public int MaxBitsToRead { get; }

        /// <summary>The maximum quality layer to decode, or <see cref="Unbounded"/>.</summary>
        public int MaxQualityLayer { get; }

        /// <summary>Creates a hint with explicit limits.</summary>
        public static ProgressiveHint WithLimits(int logicalUnitCount, int maxBitsToRead = Unbounded, int maxQualityLayer = Unbounded)
        {
            return new ProgressiveHint(logicalUnitCount, maxBitsToRead, maxQualityLayer);
        }

        /// <summary>Returns true when a bit limit is configured.</summary>
        public bool HasMaxBitsToRead
        {
            get { return MaxBitsToRead >= 0; }
        }

        /// <summary>Returns true when a quality-layer limit is configured.</summary>
        public bool HasMaxQualityLayer
        {
            get { return MaxQualityLayer >= 0; }
        }

        /// <summary>Reports whether the given quality layer is allowed by this hint.</summary>
        public bool AllowsQualityLayer(int qualityLayer)
        {
            if (qualityLayer < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(qualityLayer), "Quality layer must be non-negative.");
            }

            return !HasMaxQualityLayer || qualityLayer <= MaxQualityLayer;
        }

        /// <summary>Reports whether the configured bit limit has been reached.</summary>
        public bool BitLimitReached(long bitsRead)
        {
            if (bitsRead < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(bitsRead), "Bits read must be non-negative.");
            }

            return HasMaxBitsToRead && bitsRead >= MaxBitsToRead;
        }

        /// <summary>Returns the remaining bits before the configured cutoff, or <see cref="Unbounded"/>.</summary>
        public int RemainingBits(long bitsRead)
        {
            if (bitsRead < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(bitsRead), "Bits read must be non-negative.");
            }

            if (!HasMaxBitsToRead)
            {
                return Unbounded;
            }

            long remaining = MaxBitsToRead - bitsRead;
            return remaining > 0 ? (int)remaining : 0;
        }

        /// <inheritdoc />
        public bool Equals(ProgressiveHint other)
        {
            return !ReferenceEquals(other, null)
                && LogicalUnitCount == other.LogicalUnitCount
                && MaxBitsToRead == other.MaxBitsToRead
                && MaxQualityLayer == other.MaxQualityLayer;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return Equals(obj as ProgressiveHint);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = (hash * 31) + LogicalUnitCount;
                hash = (hash * 31) + MaxBitsToRead;
                hash = (hash * 31) + MaxQualityLayer;
                return hash;
            }
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return "ProgressiveHint { LogicalUnitCount = " + LogicalUnitCount
                + ", MaxBitsToRead = " + MaxBitsToRead
                + ", MaxQualityLayer = " + MaxQualityLayer + " }";
        }
    }
}
