using Microsoft.AspNetCore.Authorization;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WattWise.Infrastructure;

namespace WattWise.API.Controllers;

public sealed record CreateUserRequest([property: Required, EmailAddress, StringLength(256)] string Email,
    [property: Required, StringLength(120)] string DisplayName,
    [property: Required, StringLength(256, MinimumLength = 12)] string Password, string Role);
public sealed record ChangeRoleRequest(string Role);
public sealed record UserSummary(string Id, string? Email, string DisplayName, IReadOnlyList<string> Roles);

[ApiController, Route("api/users"), Authorize(Roles = "administrator")]
public sealed class UsersController(UserManager<WattWiseUser> users, RoleManager<IdentityRole> roles) : ControllerBase
{
    private static readonly string[] AllowedRoles = ["administrator", "facility_manager", "viewer"];

    [HttpGet]
    public async Task<IReadOnlyList<UserSummary>> List(CancellationToken ct)
    {
        var accounts = await users.Users.AsNoTracking().OrderBy(x => x.Email).ToListAsync(ct);
        var summaries = new List<UserSummary>(accounts.Count);
        foreach (var account in accounts)
            summaries.Add(new UserSummary(account.Id, account.Email, account.DisplayName, (await users.GetRolesAsync(account)).ToArray()));
        return summaries;
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateUserRequest request)
    {
        if (!AllowedRoles.Contains(request.Role, StringComparer.Ordinal)) return BadRequest(new { error = "Unsupported role." });
        if (!await roles.RoleExistsAsync(request.Role)) return BadRequest(new { error = "Role is not configured." });
        var user = new WattWiseUser { UserName = request.Email.Trim(), Email = request.Email.Trim(), DisplayName = request.DisplayName.Trim(), EmailConfirmed = true };
        var result = await users.CreateAsync(user, request.Password);
        if (!result.Succeeded) return BadRequest(new { errors = result.Errors.Select(x => x.Description) });
        await users.AddToRoleAsync(user, request.Role);
        return Created($"/api/users/{user.Id}", new { user.Id, user.Email, user.DisplayName, request.Role });
    }

    [HttpPatch("{userId}/role")]
    public async Task<IActionResult> ChangeRole(string userId, ChangeRoleRequest request)
    {
        if (!AllowedRoles.Contains(request.Role, StringComparer.Ordinal)) return BadRequest(new { error = "Unsupported role." });
        var user = await users.FindByIdAsync(userId);
        if (user is null) return NotFound();
        var oldRoles = await users.GetRolesAsync(user);
        if (oldRoles.Contains("administrator") && request.Role != "administrator")
        {
            var admins = await users.GetUsersInRoleAsync("administrator");
            if (admins.Count <= 1) return Conflict(new { error = "Promote another administrator before demoting the last administrator." });
        }
        var removed = await users.RemoveFromRolesAsync(user, oldRoles);
        if (!removed.Succeeded) return BadRequest(new { errors = removed.Errors.Select(x => x.Description) });
        var added = await users.AddToRoleAsync(user, request.Role);
        if (!added.Succeeded) return BadRequest(new { errors = added.Errors.Select(x => x.Description) });
        return Ok(new { user.Id, user.Email, user.DisplayName, role = request.Role });
    }
}
