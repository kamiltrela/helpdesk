using System.Security.Claims;
using Helpdesk.Api.Domain;

namespace Helpdesk.Api.Services;

public static class CurrentUser
{
    public static int Id(this ClaimsPrincipal p) => int.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static Role Role(this ClaimsPrincipal p) => Enum.Parse<Role>(p.FindFirstValue(ClaimTypes.Role)!);

    /// <summary>Agents and admins work tickets; requesters only see their own.</summary>
    public static bool IsStaff(this ClaimsPrincipal p) => p.Role() is Domain.Role.Agent or Domain.Role.Admin;
}
