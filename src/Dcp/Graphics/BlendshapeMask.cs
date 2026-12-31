using System;

namespace Dcp.Graphics
{
    /// <summary>Mutual-exclusion validation and enforcement for blendshape bitmasks.</summary>
    public static class BlendshapeMask
    {
        private const int MaskBits = 32;
        private const int MaximumBlendshapeCount = MaskBits - 1;

        private static void Validate(int mask, int[][] exclusiveGroups)
        {
            if (mask < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(mask), "Mask must be non-negative.");
            }

            if (exclusiveGroups == null)
            {
                throw new ArgumentNullException(nameof(exclusiveGroups));
            }

            for (int groupIndex = 0; groupIndex < exclusiveGroups.Length; groupIndex++)
            {
                int[] group = exclusiveGroups[groupIndex];
                if (group == null || group.Length == 0)
                {
                    throw new ArgumentException("Exclusive group must be non-empty.", nameof(exclusiveGroups));
                }

                bool[] seen = new bool[MaximumBlendshapeCount];
                for (int index = 0; index < group.Length; index++)
                {
                    int blendshapeIndex = group[index];
                    if (blendshapeIndex < 0 || blendshapeIndex >= MaximumBlendshapeCount)
                    {
                        throw new ArgumentOutOfRangeException(
                            nameof(exclusiveGroups),
                            "Blendshape index out of range: " + blendshapeIndex);
                    }

                    if (seen[blendshapeIndex])
                    {
                        throw new ArgumentException(
                            "Duplicate index in exclusive group: " + blendshapeIndex,
                            nameof(exclusiveGroups));
                    }

                    seen[blendshapeIndex] = true;
                }
            }
        }

        /// <summary>Reports whether no mutual-exclusion group has more than one active blendshape.</summary>
        public static bool IsValid(int mask, int[][] exclusiveGroups)
        {
            Validate(mask, exclusiveGroups);
            for (int groupIndex = 0; groupIndex < exclusiveGroups.Length; groupIndex++)
            {
                int[] group = exclusiveGroups[groupIndex];
                int active = 0;
                for (int index = 0; index < group.Length; index++)
                {
                    if ((mask & (1 << group[index])) != 0)
                    {
                        active++;
                    }
                }

                if (active > 1)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Clears conflicting higher-index blendshapes within each mutual-exclusion group.</summary>
        public static int Enforce(int mask, int[][] exclusiveGroups)
        {
            Validate(mask, exclusiveGroups);
            int result = mask;
            for (int groupIndex = 0; groupIndex < exclusiveGroups.Length; groupIndex++)
            {
                int[] group = exclusiveGroups[groupIndex];
                int selected = -1;
                for (int index = 0; index < group.Length; index++)
                {
                    int blendshapeIndex = group[index];
                    if ((result & (1 << blendshapeIndex)) != 0)
                    {
                        if (selected == -1)
                        {
                            selected = blendshapeIndex;
                        }
                        else
                        {
                            result &= ~(1 << blendshapeIndex);
                        }
                    }
                }
            }

            return result;
        }

        /// <summary>Combines two masks and enforces mutual exclusion within each group.</summary>
        public static int Combine(int firstMask, int secondMask, int[][] exclusiveGroups)
        {
            if (firstMask < 0 || secondMask < 0)
            {
                throw new ArgumentException("Masks must be non-negative.");
            }

            return Enforce(firstMask | secondMask, exclusiveGroups);
        }
    }
}
