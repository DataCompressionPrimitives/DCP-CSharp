using Dcp.IO;

namespace Dcp.Bits
{
    /// <summary>
    /// Contract for values serialized to and from DCP bit streams.
    /// </summary>
    /// <typeparam name="T">The concrete serializable type.</typeparam>
    public interface IBitStreamSerializable<T>
    {
        /// <summary>Reads a value from the input stream.</summary>
        T ReadFrom(IBitInputStream input);

        /// <summary>Writes the value to the output stream.</summary>
        void WriteTo(IBitOutputStream output);
    }

    /// <summary>
    /// Streaming codec between a bit input stream and a bit output stream.
    /// </summary>
    /// <typeparam name="THint">The framing hint type.</typeparam>
    public interface IBitStreamCodec<in THint>
    {
        /// <summary>Encodes values from the input stream into the output stream.</summary>
        void EncodeTo(IBitOutputStream output, IBitInputStream input, THint hint);

        /// <summary>Decodes values from the input stream into the output stream.</summary>
        void DecodeFrom(IBitInputStream input, IBitOutputStream output, THint hint);
    }

    /// <summary>
    /// Marker for codecs that buffer their input while encoding.
    /// </summary>
    public interface IBufferingBitStreamCodec
    {
        /// <summary>Returns true when the codec buffers input while encoding.</summary>
        bool IsBufferingCodec { get; }
    }

    /// <summary>
    /// Byte-oriented convenience contract implemented by codecs.
    /// </summary>
    public interface IByteCodec
    {
        /// <summary>Encodes bytes, defaulting the hint to the input length when null.</summary>
        byte[] Encode(byte[] data, long? hint = null);

        /// <summary>Decodes bytes using the optional original-length hint.</summary>
        byte[] Decode(byte[] data, long? hint = null);
    }
}
