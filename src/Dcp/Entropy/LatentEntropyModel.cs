namespace Dcp.Entropy
{
    /// <summary>Minimal entropy-model interface for quantized latent residuals.</summary>
    public interface LatentEntropyModel
    {
        /// <summary>Returns the number of symbols supported by the model.</summary>
        int AlphabetSize();

        /// <summary>Returns the unnormalized probability of a symbol.</summary>
        double Probability(int symbol);
    }
}
