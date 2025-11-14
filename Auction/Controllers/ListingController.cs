using Auction.Core;
using Auction.Database;
using Auction.Helpers;
using Auction.Models;

namespace Auction.Controllers;

public class ListingController(IListingRepository listings, IBidRepository bids, IWalletRepository wallet)
    : BaseController
{
    [HttpGet("/api/listings")]
    public async Task<IActionResult> List()
    {
        var filterDto = HttpContext.Request.ParseQueryString<ListingFilterDto>() ?? new ListingFilterDto();
        var filter = filterDto.ToFilter();
        var rows = await listings.ListAsync(filter, HttpContext.RequestAborted);
        return Ok(rows);
    }

    [HttpGet("/api/listings/{id}")]
    public async Task<IActionResult> Get(int id)
    {
        var row = await listings.GetByIdAsync(id, HttpContext.RequestAborted);
        if (row == null)
        {
            return NotFound();
        }

        return Ok(row);
    }

    [HttpPost("/api/listings")]
    [Authorize(Required = AuthTokenKind.Jwt)]
    public async Task<IActionResult> Create(ListingCreateDto dto)
    {
        var create = new ListingCreate
        {
            SellerId = HttpContext.AuthUser!.Id,
            Title = dto.Title,
            Description = dto.Description,
            StartingPrice = dto.StartingPrice,
            EndTime = dto.EndTime
        };
        var listing = await listings.CreateAsync(create, HttpContext.RequestAborted);
        return Created(new { id = listing.Id });
    }

    [HttpPatch("/api/listings/{id}")]
    [Authorize(Required = AuthTokenKind.Jwt)]
    public async Task<IActionResult> Update(int id, ListingUpdate dto)
    {
        var existing = await listings.GetByIdAsync(id, HttpContext.RequestAborted);
        if (existing == null)
        {
            return NotFound();
        }

        if (existing.SellerId != HttpContext.AuthUser?.Id && HttpContext.AuthUser?.Role != "admin")
        {
            return Forbid();
        }

        // var update = dto.ToUpdate();
        await listings.UpdateAsync(id, dto, HttpContext.RequestAborted);
        return NoContent();
    }

    [HttpDelete("/api/listings/{id}")]
    [Authorize(Required = AuthTokenKind.Jwt)]
    public async Task<IActionResult> Delete(int id)
    {
        var existing = await listings.GetByIdAsync(id, HttpContext.RequestAborted);
        if (existing == null)
        {
            return NotFound();
        }

        if (existing.SellerId != HttpContext.AuthUser?.Id && HttpContext.AuthUser?.Role != "admin")
        {
            return Forbid();
        }

        await listings.DeleteAsync(id, HttpContext.RequestAborted);
        return NoContent();
    }
}