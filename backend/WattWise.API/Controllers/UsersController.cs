using Microsoft.AspNetCore.Authorization;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WattWise.Infrastructure;

namespace WattWise.API.Controllers;

public sealed record CreateUserRequest([Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(120)] string DisplayName,
    [Required, StringLength(256, MinimumLength = 12)] string Password, string Role);
public sealed record ChangeRoleRequest(string Role);
public sealed record UserSummary(string Id, string? Email, string DisplayName, IReadOnlyList<string> Roles);

[ApiController, Route("api/users"), Authorize(Roles = "administrator")]
public sealed class UsersController(UserManager<WattWiseUser> users, RoleManager<IdentityRole> roles, WattWiseDbContext db) : ControllerBase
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
    public async Task<IActionResult> Create(CreateUserRequest request, CancellationToken ct)
    {
        if (!AllowedRoles.Contains(request.Role, StringComparer.Ordinal)) return BadRequest(new { error = "Unsupported role." });
        if (!await roles.RoleExistsAsync(request.Role)) return BadRequest(new { error = "Role is not configured." });
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var user = new WattWiseUser { UserName = request.Email.Trim(), Email = request.Email.Trim(), DisplayName = request.DisplayName.Trim(), EmailConfirmed = true };
        var result = await users.CreateAsync(user, request.Password);
        if (!result.Succeeded) return BadRequest(new { errors = result.Errors.Select(x => x.Description) });
        var assigned = await users.AddToRoleAsync(user, request.Role);
        if (!assigned.Succeeded) return BadRequest(new { errors = assigned.Errors.Select(x => x.Description) });
        await transaction.CommitAsync(ct);
        return Created($"/api/users/{user.Id}", new { user.Id, user.Email, user.DisplayName, request.Role });
    }

    [HttpPatch("{userId}/role")]
    public async Task<IActionResult> ChangeRole(string userId, ChangeRoleRequest request, CancellationToken ct)
    {
        if (!AllowedRoles.Contains(request.Role, StringComparer.Ordinal)) return BadRequest(new { error = "Unsupported role." });
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(901374)", ct);
        var user = await users.FindByIdAsync(userId);
        if (user is null) return NotFound();
        var oldRoles = await users.GetRolesAsync(user);
        if (oldRoles.Count == 1 && oldRoles[0] == request.Role)
            return Ok(new { user.Id, user.Email, user.DisplayName, role = request.Role });
        if (oldRoles.Contains("administrator") && request.Role != "administrator")
        {
            var admins = await users.GetUsersInRoleAsync("administrator");
            if (admins.Count <= 1) return Conflict(new { error = "Promote another administrator before demoting the last administrator." });
        }
        var removed = await users.RemoveFromRolesAsync(user, oldRoles);
        if (!removed.Succeeded) return BadRequest(new { errors = removed.Errors.Select(x => x.Description) });
        var added = await users.AddToRoleAsync(user, request.Role);
        if (!added.Succeeded) return BadRequest(new { errors = added.Errors.Select(x => x.Description) });
        await transaction.CommitAsync(ct);
        return Ok(new { user.Id, user.Email, user.DisplayName, role = request.Role });
    }
}
