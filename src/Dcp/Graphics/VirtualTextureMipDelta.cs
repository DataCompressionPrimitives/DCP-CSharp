using System;

namespace Dcp.Graphics
{
    /// <summary>XOR mip-level deltas for virtual-texture pages.</summary>
    public static class VirtualTextureMipDelta
    {
        private static void Validate(byte[] first, byte[] second)
        {
            if (first == null)
            {
                throw new ArgumentNullException(nameof(first));
            }

            if (second == null)
            {
                throw new ArgumentNullException(nameof(second));
            }

            if (first.Length != second.Length)
            {
                throw new ArgumentException("Mip arrays must have equal lengths.");
            }
        }

        /// <summary>Computes the XOR delta between parent and child mip byte arrays.</summary>
        public static byte[] Delta(byte[] parentMip, byte[] childMip)
        {
            Validate(parentMip, childMip);
            byte[] result = new byte[parentMip.Length];
            for (int index = 0; index < parentMip.Length; index++)
            {
                result[index] = (byte)(parentMip[index] ^ childMip[index]);
            }

            return result;
        }

        /// <summary>Applies an XOR delta to a parent mip array, restoring the child array.</summary>
        public static byte[] Apply(byte[] parentMip, byte[] delta)
        {
            return Delta(parentMip, delta);
        }
    }
}
