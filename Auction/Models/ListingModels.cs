namespace Auction.Models;

public record ListingCreate
{
    public int SellerId { get; init; }
    public string Title { get; init; }
    public string Description { get; init; }
    public decimal StartingPrice { get; init; }
    public DateTime EndTime { get; init; }
}

public record ListingCreateDto
{
    public string Title { get; init; }
    public string Description { get; init; }
    public decimal StartingPrice { get; init; }
    public DateTime EndTime { get; init; }
}

public record ListingUpdate
{
    public string? Title { get; init; }
    public string? Description { get; init; }
    public DateTime? EndTime { get; init; }
    public decimal? BuyNowPrice { get; init; }
}

public sealed class ListingFilter
{
    public string? Search { get; init; }              // Search by title/description keywords
    public int? CategoryId { get; init; }             // Filter by category
    public decimal? MinPrice { get; init; }           // Minimum current or start price
    public decimal? MaxPrice { get; init; }           // Maximum current or start price
    public string? SortBy { get; init; }              // "newest", "price_asc", "price_desc", "ending_soon"
    public string? Status { get; init; }              // "active", "closed", etc.
    public int? SellerId { get; init; }               // Filter by specific seller (for "My Listings" view)
    public bool IncludeEnded { get; init; } = false;  // Include closed/ended listings
    public int Page { get; init; } = 1;               // Pagination
    public int PageSize { get; init; } = 20;          // Pagination size
}

public sealed class ListingFilterDto
{
    public string? Search { get; init; }

    public int? CategoryId { get; init; }

    public decimal? MinPrice { get; init; }

    public decimal? MaxPrice { get; init; }

    public string? SortBy { get; init; }

    public string? Status { get; init; }

    public int? SellerId { get; init; }

    public bool? IncludeEnded { get; init; }

    public int? Page { get; init; }

    public int? PageSize { get; init; }

    public ListingFilter ToFilter() => new()
    {
        Search = Search?.Trim(),
        CategoryId = CategoryId,
        MinPrice = MinPrice,
        MaxPrice = MaxPrice,
        SortBy = string.IsNullOrWhiteSpace(SortBy) ? "newest" : SortBy.ToLowerInvariant(),
        Status = string.IsNullOrWhiteSpace(Status) ? "active" : Status.ToLowerInvariant(),
        SellerId = SellerId,
        IncludeEnded = IncludeEnded ?? false,
        Page = Page is > 0 ? Page.Value : 1,
        PageSize = PageSize is > 0 and <= 100 ? PageSize.Value : 20
    };
}