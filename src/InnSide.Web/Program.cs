using InnSide.Contracts;
using InnSide.Web.Components;
using InnSide.Web.Data;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// "innsidedb" comes from the AppHost locally, and from ConnectionStrings:innsidedb
// in tests and on Azure.
builder.AddNpgsqlDbContext<InnSideDbContext>("innsidedb");

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();
builder.Services.AddAuthorization();
builder.Services.AddIdentityCore<AppUser>()
    .AddEntityFrameworkStores<InnSideDbContext>()
    .AddSignInManager();

builder.Services.AddProblemDetails();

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
    if (context.Request.Path.StartsWithSegments(ApiRoutes.ApiPrefix)
        || context.Request.Path.StartsWithSegments(ApiRoutes.HubsPrefix))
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

app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(InnSide.UI._Imports).Assembly);

app.Run();
