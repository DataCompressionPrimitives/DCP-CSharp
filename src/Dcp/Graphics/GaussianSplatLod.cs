using System;

namespace Dcp.Graphics
{
    /// <summary>3D Gaussian splat LOD clustering with Morton ordering and position residuals.</summary>
    public static class GaussianSplatLod
    {
        private const int SpatialComponents = 3;

        private static int Quantize(double value, double minimum, double maximum, int maximumCoordinate)
        {
            double span = GraphicsSupport.ToFloat32(maximum - minimum);
            if (span == 0.0)
            {
                return 0;
            }

            double numerator = GraphicsSupport.ToFloat32(value - minimum);
            double normalized = GraphicsSupport.ToFloat32(numerator / span);
            double scaled = GraphicsSupport.ToFloat32(normalized * maximumCoordinate);
            double rounded = GraphicsSupport.JavaRound(scaled);
            if (rounded < 0.0)
            {
                return 0;
            }

            if (rounded > maximumCoordinate)
            {
                return maximumCoordinate;
            }

            return (int)rounded;
        }

        /// <summary>Sorts splats by Morton code over their quantized position bounds.</summary>
        public static Splat[] SortByMorton(Splat[] splats)
        {
            if (splats == null)
            {
                throw new ArgumentNullException(nameof(splats));
            }

            if (splats.Length == 0)
            {
                return new Splat[0];
            }

            for (int index = 0; index < splats.Length; index++)
            {
                if (splats[index] == null)
                {
                    throw new ArgumentException("Splat must not be null.", nameof(splats));
                }
            }

            double[] minimum = new double[]
            {
                double.PositiveInfinity,
                double.PositiveInfinity,
                double.PositiveInfinity
            };
            double[] maximum = new double[]
            {
                double.NegativeInfinity,
                double.NegativeInfinity,
                double.NegativeInfinity
            };
            for (int index = 0; index < splats.Length; index++)
            {
                double[] position = splats[index].Position();
                for (int axis = 0; axis < SpatialComponents; axis++)
                {
                    minimum[axis] = Math.Min(minimum[axis], position[axis]);
                    maximum[axis] = Math.Max(maximum[axis], position[axis]);
                }
            }

            int[] x = new int[splats.Length];
            int[] y = new int[splats.Length];
            int[] z = new int[splats.Length];
            int maximumCoordinate = (1 << Morton3D.BitsPerCoordinate) - 1;
            for (int index = 0; index < splats.Length; index++)
            {
                double[] position = splats[index].Position();
                x[index] = Quantize(position[0], minimum[0], maximum[0], maximumCoordinate);
                y[index] = Quantize(position[1], minimum[1], maximum[1], maximumCoordinate);
                z[index] = Quantize(position[2], minimum[2], maximum[2], maximumCoordinate);
            }

            int[] order = Morton3D.SortOrder(x, y, z);
            Splat[] sorted = new Splat[order.Length];
            for (int index = 0; index < order.Length; index++)
            {
                sorted[index] = splats[order[index]];
            }

            return sorted;
        }

        /// <summary>Builds LOD clusters of at most clusterSize Morton-sorted splats.</summary>
        public static Cluster[] BuildClusters(Splat[] splats, int clusterSize)
        {
            if (splats == null)
            {
                throw new ArgumentNullException(nameof(splats));
            }

            if (clusterSize <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(clusterSize),
                    "Cluster size must be positive: " + clusterSize);
            }

            if (splats.Length == 0)
            {
                return new Cluster[0];
            }

            Splat[] sorted = SortByMorton(splats);
            int clusterCount = ((sorted.Length - 1) / clusterSize) + 1;
            Cluster[] clusters = new Cluster[clusterCount];
            int clusterIndex = 0;
            for (int start = 0; start < sorted.Length; start += clusterSize)
            {
                int end = Math.Min(sorted.Length, start + clusterSize);
                clusters[clusterIndex] = BuildCluster(sorted, start, end);
                clusterIndex++;
            }

            return clusters;
        }

        private static Cluster BuildCluster(Splat[] sorted, int start, int end)
        {
            int count = end - start;
            double[] position = new double[] { 0.0, 0.0, 0.0 };
            double[] scale = new double[] { 0.0, 0.0, 0.0 };
            double opacity = 0.0;
            int harmonicCount = sorted[start].SphericalHarmonics().Length;
            double[] harmonics = new double[harmonicCount];
            for (int index = start; index < end; index++)
            {
                Splat splat = sorted[index];
                double[] splatHarmonics = splat.SphericalHarmonics();
                if (splatHarmonics.Length != harmonicCount)
                {
                    throw new ArgumentException("Splat spherical-harmonic lengths must match.");
                }

                double[] splatPosition = splat.Position();
                double[] splatScale = splat.Scale();
                for (int axis = 0; axis < SpatialComponents; axis++)
                {
                    position[axis] += splatPosition[axis];
                    scale[axis] += splatScale[axis];
                }

                opacity += splat.Opacity();
                for (int harmonic = 0; harmonic < harmonicCount; harmonic++)
                {
                    harmonics[harmonic] += splatHarmonics[harmonic];
                }
            }

            double[] parentPosition = new double[SpatialComponents];
            double[] parentScale = new double[SpatialComponents];
            double[] parentHarmonics = new double[harmonicCount];
            for (int axis = 0; axis < SpatialComponents; axis++)
            {
                parentPosition[axis] = GraphicsSupport.ToFloat32(position[axis] / count);
                parentScale[axis] = GraphicsSupport.ToFloat32(scale[axis] / count);
            }

            for (int harmonic = 0; harmonic < harmonicCount; harmonic++)
            {
                parentHarmonics[harmonic] = GraphicsSupport.ToFloat32(harmonics[harmonic] / count);
            }

            Splat parent = new Splat(
                parentPosition,
                parentScale,
                sorted[start].PackedRotation(),
                GraphicsSupport.ToFloat32(opacity / count),
                parentHarmonics);
            Splat[] children = new Splat[count];
            for (int index = 0; index < count; index++)
            {
                children[index] = sorted[start + index];
            }

            double[][] residuals = new double[count][];
            for (int index = 0; index < count; index++)
            {
                double[] childPosition = sorted[start + index].Position();
                double[] residual = new double[SpatialComponents];
                for (int axis = 0; axis < SpatialComponents; axis++)
                {
                    residual[axis] = GraphicsSupport.ToFloat32(childPosition[axis] - parentPosition[axis]);
                }

                residuals[index] = residual;
            }

            return new Cluster(parent, children, residuals);
        }

