using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using InnSide.Contracts.Properties;

namespace InnSide.Contracts.Auth;

public sealed class LoginRequest
{
    [Required(ErrorMessage = "Enter your username.")]
    public string UserName { get; set; } = "";

    [Required(ErrorMessage = "Enter your password.")]
    public string Password { get; set; } = "";
}

public sealed class DemoLoginRequest
{
    [Required]
    public string UserName { get; set; } = "";
}

/// <summary>
/// What the login endpoints return with <c>?useTokens=true</c> (the MAUI app): send
/// <see cref="AccessToken"/> as <c>Authorization: Bearer</c> until it expires.
/// </summary>
/// <param name="ExpiresIn">Seconds until the access token expires.</param>
/// <param name="RefreshToken">Not used yet: the app signs in again when the token runs out.</param>
public sealed record BearerTokenDto(string TokenType, string AccessToken, long ExpiresIn, string RefreshToken);

/// <summary>The signed-in user, with what the shell needs: department, property and shifts.</summary>
/// <param name="CanResetDemoData">A manager, with demo mode on: the account menu offers "Reset demo data".</param>
public sealed record CurrentUserDto(
    Guid Id,
    string UserName,
    string DisplayName,
    string? JobTitle,
    bool IsManager,
    DepartmentDto Department,
    PropertyDto Property,
    bool CanResetDemoData = false)
{
    [JsonIgnore]
    public string FirstName => DisplayName.Split(' ', 2)[0];
}

/// <summary>A row in the sign-in page's "Demo accounts" list.</summary>
public sealed record DemoAccountDto(string UserName, string DisplayName, string Subtitle, DepartmentKind DepartmentKind);

public sealed record DemoAccountsDto(string PropertyName, IReadOnlyList<DemoAccountDto> Accounts);
