using System.Security.Claims;
using Helpdesk.Api.Data;
using Helpdesk.Api.Domain;
using Helpdesk.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Api.Endpoints;

public static class UserEndpoints
{
    public static void MapUsers(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/users");

        // Agents need the list of assignable people; admins see everyone.
        g.MapGet("/", async (ClaimsPrincipal p, HelpdeskDb db) =>
        {
            var q = db.Users.AsQueryable();
            if (p.Role() != Role.Admin) q = q.Where(u => u.Role != Role.Requester);
            return await q.OrderBy(u => u.Name).Select(u => UserDto.From(u)).ToListAsync();
        }).RequireAuthorization("staff");

        g.MapPatch("/{id:int}/role", async (int id, RoleRequest req, ClaimsPrincipal p, HelpdeskDb db) =>
        {
            if (id == p.Id()) return Results.Problem("You can't change your own role.", statusCode: 400);
            var u = await db.Users.FindAsync(id);
            if (u is null) return Results.NotFound();
            u.Role = req.Role;
            await db.SaveChangesAsync();
            return Results.Ok(UserDto.From(u));
        }).RequireAuthorization("admin");
    }
}
