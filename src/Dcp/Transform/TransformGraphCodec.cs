using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Objects;

namespace Dcp.Transform
{
    /// <summary>Self-describing DAG frame codec for transform pipelines.</summary>
    /// <typeparam name="THint">The framing hint type.</typeparam>
    public sealed class TransformGraphCodec<THint> : IBitStreamCodec<THint>
    {
        private static readonly byte[] Magic = new byte[] { 0x44, 0x47, 0x50, 0x48 };
        private const byte Version = 1;
        private const int MaximumNodes = 1024;

        /// <summary>Named transform node.</summary>
        public sealed class Node
        {
            /// <summary>Creates a named transform node.</summary>
            public Node(string id, IBitStreamTransform<THint> transform)
            {
                if (id == null)
                {
                    throw new ArgumentNullException(nameof(id));
                }

                if (id.Length == 0)
                {
                    throw new ArgumentException("Node id must not be empty.", nameof(id));
                }

                if (transform == null)
                {
                    throw new ArgumentNullException(nameof(transform));
                }

                if (TextCodec.EncodeUtf8(id).Length > 0xffff)
                {
                    throw new ArgumentException("Node id is too long for the graph header.", nameof(id));
                }

                Id = id;
                Transform = transform;
            }

            /// <summary>The node id.</summary>
            public string Id { get; }

            /// <summary>The node transform.</summary>
            public IBitStreamTransform<THint> Transform { get; }
        }

        private readonly IBitStreamCodec<THint> terminal;
        private readonly List<Node> nodes;

        /// <summary>Creates a graph codec from a terminal codec and node registry.</summary>
        public TransformGraphCodec(IBitStreamCodec<THint> terminal, IEnumerable<Node> nodes)
        {
            if (terminal == null)
            {
                throw new ArgumentNullException(nameof(terminal));
            }

            if (nodes == null)
            {
                throw new ArgumentNullException(nameof(nodes));
            }

            List<Node> copy = new List<Node>();
            HashSet<string> ids = new HashSet<string>();
            foreach (Node node in nodes)
            {
                if (node == null)
                {
                    throw new ArgumentNullException(nameof(nodes), "Graph node must not be null.");
                }

                if (!ids.Add(node.Id))
                {
                    throw new ArgumentException("Duplicate graph node id: " + node.Id, nameof(nodes));
                }

                copy.Add(node);
                if (copy.Count > MaximumNodes)
                {
                    throw new ArgumentException("Graph node count exceeds maximum: " + MaximumNodes, nameof(nodes));
                }
            }

            this.terminal = terminal;
            this.nodes = copy;
        }

        /// <summary>The number of registered graph nodes.</summary>
        public int NodeCount
        {
            get { return nodes.Count; }
        }

        /// <inheritdoc />
        public void EncodeTo(IBitOutputStream output, IBitInputStream input, THint hint)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            WriteHeader(output);
            ChainedBitStreamCodec<THint> chain = new ChainedBitStreamCodec<THint>(terminal, NodeTransforms(nodes));
            chain.EncodeTo(output, input, hint);
        }

