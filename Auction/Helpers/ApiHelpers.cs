using System.Net;
using System.Reflection;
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
        if (string.IsNullOrEmpty(auth) || !auth.StartsWith("Bearer "))
        {
            return null;
        }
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

    public static T? ParseQueryString<T>(this HttpListenerRequest req) where T : class, new()
    {
        var query = req.QueryString;
        if (query.Count == 0)
        {
            return new T();
        }

        var instance = new T();
        var properties = typeof(T).GetProperties();

        foreach (var prop in properties)
        {
            var key = prop.Name;
            // Try camelCase first (for frontend compatibility)
            var queryValue = query[ToCamelCase(key)] ?? query[key];
            
            if (queryValue == null)
                continue;

            try
            {
                var value = ConvertValue(queryValue, prop.PropertyType);
                if (value != null)
                {
                    prop.SetValue(instance, value);
                }
            }
            catch
            {
                // Ignore conversion errors for optional parameters
            }
        }

        return instance;
    }

    private static string ToCamelCase(string pascalCase)
    {
        if (string.IsNullOrEmpty(pascalCase) || char.IsLower(pascalCase[0]))
            return pascalCase;

        return char.ToLowerInvariant(pascalCase[0]) + pascalCase.Substring(1);
    }

    private static object? ConvertValue(string value, Type targetType)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        // Handle nullable types
        var underlyingType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        var isNullable = targetType != underlyingType;

        if (underlyingType == typeof(string))
            return value;

        if (underlyingType == typeof(int) && int.TryParse(value, out var intVal))
            return intVal;

        if (underlyingType == typeof(decimal) && decimal.TryParse(value, out var decimalVal))
            return decimalVal;

        if (underlyingType == typeof(bool) && bool.TryParse(value, out var boolVal))
            return boolVal;

        if (underlyingType == typeof(DateTime) && DateTime.TryParse(value, out var dateVal))
            return dateVal;

        return null;
    }
}