using System;
using System.Collections.Generic;

namespace Dcp.Specialized
{
    /// <summary>Generic square quadtree partitioner for image/video block layouts.</summary>
    public static class Quadtree
    {
        /// <summary>Partitions an image into square blocks, splitting blocks accepted by the predicate.</summary>
        public static Block[] Partition(int width, int height, int minimumBlockSize, int maximumBlockSize, Func<Block, bool> splitPredicate)
        {
            if (width <= 0 || height <= 0 || minimumBlockSize < 1 || maximumBlockSize < minimumBlockSize)
            {
                throw new ArgumentException("Invalid quadtree dimensions.");
            }

            if (!IsPowerOfTwo(minimumBlockSize) || !IsPowerOfTwo(maximumBlockSize))
            {
                throw new ArgumentException("Quadtree block sizes must be powers of two.");
            }

            if (width % maximumBlockSize != 0 || height % maximumBlockSize != 0 || maximumBlockSize % minimumBlockSize != 0)
            {
                throw new ArgumentException("Quadtree image dimensions must align to block sizes.");
            }

            if (splitPredicate == null)
            {
                throw new ArgumentNullException(nameof(splitPredicate));
            }

            List<Block> blocks = new List<Block>();
            for (int y = 0; y < height; y += maximumBlockSize)
            {
                for (int x = 0; x < width; x += maximumBlockSize)
                {
                    Split(new Block(x, y, maximumBlockSize), minimumBlockSize, splitPredicate, blocks);
                }
            }

            return blocks.ToArray();
        }

        private static void Split(Block block, int minimumBlockSize, Func<Block, bool> splitPredicate, List<Block> blocks)
        {
            if (block.Size > minimumBlockSize && splitPredicate(block))
            {
                int half = block.Size / 2;
                Split(new Block(block.X, block.Y, half), minimumBlockSize, splitPredicate, blocks);
                Split(new Block(block.X + half, block.Y, half), minimumBlockSize, splitPredicate, blocks);
                Split(new Block(block.X, block.Y + half, half), minimumBlockSize, splitPredicate, blocks);
                Split(new Block(block.X + half, block.Y + half, half), minimumBlockSize, splitPredicate, blocks);
            }
            else
            {
                blocks.Add(block);
            }
        }

        private static bool IsPowerOfTwo(int value)
        {
            return value > 0 && (value & (value - 1)) == 0;
        }

        /// <summary>Square block descriptor in pixel coordinates.</summary>
        public sealed class Block
        {
            /// <summary>Creates a square block descriptor.</summary>
            public Block(int x, int y, int size)
            {
                X = x;
                Y = y;
                Size = size;
            }

            /// <summary>The left pixel coordinate.</summary>
            public int X { get; private set; }

            /// <summary>The top pixel coordinate.</summary>
            public int Y { get; private set; }

            /// <summary>The block width and height in pixels.</summary>
            public int Size { get; private set; }
        }
    }
}
