namespace Dcp.Codecs
{
    /// <summary>Generic token trie in the codec namespace, sharing the symbol trie implementation.</summary>
    /// <typeparam name="T">The token type.</typeparam>
    public sealed class Trie<T> : Dcp.Symbols.Trie<T>
    {
    }
}
