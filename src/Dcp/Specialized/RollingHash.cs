using System;

namespace Dcp.Specialized
{
    /// <summary>Polynomial rolling hash over fixed-size byte windows.</summary>
    public sealed class RollingHash
    {
        private readonly int windowSizeValue;
        private readonly ulong baseValue;
        private readonly ulong basePower;
        private ulong hash;

        /// <summary>Creates a rolling hash over windows of the given positive length and base greater than one.</summary>
        public RollingHash(int windowSize, long baseValue)
        {
            if (windowSize < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(windowSize), "Window size must be positive: " + windowSize);
            }

            if (baseValue <= 1)
            {
                throw new ArgumentOutOfRangeException(nameof(baseValue), "Hash base must be greater than one: " + baseValue);
            }

            windowSizeValue = windowSize;
            this.baseValue = (ulong)baseValue;
            ulong power = 1UL;
            for (int index = 0; index < windowSize - 1; index++)
            {
                power = unchecked(power * this.baseValue);
            }

            basePower = power;
            hash = 0UL;
        }

        /// <summary>Returns the configured rolling window size.</summary>
        public int WindowSize
        {
            get { return windowSizeValue; }
        }

        /// <summary>Returns the signed 64-bit hash value as a double.</summary>
        public double Value()
        {
            long signed = unchecked((long)hash);
            return (double)signed;
        }

        /// <summary>Returns the exact unsigned low 32 bits of the hash for boundary masking.</summary>
        public uint LowBits()
        {
            return (uint)(hash & 0xffffffffUL);
        }

        /// <summary>Resets the rolling hash state to zero.</summary>
        public void Reset()
        {
            hash = 0UL;
        }

        /// <summary>Appends one byte to the rolling hash and returns the current value.</summary>
        public double Append(int value)
        {
            ulong byteValue = (ulong)(value & 0xff);
            hash = unchecked((hash * baseValue) + byteValue);
            return Value();
        }

        /// <summary>Slides the window by removing one outgoing byte and adding one incoming byte.</summary>
        public double Slide(int outgoing, int incoming)
        {
            ulong outgoingByte = (ulong)(outgoing & 0xff);
            ulong incomingByte = (ulong)(incoming & 0xff);
            ulong outgoingProduct = unchecked(outgoingByte * basePower);
            ulong subtracted = unchecked(hash - outgoingProduct);
            hash = unchecked((subtracted * baseValue) + incomingByte);
            return Value();
        }
    }
}
