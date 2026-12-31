using System;
using System.Collections.Generic;

namespace Dcp.Specialized
{
    /// <summary>Event-camera quadtree grouping with per-block timestamp-delta compression.</summary>
    public static class EventCameraQuadtree
    {
        /// <summary>Groups events into quadtree blocks and encodes timestamps as per-block deltas.</summary>
        public static Result Encode(Event[] events, int width, int height, int minimumBlockSize, int maximumBlockSize)
        {
            if (events == null)
            {
                throw new ArgumentNullException(nameof(events));
            }

            for (int index = 0; index < events.Length; index++)
            {
                Event eventValue = events[index];
                if (eventValue == null)
                {
                    throw new ArgumentException("Event must not be null.", nameof(events));
                }

                if (eventValue.X < 0 || eventValue.X >= width || eventValue.Y < 0 || eventValue.Y >= height)
                {
                    throw new ArgumentException("Event coordinates are outside the sensor.", nameof(events));
                }
            }

            Quadtree.Block[] blocks = Quadtree.Partition(
                width,
                height,
                minimumBlockSize,
                maximumBlockSize,
                delegate (Quadtree.Block block)
                {
                    return ContainsEvent(events, block);
                });

            List<Event>[] assigned = new List<Event>[blocks.Length];
            for (int index = 0; index < blocks.Length; index++)
            {
                assigned[index] = new List<Event>();
            }

            for (int index = 0; index < events.Length; index++)
            {
                Event eventValue = events[index];
                int blockIndex = FindBlock(blocks, eventValue.X, eventValue.Y);
                if (blockIndex < 0)
                {
                    throw new ArgumentException("No quadtree block contains an event.", nameof(events));
                }

                assigned[blockIndex].Add(eventValue);
            }

            int[] blockX = new int[blocks.Length];
            int[] blockY = new int[blocks.Length];
            int[] blockSize = new int[blocks.Length];
            int[] counts = new int[blocks.Length];
            int[] firstTimestamps = new int[blocks.Length];
            List<int> eventX = new List<int>();
            List<int> eventY = new List<int>();
            List<int> deltas = new List<int>();
            List<bool> polarities = new List<bool>();
            for (int block = 0; block < blocks.Length; block++)
            {
                Quadtree.Block definition = blocks[block];
                blockX[block] = definition.X;
                blockY[block] = definition.Y;
                blockSize[block] = definition.Size;
                List<Event> blockEvents = assigned[block];
                SortByTimestamp(blockEvents);
                counts[block] = blockEvents.Count;
                if (blockEvents.Count == 0)
                {
                    continue;
                }

                firstTimestamps[block] = blockEvents[0].Timestamp;
                int previous = 0;
                for (int index = 0; index < blockEvents.Count; index++)
                {
                    Event eventValue = blockEvents[index];
                    eventX.Add(eventValue.X);
                    eventY.Add(eventValue.Y);
                    deltas.Add(eventValue.Timestamp - previous);
                    polarities.Add(eventValue.Polarity);
                    previous = eventValue.Timestamp;
                }
            }

            return new Result(
                width,
                height,
                minimumBlockSize,
                maximumBlockSize,
                blockX,
                blockY,
                blockSize,
                counts,
                firstTimestamps,
                eventX.ToArray(),
                eventY.ToArray(),
                deltas.ToArray(),
                polarities.ToArray());
        }

        /// <summary>Reconstructs block-grouped events from an encoded result.</summary>
        public static Event[] Decode(Result result)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            int[] blockCounts = result.BlockEventCounts();
            int[] deltas = result.TimestampDeltas();
            int[] xs = result.EventX();
            int[] ys = result.EventY();
            bool[] polarities = result.Polarity();
            List<Event> events = new List<Event>();
            int read = 0;
            for (int block = 0; block < result.BlockCount; block++)
            {
                int timestamp = 0;
                for (int index = 0; index < blockCounts[block]; index++)
                {
                    timestamp += deltas[read];
                    events.Add(new Event(xs[read], ys[read], timestamp, polarities[read]));
                    read++;
                }
            }

            return events.ToArray();
        }

        private static bool ContainsEvent(Event[] events, Quadtree.Block block)
        {
            for (int index = 0; index < events.Length; index++)
            {
                Event eventValue = events[index];
                if (eventValue.X >= block.X &&
                    eventValue.X < block.X + block.Size &&
                    eventValue.Y >= block.Y &&
                    eventValue.Y < block.Y + block.Size)
                {
                    return true;
                }
            }

            return false;
        }

        private static int FindBlock(Quadtree.Block[] blocks, int x, int y)
        {
            for (int index = 0; index < blocks.Length; index++)
            {
                Quadtree.Block block = blocks[index];
                if (x >= block.X && x < block.X + block.Size &&
                    y >= block.Y && y < block.Y + block.Size)
                {
                    return index;
                }
            }

            return -1;
        }

        private static void SortByTimestamp(List<Event> events)
        {
            for (int index = 1; index < events.Count; index++)
            {
                Event current = events[index];
                int position = index - 1;
                while (position >= 0 && events[position].Timestamp > current.Timestamp)
                {
                    events[position + 1] = events[position];
                    position--;
                }

                events[position + 1] = current;
            }
        }

