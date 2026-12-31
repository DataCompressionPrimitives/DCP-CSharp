using System;
using System.Collections;
using System.Collections.Generic;

namespace Dcp.Iterator
{
    /// <summary>Minimal iterator contract used by container iterators.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    public interface IteratorLike<T>
    {
        /// <summary>Reports whether another element is available.</summary>
        bool HasNext();

        /// <summary>Returns the next element.</summary>
        T Next();
    }

    /// <summary>An object exposing an iterator factory.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    public interface IterableLike<T>
    {
        /// <summary>Creates a fresh iterator over the source.</summary>
        IteratorLike<T> Iterator();
    }

    /// <summary>Interleaves multiple iterables in round-robin chunks of a configurable size.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    public sealed class InterleavingIterator<T> : IteratorLike<T>
    {
        private readonly List<IteratorLike<T>> iterators = new List<IteratorLike<T>>();
        private readonly int chunkSize;
        private int currentSource = -1;
        private int remainingInChunk;

        /// <summary>Creates an interleaving iterator over the supplied sources.</summary>
        public InterleavingIterator(int chunkSize, params object[] sources)
        {
            if (chunkSize < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(chunkSize), "Chunk size must be >= 1. ChunkSize: " + chunkSize);
            }

            if (sources == null)
            {
                throw new ArgumentNullException(nameof(sources));
            }

            object[] sourceList;
            if (sources.Length == 1 && sources[0] is Array &&
                (((Array)sources[0]).Length == 0 || IsSourceListElement(((Array)sources[0]).GetValue(0))))
            {
                Array nested = (Array)sources[0];
                sourceList = new object[nested.Length];
                for (int index = 0; index < nested.Length; index++)
                {
                    sourceList[index] = nested.GetValue(index);
                }
            }
            else
            {
                sourceList = sources;
            }

            for (int index = 0; index < sourceList.Length; index++)
            {
                object source = sourceList[index];
                if (source == null)
                {
                    throw new ArgumentNullException(nameof(sources), "Source must not be null.");
                }

                iterators.Add(CreateIterator(source));
            }

            this.chunkSize = chunkSize;
        }

        /// <inheritdoc />
        public bool HasNext()
        {
            return AdvanceToAvailable();
        }

        /// <inheritdoc />
        public T Next()
        {
            if (!AdvanceToAvailable())
            {
                throw new InvalidOperationException("Interleaving iterator exhausted.");
            }

            remainingInChunk--;
            return iterators[currentSource].Next();
        }

        private bool AdvanceToAvailable()
        {
            if (iterators.Count == 0)
            {
                return false;
            }

            if (remainingInChunk > 0 && iterators[currentSource].HasNext())
            {
                return true;
            }

            for (int attempt = 0; attempt < iterators.Count; attempt++)
            {
                currentSource = (currentSource + 1) % iterators.Count;
                if (iterators[currentSource].HasNext())
                {
                    remainingInChunk = chunkSize;
                    return true;
                }
            }

            return false;
        }

        private static bool IsSourceListElement(object value)
        {
            if (value == null)
            {
                return false;
            }

            if (value is Array)
            {
                return true;
            }

            if (value is string)
            {
                return false;
            }

            return value is IterableLike<T> || value is IteratorLike<T> || value is IEnumerable;
        }

        private static IteratorLike<T> CreateIterator(object source)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source), "Source must not be null.");
            }

            IterableLike<T> iterable = source as IterableLike<T>;
            if (iterable != null)
            {
                IteratorLike<T> created = iterable.Iterator();
                if (created == null)
                {
                    throw new ArgumentException("Source iterator must not be null.", nameof(source));
                }

                return created;
            }

            IteratorLike<T> iterator = source as IteratorLike<T>;
            if (iterator != null)
            {
                return iterator;
            }

            string text = source as string;
            if (text != null)
            {
                return new StringIterator(text);
            }

            IEnumerable<T> generic = source as IEnumerable<T>;
            if (generic != null)
            {
                return new EnumerableIterator<T>(generic);
            }

            IEnumerable nonGeneric = source as IEnumerable;
            if (nonGeneric != null)
            {
                return new NonGenericEnumerableIterator<T>(nonGeneric);
            }

            throw new ArgumentException("Source is not iterable.", nameof(source));
        }

        private sealed class EnumerableIterator<U> : IteratorLike<U>
        {
            private readonly IEnumerator<U> enumerator;
            private bool prepared;
            private bool available;

            public EnumerableIterator(IEnumerable<U> source)
            {
                enumerator = source.GetEnumerator();
            }

            public bool HasNext()
            {
                if (!prepared)
                {
                    available = enumerator.MoveNext();
                    prepared = true;
                }

                return available;
            }

            public U Next()
            {
                if (!HasNext())
                {
                    throw new InvalidOperationException("Source iterator exhausted.");
                }

                prepared = false;
                return enumerator.Current;
            }
        }

        private sealed class NonGenericEnumerableIterator<U> : IteratorLike<U>
        {
            private readonly IEnumerator enumerator;
            private bool prepared;
            private bool available;

            public NonGenericEnumerableIterator(IEnumerable source)
            {
                enumerator = source.GetEnumerator();
            }

            public bool HasNext()
            {
                if (!prepared)
                {
                    available = enumerator.MoveNext();
                    prepared = true;
                }

                return available;
            }

            public U Next()
            {
                if (!HasNext())
                {
                    throw new InvalidOperationException("Source iterator exhausted.");
                }

                prepared = false;
                return (U)enumerator.Current;
            }
        }

        private sealed class StringIterator : IteratorLike<T>
        {
            private readonly string text;
            private int position;

            public StringIterator(string text)
            {
                this.text = text;
            }

            public bool HasNext()
            {
                return position < text.Length;
            }

            public T Next()
            {
                if (position >= text.Length)
                {
                    throw new InvalidOperationException("Source iterator exhausted.");
                }

                return (T)(object)text[position++];
            }
        }
    }
}
