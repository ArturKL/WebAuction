using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Auction.Entities;
using Microsoft.IdentityModel.Tokens;

namespace Auction.Helpers;

public class TokenHelper
{
    private const string SecretKey = "a-string-secret-at-least-256-bits-long";
    
    public static string ComputeHash(string token)
    {
        using var sha = SHA256.Create();
        var bytes = Encoding.UTF8.GetBytes(token);
        var hash = sha.ComputeHash(bytes);
        return Convert.ToBase64String(hash);
    }

    public static bool IsRefreshExpired(RefreshToken refreshToken)
    {
        return refreshToken.RevokedAt < DateTime.UtcNow || refreshToken.ExpiresAt < DateTime.UtcNow;
    }
    
    public static RefreshToken GenerateRefreshToken(int userId, TimeSpan lifetime)
    {
        var randomBytes = RandomNumberGenerator.GetBytes(64);
        var token = Convert.ToBase64String(randomBytes);
        var tokenHash = ComputeHash(token);

        return new RefreshToken
        {
            Token = token,
            Hash = tokenHash,
            UserId = userId,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.Add(lifetime)
        };
    }
    
    public static string GenerateAccessToken(int id, string role)
    {
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SecretKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, id.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Role, role)
        };

        var token = new JwtSecurityToken(
            issuer: "mydomain.com",
            audience: "mydoimain.com",
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddHours(30), // TODO: change back to AddMinutes
            signingCredentials: creds
        );

        return tokenHandler.WriteToken(token);
    }
    
    public static ClaimsPrincipal? ValidateAccessToken(string token)
    {
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(SecretKey);

        try
        {
            var parameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(key),

                ValidateIssuer = false,
                ValidateAudience = false,

                // Optional clock skew to allow slight timing differences
                ClockSkew = TimeSpan.FromSeconds(30),

                ValidateLifetime = true // Ensures token is not expired
            };

            // Validate token and return claims principal
            var principal = tokenHandler.ValidateToken(token, parameters, out var validatedToken);

            // Ensure it’s a proper JWT signed with the expected algorithm
            if (validatedToken is JwtSecurityToken jwt &&
                jwt.Header.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.OrdinalIgnoreCase))
            {
                return principal;
            }

            return null; // invalid algorithm
        }
        catch (SecurityTokenException)
        {
            return null; // invalid signature, expired, etc.
        }
    }
}