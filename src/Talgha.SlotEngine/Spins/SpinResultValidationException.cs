namespace Talgha.SlotEngine.Spins;

/// <summary>Invalid result evidence, independent of the format used to store or compare it.</summary>
internal sealed class SpinResultValidationException : Exception
{
    internal SpinResultValidationException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