        /// <summary>Immutable event-camera sample.</summary>
        public sealed class Event
        {
            /// <summary>Creates an event-camera sample.</summary>
            public Event(int x, int y, int timestamp, bool polarity)
            {
                X = x;
                Y = y;
                Timestamp = timestamp;
                Polarity = polarity;
            }

            /// <summary>The pixel x coordinate.</summary>
            public int X { get; private set; }

            /// <summary>The pixel y coordinate.</summary>
            public int Y { get; private set; }

            /// <summary>The event timestamp.</summary>
            public int Timestamp { get; private set; }

            /// <summary>The event polarity.</summary>
            public bool Polarity { get; private set; }
        }

        /// <summary>Immutable quadtree-grouped event stream.</summary>
        public sealed class Result
        {
            private readonly int widthValue;
            private readonly int heightValue;
            private readonly int minimumBlockSizeValue;
            private readonly int maximumBlockSizeValue;
            private readonly int[] blockXValues;
            private readonly int[] blockYValues;
            private readonly int[] blockSizeValues;
            private readonly int[] blockEventCountValues;
            private readonly int[] blockFirstTimestampValues;
            private readonly int[] eventXValues;
            private readonly int[] eventYValues;
            private readonly int[] timestampDeltaValues;
            private readonly bool[] polarityValues;

            /// <summary>Creates an immutable encoded event stream.</summary>
            public Result(
                int width,
                int height,
                int minimumBlockSize,
                int maximumBlockSize,
                int[] blockX,
                int[] blockY,
                int[] blockSize,
                int[] blockEventCounts,
                int[] blockFirstTimestamp,
                int[] eventX,
                int[] eventY,
                int[] timestampDeltas,
                bool[] polarity)
            {
                widthValue = width;
                heightValue = height;
                minimumBlockSizeValue = minimumBlockSize;
                maximumBlockSizeValue = maximumBlockSize;
                blockXValues = CopyNumbers(blockX, "blockX");
                blockYValues = CopyNumbers(blockY, "blockY");
                blockSizeValues = CopyNumbers(blockSize, "blockSize");
                blockEventCountValues = CopyNumbers(blockEventCounts, "blockEventCounts");
                blockFirstTimestampValues = CopyNumbers(blockFirstTimestamp, "blockFirstTimestamp");
                eventXValues = CopyNumbers(eventX, "eventX");
                eventYValues = CopyNumbers(eventY, "eventY");
                timestampDeltaValues = CopyNumbers(timestampDeltas, "timestampDeltas");
                if (polarity == null)
                {
                    throw new ArgumentNullException(nameof(polarity));
                }

                polarityValues = new bool[polarity.Length];
                Array.Copy(polarity, polarityValues, polarity.Length);
            }

            /// <summary>The sensor width.</summary>
            public int Width { get { return widthValue; } }

            /// <summary>The sensor height.</summary>
            public int Height { get { return heightValue; } }

            /// <summary>The minimum block size.</summary>
            public int MinimumBlockSize { get { return minimumBlockSizeValue; } }

            /// <summary>The maximum block size.</summary>
            public int MaximumBlockSize { get { return maximumBlockSizeValue; } }

            /// <summary>The number of quadtree blocks.</summary>
            public int BlockCount { get { return blockXValues.Length; } }

            /// <summary>The number of encoded events.</summary>
            public int EventCount { get { return eventXValues.Length; } }

            /// <summary>Returns a copy of block x coordinates.</summary>
            public int[] BlockX() { return Copy(blockXValues); }

            /// <summary>Returns a copy of block y coordinates.</summary>
            public int[] BlockY() { return Copy(blockYValues); }

            /// <summary>Returns a copy of block sizes.</summary>
            public int[] BlockSize() { return Copy(blockSizeValues); }

            /// <summary>Returns a copy of per-block event counts.</summary>
            public int[] BlockEventCounts() { return Copy(blockEventCountValues); }

            /// <summary>Returns a copy of per-block first timestamps.</summary>
            public int[] BlockFirstTimestamp() { return Copy(blockFirstTimestampValues); }

            /// <summary>Returns a copy of event x coordinates.</summary>
            public int[] EventX() { return Copy(eventXValues); }

            /// <summary>Returns a copy of event y coordinates.</summary>
            public int[] EventY() { return Copy(eventYValues); }

            /// <summary>Returns a copy of per-event timestamp deltas.</summary>
            public int[] TimestampDeltas() { return Copy(timestampDeltaValues); }

            /// <summary>Returns a copy of event polarities.</summary>
            public bool[] Polarity()
            {
                bool[] copy = new bool[polarityValues.Length];
                Array.Copy(polarityValues, copy, polarityValues.Length);
                return copy;
            }

            private static int[] CopyNumbers(int[] source, string parameterName)
            {
                if (source == null)
                {
                    throw new ArgumentNullException(parameterName);
                }

                return Copy(source);
            }

            private static int[] Copy(int[] source)
            {
                int[] copy = new int[source.Length];
                Array.Copy(source, copy, source.Length);
                return copy;
            }
        }
    }
}
