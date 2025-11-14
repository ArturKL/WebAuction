using Auction.Core;
using Auction.Database;
using Auction.Entities;
using Auction.Helpers;
using Auction.Models;
using Npgsql;

namespace Auction.Controllers;

public class UserController(IUserRepository users) : BaseController
{
    [HttpPost("/api/auth/signup")]
    public async Task<IActionResult> Signup(SignupRequest dto)
    {
        try
        {
            var user = await users.CreateAsync(new User()
            {
                Name = dto.Name,
                Email = dto.Email,
                Password = dto.Password,
                Role = "user"
            }, HttpContext.RequestAborted);
            return Created(new { id = user.Id });
        }
        catch (PostgresException pg) when (pg.SqlState == "23505") // unique_violation error
        {
            return Conflict("Email is taken");
        }
    }

    [HttpPost("/api/auth/login")]
    public async Task<IActionResult> Login(LoginRequest dto)
    {
        var user = await users.GetByEmailAsync(dto.Email, HttpContext.RequestAborted);
        if (user == null || !MyPasswordHasher.Validate($"{user.Hash};{user.Salt}", dto.Password))
        {
            return Unauthorized(new { error = "Invalid credentials" });
        }

        await HttpContext.Response.PutRefreshTokenAsync(users, user.Id, null, HttpContext.RequestAborted);
        var accessToken = TokenHelper.GenerateAccessToken(user.Id, user.Role);

        var response = new
        {
            UserId = user.Id,
            Token = accessToken,
            Role = user.Role
        };

        return Ok(response);
    }

    [HttpPost("/api/auth/refresh")]
    public async Task<IActionResult> Refresh()
    {
        var raw = HttpContext.Request.GetCookie("refresh_token");
        if (raw == null)
        {
            return Unauthorized(new { error = "No refresh token provided" });
        }

        var token = await users.FindRefreshTokenAsync(TokenHelper.ComputeHash(raw), HttpContext.RequestAborted);
        if (token == null)
        {
            return Unauthorized(new { error = "Invalid refresh token" });
        }

        if (token.ExpiresAt <= DateTime.UtcNow || token.RevokedAt != null)
        {
            if (token.ReplacedByTokenId != null)
            {
                await users.RevokeTokenChainAsync(token, HttpContext.RequestAborted);
            }

            return Unauthorized(new { error = "Expired refresh token" });
        }

        var user = await users.GetByIdAsync(token.UserId, HttpContext.RequestAborted);
        await HttpContext.Response.PutRefreshTokenAsync(users, token.UserId, token, HttpContext.RequestAborted);
        var accessToken = TokenHelper.GenerateAccessToken(token.UserId, user!.Role);

        var response = new
        {
            UserId = user.Id,
            Token = accessToken,
            Role = user.Role
        };

        return Ok(response);
    }

    [HttpGet("/api/users/me")]
    [Authorize(Required = AuthTokenKind.Jwt)]
    public async Task<IActionResult> Me()
    {
        var user = HttpContext.AuthUser!;

        var completeUser = await users.GetByIdAsync(user.Id, HttpContext.RequestAborted);
        if (completeUser == null)
        {
            return Problem("Couldn't find authorized User in database");
        }

        return Ok(completeUser);
    }
}