using System.Security.Claims;
using Helpdesk.Api.Data;
using Helpdesk.Api.Domain;
using Helpdesk.Api.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Api.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/auth");

        g.MapPost("/login", async (LoginRequest req, HelpdeskDb db, HttpContext http) =>
        {
            var user = await db.Users.SingleOrDefaultAsync(u => u.Email == req.Email.Trim().ToLower());
            if (user is null || new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, req.Password) == PasswordVerificationResult.Failed)
                return Results.Problem("Email or password is incorrect.", statusCode: 401);
            await SignIn(http, user);
            return Results.Ok(UserDto.From(user));
        }).RequireRateLimiting("login");

        // One-click demo login for each role, so reviewers don't need credentials.
        g.MapPost("/demo/{role}", async (Role role, HelpdeskDb db, HttpContext http, IConfiguration config) =>
        {
            if (!config.GetValue("Demo:Enabled", true)) return Results.NotFound();
            var user = await db.Users.Where(u => u.IsDemo && u.Role == role).OrderBy(u => u.Id).FirstOrDefaultAsync();
            if (user is null) return Results.NotFound();
            await SignIn(http, user);
            return Results.Ok(UserDto.From(user));
        }).RequireRateLimiting("login");

        g.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        });

        g.MapGet("/me", async (ClaimsPrincipal p, HelpdeskDb db) =>
            await db.Users.FindAsync(p.Id()) is { } u ? Results.Ok(UserDto.From(u)) : Results.Unauthorized())
            .RequireAuthorization();
    }

    private static Task SignIn(HttpContext http, User user)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Name),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
        ], CookieAuthenticationDefaults.AuthenticationScheme);
        return http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
    }
}
