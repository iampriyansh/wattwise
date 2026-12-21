using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using WattWise.Infrastructure;

namespace WattWise.API.Controllers;

public sealed record RegisterRequest(string Email, string DisplayName, string Password);
public sealed record LoginRequest(string Email, string Password);
public sealed record AuthResponse(string AccessToken, DateTime ExpiresAtUtc);
public sealed record CurrentUserResponse(string Id, string? Email, string DisplayName, string[] Roles);

[ApiController, Route("api/auth")]
public sealed class AuthController(UserManager<WattWiseUser> users, IConfiguration configuration) : ControllerBase
{
    [HttpGet("me"), Authorize]
    public async Task<ActionResult<CurrentUserResponse>> Me()
    {
        var user = await users.FindByIdAsync(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty);
        if (user is null) return Unauthorized();
        return Ok(new CurrentUserResponse(user.Id, user.Email, user.DisplayName, (await users.GetRolesAsync(user)).ToArray()));
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.DisplayName) || request.DisplayName.Length > 120)
            return BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [nameof(request.DisplayName)] = ["Display name is required and cannot exceed 120 characters."]
            }));
        if (!bool.TryParse(configuration["ALLOW_REGISTRATION"], out var allowed) || !allowed)
            return StatusCode(403, new { error = "Public registration is disabled." });
        var user = new WattWiseUser { UserName = request.Email.Trim(), Email = request.Email.Trim(), DisplayName = request.DisplayName.Trim(), EmailConfirmed = true };
        var created = await users.CreateAsync(user, request.Password);
        if (!created.Succeeded) return BadRequest(new { errors = created.Errors.Select(x => x.Description) });
        await users.AddToRoleAsync(user, "viewer");
        return Ok(new { user.Id, user.Email, user.DisplayName });
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null || await users.IsLockedOutAsync(user))
            return Unauthorized(new { error = "Invalid email or password." });
        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            await users.AccessFailedAsync(user);
            return Unauthorized(new { error = "Invalid email or password." });
        }
        await users.ResetAccessFailedCountAsync(user);
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, user.Id), new(ClaimTypes.Email, user.Email ?? "") };
        claims.AddRange((await users.GetRolesAsync(user)).Select(role => new Claim(ClaimTypes.Role, role)));
        var issuer = configuration["JWT_ISSUER"] ?? "wattwise-api";
        var audience = configuration["JWT_AUDIENCE"] ?? "wattwise-web";
        var expires = DateTime.UtcNow.AddMinutes(30);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["JWT_SECRET_KEY"]!));
        var token = new JwtSecurityToken(issuer, audience, claims, expires: expires,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return Ok(new AuthResponse(new JwtSecurityTokenHandler().WriteToken(token), expires));
    }
}
