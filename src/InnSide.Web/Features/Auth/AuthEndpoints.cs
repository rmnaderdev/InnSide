using System.Security.Claims;
using InnSide.Contracts;
using InnSide.Contracts.Auth;
using InnSide.Contracts.Properties;
using InnSide.Web.Data;
using InnSide.Web.Data.Seed;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace InnSide.Web.Features.Auth;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost(ApiRoutes.Auth.Login, LoginAsync).AllowAnonymous().WithTags("Auth");
        app.MapPost(ApiRoutes.Auth.DemoLogin, DemoLoginAsync).AllowAnonymous().WithTags("Auth");
        app.MapGet(ApiRoutes.Auth.DemoAccounts, GetDemoAccountsAsync).AllowAnonymous().WithTags("Auth");
        app.MapPost(ApiRoutes.Auth.Logout, LogoutAsync).AllowAnonymous().WithTags("Auth");
        app.MapGet(ApiRoutes.Auth.Me, GetCurrentUserAsync).RequireAuthorization().WithTags("Auth");

        return app;
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> LoginAsync(
        LoginRequest request,
        SignInManager<AppUser> signInManager)
    {
        // Demo accounts must not be locked out mid-pitch, so failed attempts don't count toward lockout.
        var result = await signInManager.PasswordSignInAsync(
            request.UserName, request.Password, isPersistent: true, lockoutOnFailure: false);

        return result.Succeeded
            ? TypedResults.NoContent()
            : TypedResults.Problem("Wrong username or password.", statusCode: StatusCodes.Status401Unauthorized);
    }

    private static async Task<Results<NoContent, NotFound>> DemoLoginAsync(
        DemoLoginRequest request,
        SignInManager<AppUser> signInManager,
        IOptions<DemoOptions> demo)
    {
        if (!demo.Value.Enabled || !DemoData.IsDemoUser(request.UserName))
        {
            return TypedResults.NotFound();
        }

        var user = await signInManager.UserManager.FindByNameAsync(request.UserName);
        if (user is null)
        {
            return TypedResults.NotFound();
        }

        await signInManager.SignInAsync(user, isPersistent: true);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<DemoAccountsDto>, NotFound>> GetDemoAccountsAsync(
        InnSideDbContext db,
        TenantContext tenant,
        IOptions<DemoOptions> demo,
        CancellationToken cancellationToken)
    {
        if (!demo.Value.Enabled)
        {
            return TypedResults.NotFound();
        }

        var property = await db.Properties
            .SingleOrDefaultAsync(p => p.Name == DemoData.PropertyName, cancellationToken);
        if (property is null)
        {
            return TypedResults.NotFound();
        }

        // Nobody is signed in yet, so read as the demo property.
        using var _ = tenant.BeginScope(property.Id);

        var demoUserNames = DemoData.Users.Select(u => u.UserName).ToList();
        var users = await db.Users
            .Where(u => demoUserNames.Contains(u.UserName!))
            .Select(u => new { UserName = u.UserName!, u.DisplayName, u.JobTitle, DepartmentName = u.Department.Name, u.Department.Kind })
            .ToListAsync(cancellationToken);

        var accounts = users
            .OrderBy(u => demoUserNames.IndexOf(u.UserName))
            .Select(u => new DemoAccountDto(u.UserName, u.DisplayName, u.JobTitle ?? u.DepartmentName, u.Kind))
            .ToList();

        return TypedResults.Ok(new DemoAccountsDto(property.Name, accounts));
    }

    private static async Task<NoContent> LogoutAsync(SignInManager<AppUser> signInManager)
    {
        await signInManager.SignOutAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<CurrentUserDto>, UnauthorizedHttpResult>> GetCurrentUserAsync(
        ClaimsPrincipal principal,
        InnSideDbContext db,
        CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId();

        var user = await db.Users
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.Id,
                UserName = u.UserName!,
                u.DisplayName,
                u.JobTitle,
                u.IsManager,
                u.PropertyId,
                Department = new DepartmentDto(u.Department.Id, u.Department.Name, u.Department.Kind),
            })
            .SingleOrDefaultAsync(cancellationToken);

        // The cookie outlived the user (deleted, or the demo data was reset).
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var property = await db.Properties.SingleAsync(p => p.Id == user.PropertyId, cancellationToken);
        var shifts = await db.ShiftDefinitions
            .OrderBy(s => s.SortOrder)
            .Select(s => new ShiftDto(s.Name, s.StartTime, s.EndTime))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(new CurrentUserDto(
            user.Id,
            user.UserName,
            user.DisplayName,
            user.JobTitle,
            user.IsManager,
            user.Department,
            new PropertyDto(property.Id, property.Name, property.TimeZoneId, shifts)));
    }
}
