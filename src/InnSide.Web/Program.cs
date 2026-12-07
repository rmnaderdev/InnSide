using InnSide.Contracts;
using InnSide.Web.Components;
using InnSide.Web.Data;
using InnSide.Web.Data.Seed;
using InnSide.Web.Features.Auth;
using InnSide.Web.Features.Messaging;
using InnSide.Web.Features.Properties;
using InnSide.Web.Features.Requests;
using InnSide.Web.Features.Rooms;
using InnSide.Web.Features.ShiftLog;
using InnSide.Web.Realtime;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// "innsidedb" comes from the AppHost locally, and from ConnectionStrings:innsidedb
// in tests and on Azure.
builder.AddNpgsqlDbContext<InnSideDbContext>("innsidedb");
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<TenantContext>();
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddScoped<DemoSeeder>();
builder.Services.AddScoped<RequestService>();
builder.Services.AddScoped<RoomService>();
builder.Services.AddScoped<ShiftNoteService>();
builder.Services.AddScoped<ConversationService>();

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();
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

app.UseHttpsRedirection();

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
