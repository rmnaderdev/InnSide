namespace InnSide.Web.Features.Push;

/// <summary>The <c>Push</c> configuration section.</summary>
public sealed class PushOptions
{
    public const string SectionName = "Push";

    /// <summary>
    /// The Firebase service account key, as the JSON file's contents. A secret. Without it, no push
    /// notifications are sent.
    /// </summary>
    public string? ServiceAccountJson { get; set; }

    public bool Enabled => !string.IsNullOrWhiteSpace(ServiceAccountJson);
}
