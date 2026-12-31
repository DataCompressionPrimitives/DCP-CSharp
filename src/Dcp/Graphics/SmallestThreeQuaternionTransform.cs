using Dcp.IO;
using Dcp.Transform;

namespace Dcp.Graphics
{
    /// <summary>Streaming transform between float quaternions and smallest-three packed integers.</summary>
    public sealed class SmallestThreeQuaternionTransform : IBitStreamTransform<long?>
    {
        /// <summary>Creates the transform.</summary>
        public SmallestThreeQuaternionTransform()
        {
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
                double w = GraphicsTransformStreamSupport.ReadFloat(input);
                GraphicsTransformStreamSupport.WriteInt(
                    output,
                    SmallestThreeQuaternion.Pack(x, y, z, w));
            }
        }

        /// <inheritdoc />
        public void Inverse(IBitOutputStream output, IBitInputStream input, long? hint)
        {
            int count = GraphicsTransformStreamSupport.CheckedCount(hint, output, input);
            for (int index = 0; index < count; index++)
            {
                int packed = GraphicsTransformStreamSupport.ReadInt(input);
                double[] quaternion = SmallestThreeQuaternion.Unpack(packed);
                for (int component = 0; component < quaternion.Length; component++)
                {
                    GraphicsTransformStreamSupport.WriteFloat(output, quaternion[component]);
                }
            }
        }
    }
}
