namespace InnSide.Web.Features.Auth;

/// <summary>The <c>Demo</c> configuration section.</summary>
public sealed class DemoOptions
{
    public const string SectionName = "Demo";

    /// <summary>Shows the sign-in page's quick-login buttons and allows signing in as a demo user without a password.</summary>
    public bool Enabled { get; set; }
}
