namespace Auction.Entities;

public record RefreshToken
{
    public int Id { get; set; }
    public string Token { get; set; }
    public string Hash { get; set; }
    public int UserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; } = null;
    public int? ReplacedByTokenId { get; set; } = null;
}