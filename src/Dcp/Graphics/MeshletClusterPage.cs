using System;
using System.Collections.Generic;

namespace Dcp.Graphics
{
    /// <summary>Immutable fixed-capacity meshlet page with high-water-mark local vertex indices.</summary>
    public sealed class MeshletClusterPage
    {
        private const int PositionComponents = 3;
        private const int MinimumPredictorVertices = 3;

        private readonly int id;
        private readonly int[] localIndexValues;
        private readonly double[] positionValues;
        private readonly int[] predictorValues;

        private MeshletClusterPage(
            int pageId,
            int[] localIndices,
            double[] positions,
            int[] predictors)
        {
            id = pageId;
            localIndexValues = new int[localIndices.Length];
            Array.Copy(localIndices, localIndexValues, localIndices.Length);
            positionValues = new double[positions.Length];
            Array.Copy(positions, positionValues, positions.Length);
            predictorValues = new int[predictors.Length];
            Array.Copy(predictors, predictorValues, predictors.Length);
        }

        /// <summary>Builds a meshlet page by localizing global vertex indices and positions.</summary>
        public static MeshletClusterPage Build(
            int pageId,
            int maxVertices,
            int[] globalIndices,
            double[] globalPositions)
        {
            if (pageId < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pageId), "Page id must be non-negative.");
            }

            if (maxVertices <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxVertices), "Max vertices must be positive.");
            }

            if (globalIndices == null)
            {
                throw new ArgumentNullException(nameof(globalIndices));
            }

            if (globalPositions == null)
            {
                throw new ArgumentNullException(nameof(globalPositions));
            }

            if ((globalPositions.Length % PositionComponents) != 0)
            {
                throw new ArgumentException("Global positions must contain xyz triples.", nameof(globalPositions));
            }

            int globalVertexCount = globalPositions.Length / PositionComponents;
            double[] positions = GraphicsSupport.CopyFloatArray(globalPositions);
            Dictionary<int, int> localByGlobal = new Dictionary<int, int>();
            int[] localIndices = new int[globalIndices.Length];
            double[] localPositions = new double[maxVertices * PositionComponents];
            int[] predictors = new int[globalIndices.Length];
            int localCount = 0;
            for (int index = 0; index < globalIndices.Length; index++)
            {
                int globalIndex = globalIndices[index];
                if (globalIndex < 0 || globalIndex >= globalVertexCount)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(globalIndices),
                        "Meshlet global vertex index out of range.");
                }

                int local;
                if (!localByGlobal.TryGetValue(globalIndex, out local))
                {
                    if (localCount >= maxVertices)
                    {
                        throw new ArgumentException("Meshlet page capacity exceeded.", nameof(globalIndices));
                    }

                    local = localCount;
                    localCount++;
                    localByGlobal[globalIndex] = local;
                    for (int axis = 0; axis < PositionComponents; axis++)
                    {
                        double predicted = 0.0;
                        int predictorIndex = -1;
                        if (localCount >= MinimumPredictorVertices)
                        {
                            predictorIndex = local - 1;
                            int first = Math.Max(0, local - 2) * PositionComponents;
                            int second = Math.Max(0, local - 1) * PositionComponents;
                            if (globalVertexCount > 0)
                            {
                                predicted = GraphicsSupport.ToFloat32(
                                    positions[first + axis] + positions[second + axis]);
                                int third = (Math.Max(0, local - MinimumPredictorVertices)
                                    * PositionComponents) + axis;
                                predicted = GraphicsSupport.ToFloat32(predicted - positions[third]);
                            }
                        }

                        int target = (globalIndex * PositionComponents) + axis;
                        double difference = GraphicsSupport.ToFloat32(positions[target] - predicted);
                        localPositions[(local * PositionComponents) + axis] = GraphicsSupport.ToFloat32(
                            predicted + difference);
                        predictors[index] = predictorIndex;
                    }
                }

                localIndices[index] = local;
                predictors[index] = local;
            }

            double[] usedPositions = new double[localCount * PositionComponents];
            Array.Copy(localPositions, usedPositions, usedPositions.Length);
            return new MeshletClusterPage(pageId, localIndices, usedPositions, predictors);
        }

        /// <summary>Returns the page identifier.</summary>
        public int PageId()
        {
            return id;
        }

        /// <summary>Returns the number of unique vertices in the page.</summary>
        public int VertexCount()
        {
            return positionValues.Length / PositionComponents;
        }

        /// <summary>Returns a copy of the localized index sequence.</summary>
        public int[] LocalIndices()
        {
            int[] copy = new int[localIndexValues.Length];
            Array.Copy(localIndexValues, copy, localIndexValues.Length);
            return copy;
        }

        /// <summary>Returns a copy of all local vertex positions.</summary>
        public double[] LocalPositions()
        {
            double[] copy = new double[positionValues.Length];
            Array.Copy(positionValues, copy, positionValues.Length);
            return copy;
        }

        /// <summary>Returns a copy of the per-index predictor values.</summary>
        public int[] Predictors()
        {
            int[] copy = new int[predictorValues.Length];
            Array.Copy(predictorValues, copy, predictorValues.Length);
            return copy;
        }

        /// <summary>Returns the x, y, z position of one local vertex.</summary>
        public double[] Position(int localIndex)
        {
            if (localIndex < 0 || localIndex >= VertexCount())
            {
                throw new ArgumentOutOfRangeException(
                    nameof(localIndex),
                    "Local vertex index out of range: " + localIndex);
            }

            int baseIndex = localIndex * PositionComponents;
            return new double[]
            {
                positionValues[baseIndex],
                positionValues[baseIndex + 1],
                positionValues[baseIndex + 2]
            };
        }
    }
}
