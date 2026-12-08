using System.Reflection;

namespace InnSide.Maui;

/// <summary>
/// Where the app finds the InnSide server. It's set when the app is built, with the MSBuild property
/// <c>InnSideApiBaseUrl</c> (see InnSide.Maui.csproj): the deployed site, or a dev tunnel to a
/// server on a developer's machine.
/// </summary>
internal static class ApiBaseAddress
{
    public static Uri FromBuild()
    {
        var value = typeof(ApiBaseAddress).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .SingleOrDefault(a => a.Key == "InnSideApiBaseUrl")?.Value;

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            throw new InvalidOperationException($"InnSideApiBaseUrl '{value}' isn't an absolute URL. Build with -p:InnSideApiBaseUrl=https://...");
        }

        // HttpClient resolves API paths against it, so it has to end with a slash.
        return uri.AbsoluteUri.EndsWith('/') ? uri : new Uri(uri.AbsoluteUri + "/");
    }
}
