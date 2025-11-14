using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Auction.Database;
using Auction.Entities;

namespace Auction.Helpers;

public static class ApiHelpers
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static async Task<T?> ReadJsonAsync<T>(this HttpListenerRequest req, CancellationToken ct)
    {
        using var sr = new StreamReader(req.InputStream, req.ContentEncoding);
        var body = await sr.ReadToEndAsync(ct);
        return string.IsNullOrWhiteSpace(body)
            ? default
            : JsonSerializer.Deserialize<T>(body, JsonOpts);
    }

    public static async Task WriteJsonAsync(this HttpListenerResponse res, object obj, int status = 200,
        CancellationToken? ct = null)
    {
        var json = JsonSerializer.Serialize(obj, JsonOpts);
        var buf = Encoding.UTF8.GetBytes(json);
        res.StatusCode = status;
        res.ContentType = "application/json; charset=utf-8";
        await res.OutputStream.WriteAsync(buf, ct ?? CancellationToken.None);
        res.Close();
    }

    public static async Task WriteErrorAsync(this HttpListenerResponse res, int status, string message,
        CancellationToken ct)
    {
        await WriteJsonAsync(res,
            new
            {
                error = message
            },
            status, ct);
    }

    public static async Task PutRefreshTokenAsync(
        this HttpListenerResponse res,
        IUserRepository repo,
        int userId,
        RefreshToken? previous,
        CancellationToken ct)
    {
        var rt = TokenHelper.GenerateRefreshToken(userId, TimeSpan.FromDays(30));
        rt = await repo.SaveRefreshTokenAsync(rt, previous, ct);
        var cookie = new Cookie("refresh_token", rt.Token)
        {
            HttpOnly = true,
            Secure = true,
            Path = "/",
            Expires = rt.ExpiresAt
        };
        res.AppendCookie(cookie);
    }


    public static User? GetUser(this HttpListenerRequest req)
    {
        var auth = req.Headers["Authorization"];
        if (string.IsNullOrEmpty(auth) || !auth.StartsWith("Bearer ")) return null;
        var token = auth["Bearer ".Length..].Trim();
        var claimsPrincipal = TokenHelper.ValidateAccessToken(token);
        if (claimsPrincipal == null)
        {
            return null;
        }

        var idClaim = claimsPrincipal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var roleClaim = claimsPrincipal.FindFirst(ClaimTypes.Role)?.Value;

        if (!int.TryParse(idClaim, out var id))
        {
            return null;
        }

        return new User
        {
            Id = id,
            Role = roleClaim
        };
    }

    public static async Task<object?> BindAsync(this HttpListenerRequest req, Type modelType,
        CancellationToken token = default)
    {
        using var sr = new StreamReader(req.InputStream, req.ContentEncoding);
        var json = await sr.ReadToEndAsync(token);
        return string.IsNullOrWhiteSpace(json)
            ? Activator.CreateInstance(modelType)
            : JsonSerializer.Deserialize(json, modelType, JsonOpts);
    }

    public static string? GetCookie(this HttpListenerRequest req, string name)
    {
        return req.Cookies[name]?.Value;
    }
}