        /// <inheritdoc />
        public void DecodeFrom(IBitInputStream input, IBitOutputStream output, THint hint)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            List<Node> decodedNodes = ReadHeader(input);
            ChainedBitStreamCodec<THint> chain = new ChainedBitStreamCodec<THint>(terminal, NodeTransforms(decodedNodes));
            chain.DecodeFrom(input, output, hint);
        }

        private static void WriteUnsignedShort(IBitOutputStream output, int value)
        {
            output.WriteByte((byte)((value >> 8) & 0xff));
            output.WriteByte((byte)(value & 0xff));
        }

        private static int ReadUnsignedShort(IBitInputStream input)
        {
            return (input.ReadByte() << 8) | input.ReadByte();
        }

        private void WriteHeader(IBitOutputStream output)
        {
            output.WriteBytes(Magic, 0, Magic.Length);
            output.WriteByte(Version);
            WriteUnsignedShort(output, nodes.Count);
            WriteUnsignedShort(output, Math.Max(0, nodes.Count - 1));
            for (int index = 0; index < nodes.Count; index++)
            {
                byte[] idBytes = TextCodec.EncodeUtf8(nodes[index].Id);
                WriteUnsignedShort(output, idBytes.Length);
                output.WriteBytes(idBytes, 0, idBytes.Length);
            }

            for (int index = 0; index + 1 < nodes.Count; index++)
            {
                WriteUnsignedShort(output, index);
                WriteUnsignedShort(output, index + 1);
            }
        }

        private List<Node> ReadHeader(IBitInputStream input)
        {
            byte[] magic = new byte[Magic.Length];
            input.ReadBytes(magic, 0, magic.Length);
            for (int index = 0; index < Magic.Length; index++)
            {
                if (magic[index] != Magic[index])
                {
                    throw new InvalidDataException("Invalid transform graph magic.");
                }
            }

            int version = input.ReadByte();
            if (version != Version)
            {
                throw new InvalidDataException("Unsupported transform graph version: " + version);
            }

            int nodeCount = ReadUnsignedShort(input);
            if (nodeCount < 0 || nodeCount > MaximumNodes)
            {
                throw new InvalidDataException("Transform graph node count out of range: " + nodeCount);
            }

            int edgeCount = ReadUnsignedShort(input);
            int expectedEdges = nodeCount == 0 ? 0 : nodeCount - 1;
            if (edgeCount != expectedEdges)
            {
                throw new InvalidDataException("Transform graph must contain " + expectedEdges + " edges for " + nodeCount + " nodes. Edges: " + edgeCount);
            }

            if (nodeCount == 0)
            {
                return new List<Node>();
            }

            List<string> ids = new List<string>(nodeCount);
            for (int index = 0; index < nodeCount; index++)
            {
                int idLength = ReadUnsignedShort(input);
                if (idLength <= 0)
                {
                    throw new InvalidDataException("Transform graph node id is empty.");
                }

                byte[] idBytes = new byte[idLength];
                input.ReadBytes(idBytes, 0, idLength);
                string id = TextCodec.DecodeUtf8(idBytes);
                if (ids.Contains(id))
                {
                    throw new InvalidDataException("Duplicate transform graph node id: " + id);
                }

                ids.Add(id);
            }

            int[] next = new int[nodeCount];
            int[] inDegree = new int[nodeCount];
            for (int index = 0; index < nodeCount; index++)
            {
                next[index] = -1;
            }

            for (int index = 0; index < edgeCount; index++)
            {
                int from = ReadUnsignedShort(input);
                int to = ReadUnsignedShort(input);
                if (from < 0 || from >= nodeCount || to < 0 || to >= nodeCount || from == to)
                {
                    throw new InvalidDataException("Transform graph edge index is invalid.");
                }

                if (next[from] != -1)
                {
                    throw new InvalidDataException("Transform graph node has multiple outgoing edges.");
                }

                next[from] = to;
                inDegree[to]++;
                if (inDegree[to] > 1)
                {
                    throw new InvalidDataException("Transform graph node has multiple incoming edges.");
                }
            }

            int start = -1;
            for (int index = 0; index < nodeCount; index++)
            {
                if (inDegree[index] == 0)
                {
                    if (start != -1)
                    {
                        throw new InvalidDataException("Transform graph is disconnected.");
                    }

                    start = index;
                }
            }

            if (start == -1)
            {
                throw new InvalidDataException("Transform graph has no start node.");
            }

            bool[] visited = new bool[nodeCount];
            List<Node> ordered = new List<Node>(nodeCount);
            int current = start;
            for (int index = 0; index < nodeCount; index++)
            {
                if (current < 0 || current >= nodeCount || visited[current])
                {
                    throw new InvalidDataException("Transform graph is not a single acyclic path.");
                }

                visited[current] = true;
                Node node = FindNodeById(ids[current]);
                if (node == null)
                {
                    throw new InvalidDataException("Decoder registry does not contain transform node id: " + ids[current]);
                }

                ordered.Add(node);
                current = next[current];
            }

            if (current != -1)
            {
                throw new InvalidDataException("Transform graph does not terminate at one node.");
            }

            return ordered;
        }

        private Node FindNodeById(string id)
        {
            for (int index = 0; index < nodes.Count; index++)
            {
                if (nodes[index].Id == id)
                {
                    return nodes[index];
                }
            }

            return null;
        }

        private static IBitStreamTransform<THint>[] NodeTransforms(IList<Node> source)
        {
            IBitStreamTransform<THint>[] result = new IBitStreamTransform<THint>[source.Count];
            for (int index = 0; index < source.Count; index++)
            {
                result[index] = source[index].Transform;
            }

            return result;
        }
    }
}
