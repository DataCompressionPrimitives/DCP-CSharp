using Dcp.IO;

namespace Dcp.Transform
{
    /// <summary>Invertible bit-stream pre-/post-filter stage.</summary>
    /// <typeparam name="THint">The framing hint type.</typeparam>
    public interface IBitStreamTransform<in THint>
    {
        /// <summary>Transforms input into output.</summary>
        void Forward(IBitOutputStream output, IBitInputStream input, THint hint);

        /// <summary>Restores the original stream from transformed input.</summary>
        void Inverse(IBitOutputStream output, IBitInputStream input, THint hint);
    }
}
