namespace TheBuilder.BlurPlaceholder.Models;

internal enum PlaceholderGenerationStatus
{
    Generated,
    Empty,
    Disabled,
    Unsupported,
    RetryableFailure,
}

/// <summary>
/// What came of generating a placeholder. <paramref name="Value"/> is set only when one was generated:
/// Disabled leaves the stored placeholder as it is, and every other status clears it.
/// </summary>
internal sealed record PlaceholderGenerationResult(PlaceholderGenerationStatus Status, string? Value = null, string? Message = null)
{
    public static PlaceholderGenerationResult Empty { get; } = new(PlaceholderGenerationStatus.Empty);

    public static PlaceholderGenerationResult Disabled { get; } = new(PlaceholderGenerationStatus.Disabled);

    public static PlaceholderGenerationResult Generated(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return new(PlaceholderGenerationStatus.Generated, value);
    }

    public static PlaceholderGenerationResult Unsupported(string message) =>
        new(PlaceholderGenerationStatus.Unsupported, Message: message);

    public static PlaceholderGenerationResult RetryableFailure(string message) =>
        new(PlaceholderGenerationStatus.RetryableFailure, Message: message);
}
