using System;

namespace Dcp.Specialized
{
    /// <summary>XOR rollback-state deltas for fixed-size game state snapshots.</summary>
    public static class XorRollbackDelta
    {
        /// <summary>Computes the bytewise XOR delta between base and current state arrays.</summary>
        public static byte[] Delta(byte[] baseState, byte[] current)
        {
            Validate(baseState, current);
            byte[] delta = new byte[baseState.Length];
            for (int index = 0; index < baseState.Length; index++)
            {
                delta[index] = (byte)(baseState[index] ^ current[index]);
            }

            return delta;
        }

        /// <summary>Applies an XOR delta to a base state array.</summary>
        public static byte[] Apply(byte[] baseState, byte[] delta)
        {
            return Delta(baseState, delta);
        }

        private static void Validate(byte[] baseState, byte[] other)
        {
            if (baseState == null)
            {
                throw new ArgumentNullException(nameof(baseState));
            }

            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }

            if (baseState.Length != other.Length)
            {
                throw new ArgumentException("Rollback state arrays must have equal lengths.");
            }
        }
    }
}