        /// <summary>Immutable Gaussian splat subset used for LOD clustering.</summary>
        public sealed class Splat
        {
            private readonly double[] positionValues;
            private readonly double[] scaleValues;
            private readonly int packedRotationValue;
            private readonly double opacityValue;
            private readonly double[] sphericalHarmonicsValues;

            /// <summary>Creates an immutable splat from defensive copies of its attributes.</summary>
            public Splat(
                double[] position,
                double[] scale,
                int packedRotation,
                double opacity,
                double[] sphericalHarmonics)
            {
                if (position == null || position.Length != SpatialComponents)
                {
                    throw new ArgumentException("Position must contain 3 components.", nameof(position));
                }

                if (scale == null || scale.Length != SpatialComponents)
                {
                    throw new ArgumentException("Scale must contain 3 components.", nameof(scale));
                }

                if (sphericalHarmonics == null)
                {
                    throw new ArgumentNullException(nameof(sphericalHarmonics));
                }

                positionValues = GraphicsSupport.CopyFloatArray(position);
                scaleValues = GraphicsSupport.CopyFloatArray(scale);
                packedRotationValue = packedRotation;
                opacityValue = GraphicsSupport.ToFloat32(opacity);
                sphericalHarmonicsValues = GraphicsSupport.CopyFloatArray(sphericalHarmonics);
            }

            /// <summary>Returns a copy of the splat position.</summary>
            public double[] Position()
            {
                return Copy(positionValues);
            }

            /// <summary>Returns a copy of the splat scale.</summary>
            public double[] Scale()
            {
                return Copy(scaleValues);
            }

            /// <summary>Returns the packed rotation bits.</summary>
            public int PackedRotation()
            {
                return packedRotationValue;
            }

            /// <summary>Returns the splat opacity.</summary>
            public double Opacity()
            {
                return opacityValue;
            }

            /// <summary>Returns a copy of the spherical-harmonic coefficients.</summary>
            public double[] SphericalHarmonics()
            {
                return Copy(sphericalHarmonicsValues);
            }

            private static double[] Copy(double[] values)
            {
                double[] copy = new double[values.Length];
                Array.Copy(values, copy, values.Length);
                return copy;
            }
        }

        /// <summary>Immutable cluster with parent proxy and exact child position residuals.</summary>
        public sealed class Cluster
        {
            private readonly Splat parentSplat;
            private readonly Splat[] childSplats;
            private readonly double[][] residuals;

            /// <summary>Creates a cluster from a parent proxy, children and position residuals.</summary>
            public Cluster(Splat parent, Splat[] children, double[][] positionResiduals)
            {
                if (parent == null)
                {
                    throw new ArgumentNullException(nameof(parent));
                }

                if (children == null)
                {
                    throw new ArgumentNullException(nameof(children));
                }

                if (positionResiduals == null)
                {
                    throw new ArgumentNullException(nameof(positionResiduals));
                }

                parentSplat = parent;
                childSplats = new Splat[children.Length];
                Array.Copy(children, childSplats, children.Length);
                residuals = new double[positionResiduals.Length][];
                for (int index = 0; index < positionResiduals.Length; index++)
                {
                    double[] row = positionResiduals[index];
                    if (row == null)
                    {
                        throw new ArgumentException("Residual rows must not be null.", nameof(positionResiduals));
                    }

                    double[] copy = new double[row.Length];
                    Array.Copy(row, copy, row.Length);
                    residuals[index] = copy;
                }
            }

            /// <summary>Returns the cluster parent proxy.</summary>
            public Splat Parent()
            {
                return parentSplat;
            }

            /// <summary>Returns the number of child splats.</summary>
            public int ChildCount()
            {
                return childSplats.Length;
            }

            /// <summary>Returns a copy of the child splat array.</summary>
            public Splat[] Children()
            {
                Splat[] copy = new Splat[childSplats.Length];
                Array.Copy(childSplats, copy, childSplats.Length);
                return copy;
            }

            /// <summary>Returns a copy of the child position residual rows.</summary>
            public double[][] PositionResiduals()
            {
                double[][] copy = new double[residuals.Length][];
                for (int index = 0; index < residuals.Length; index++)
                {
                    double[] row = new double[residuals[index].Length];
                    Array.Copy(residuals[index], row, residuals[index].Length);
                    copy[index] = row;
                }

                return copy;
            }

            /// <summary>Reconstructs exact child positions as parent position plus residual.</summary>
            public double[][] ReconstructChildPositions()
            {
                double[] parentPosition = parentSplat.Position();
                double[][] positions = new double[residuals.Length][];
                for (int index = 0; index < residuals.Length; index++)
                {
                    double[] row = new double[SpatialComponents];
                    for (int axis = 0; axis < SpatialComponents; axis++)
                    {
                        row[axis] = GraphicsSupport.ToFloat32(
                            parentPosition[axis] + residuals[index][axis]);
                    }

                    positions[index] = row;
                }

                return positions;
            }
        }
    }
}
