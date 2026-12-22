using InnSide.Contracts;
using InnSide.Web.Components;
using InnSide.Web.Data;
using InnSide.Web.Data.Seed;
using InnSide.Web.Features.Auth;
using InnSide.Web.Features.Demo;
using InnSide.Web.Features.Events;
using InnSide.Web.Features.Messaging;
using InnSide.Web.Features.Properties;
using InnSide.Web.Features.Push;
using InnSide.Web.Features.Requests;
using InnSide.Web.Features.Rooms;
using InnSide.Web.Features.ShiftLog;
using InnSide.Web.Features.Version;
using InnSide.Web.Realtime;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;

var builder = WebApplication.CreateBuilder(args);

// Docker Swarm mounts secrets as files: ConnectionStrings__innsidedb sets ConnectionStrings:innsidedb.
builder.Configuration.AddKeyPerFile("/run/secrets", optional: true);

builder.AddServiceDefaults();

// "innsidedb" comes from the AppHost locally, and from ConnectionStrings:innsidedb
// in tests, on Azure and on Docker Swarm.
builder.AddNpgsqlDbContext<InnSideDbContext>("innsidedb");
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<TenantContext>();
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddScoped<DemoSeeder>();
builder.Services.AddScoped<RequestService>();
builder.Services.AddScoped<RoomService>();
builder.Services.AddScoped<ShiftNoteService>();
builder.Services.AddScoped<ConversationService>();
builder.Services.AddScoped<DemoResetService>();
builder.Services.AddScoped<PushDeviceService>();
builder.AddJobQueue();

// The browser signs in with a cookie; the MAUI app asks the same login endpoints for a bearer token.
// Each request is checked with one of the two: the token if it carries one, otherwise the cookie,
// so pages still redirect signed-out visitors to the sign-in page.
const string CookieOrBearer = "CookieOrBearer";
var authentication = builder.Services.AddAuthentication(CookieOrBearer);
authentication.AddPolicyScheme(CookieOrBearer, "Cookie or bearer token", options =>
{
    options.ForwardDefaultSelector = context =>
        context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
        || (context.Request.Path.StartsWithSegments(ApiRoutes.HubsPrefix) && context.Request.Query.ContainsKey("access_token"))
            ? IdentityConstants.BearerScheme
            : IdentityConstants.ApplicationScheme;
});
authentication.AddIdentityCookies();
authentication.AddBearerToken(IdentityConstants.BearerScheme, options =>
{
    // Long enough for a shift. When it runs out, the app asks the user to sign in again.
    options.BearerTokenExpiration = TimeSpan.FromHours(12);

    // A WebSocket can't always carry an Authorization header, so SignalR clients may send the
    // token in the query string instead. Only the hub accepts it there.
    options.Events.OnMessageReceived = context =>
    {
        var token = context.Request.Query["access_token"].ToString();
        if (token.Length > 0 && context.Request.Path.StartsWithSegments(ApiRoutes.HubsPrefix))
        {
            context.Token = token;
        }

        return Task.CompletedTask;
    };
});
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/login";
    options.ReturnUrlParameter = "returnUrl";

    // Pages redirect to the sign-in page. API and hub calls get a bare status code instead.
    options.Events.OnRedirectToLogin = context => RedirectOrStatus(context.HttpContext, context.RedirectUri, StatusCodes.Status401Unauthorized);
    options.Events.OnRedirectToAccessDenied = context => RedirectOrStatus(context.HttpContext, context.RedirectUri, StatusCodes.Status403Forbidden);
});
builder.Services.AddAuthorization();
builder.Services.AddIdentityCore<AppUser>()
    .AddEntityFrameworkStores<InnSideDbContext>()
    .AddSignInManager()
    .AddClaimsPrincipalFactory<AppUserClaimsPrincipalFactory>();

builder.Services.Configure<DemoOptions>(builder.Configuration.GetSection(DemoOptions.SectionName));

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddProblemDetails();
builder.Services.AddValidation();
builder.Services.AddSignalR();

builder.Services.AddRazorComponents()
    .AddInteractiveWebAssemblyComponents();

var app = builder.Build();

await app.InitializeDatabaseAsync();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
    app.UseForwardedHeaders();
}

// Unknown page URLs get the app's Not found page; API and hub paths keep plain status codes.
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.Use((context, next) =>
{
    if (IsApiOrHub(context.Request))
    {
        context.Features.Get<IStatusCodePagesFeature>()?.Enabled = false;
    }

    return next(context);
});

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapDefaultEndpoints();

app.MapAuthEndpoints();
app.MapPropertyEndpoints();
app.MapRequestEndpoints();
app.MapRoomEndpoints();
app.MapShiftNoteEndpoints();
app.MapConversationEndpoints();
app.MapPushDeviceEndpoints();
app.MapDemoEndpoints();
app.MapVersionEndpoints();
app.MapHub<InnSideHub>(ApiRoutes.Hub);

app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(InnSide.UI._Imports).Assembly);

app.Run();

static bool IsApiOrHub(HttpRequest request) =>
    request.Path.StartsWithSegments(ApiRoutes.ApiPrefix) || request.Path.StartsWithSegments(ApiRoutes.HubsPrefix);

static Task RedirectOrStatus(HttpContext context, string redirectUri, int statusCode)
{
    if (IsApiOrHub(context.Request))
    {
        context.Response.StatusCode = statusCode;
    }
    else
    {
        context.Response.Redirect(redirectUri);
    }

    return Task.CompletedTask;
}
