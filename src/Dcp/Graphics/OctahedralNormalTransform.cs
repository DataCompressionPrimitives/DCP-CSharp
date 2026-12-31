using System;
using Dcp.IO;
using Dcp.Transform;

namespace Dcp.Graphics
{
    /// <summary>Streaming transform between float unit normals and packed octahedral coordinates.</summary>
    public sealed class OctahedralNormalTransform : IBitStreamTransform<long?>
    {
        private readonly int bitsPerComponent;

        /// <summary>Creates a transform using the supplied component bit count.</summary>
        public OctahedralNormalTransform(int bitsPerComponent)
        {
            if (bitsPerComponent < OctahedralNormal.MinimumBits
                || bitsPerComponent > OctahedralNormal.MaximumBits)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(bitsPerComponent),
                    "Octahedral bits must be in range "
                        + OctahedralNormal.MinimumBits
                        + "-"
                        + OctahedralNormal.MaximumBits
                        + ": "
                        + bitsPerComponent);
            }

            this.bitsPerComponent = bitsPerComponent;
        }

        /// <summary>Creates a transform using the default component bit count.</summary>
        public OctahedralNormalTransform()
            : this(OctahedralNormal.DefaultBits)
        {
        }

        /// <summary>Returns the configured number of bits per component.</summary>
        public int BitsPerComponent
        {
            get { return bitsPerComponent; }
        }

        /// <inheritdoc />
        public void Forward(IBitOutputStream output, IBitInputStream input, long? hint)
        {
            int count = GraphicsTransformStreamSupport.CheckedCount(hint, output, input);
            for (int index = 0; index < count; index++)
            {
                double x = GraphicsTransformStreamSupport.ReadFloat(input);
                double y = GraphicsTransformStreamSupport.ReadFloat(input);
                double z = GraphicsTransformStreamSupport.ReadFloat(input);
                GraphicsTransformStreamSupport.WriteInt(
                    output,
                    OctahedralNormal.Pack(x, y, z, bitsPerComponent));
            }
        }

        /// <inheritdoc />
        public void Inverse(IBitOutputStream output, IBitInputStream input, long? hint)
        {
            int count = GraphicsTransformStreamSupport.CheckedCount(hint, output, input);
            for (int index = 0; index < count; index++)
            {
                int packed = GraphicsTransformStreamSupport.ReadInt(input);
                double[] normal = OctahedralNormal.Unpack(packed, bitsPerComponent);
                for (int component = 0; component < normal.Length; component++)
                {
                    GraphicsTransformStreamSupport.WriteFloat(output, normal[component]);
                }
            }
        }
    }
}
