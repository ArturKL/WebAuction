using Auction.Core;
using Auction.Database;
using Auction.Models;

namespace Auction.Controllers;

[Authorize(Required = AuthTokenKind.Jwt)]
public class WalletController : BaseController
{
    private readonly IWalletRepository _wallet;
    public WalletController(IWalletRepository wallet) => _wallet = wallet;

    [HttpGet("/api/users/me/wallet")]
    public async Task<IActionResult> GetWallet()
    {
        var user = HttpContext.AuthUser ?? throw new InvalidOperationException();
        var dto = await _wallet.GetWalletAsync(user.Id, HttpContext.RequestAborted);
        return Ok(dto);
    }

    [HttpPost("/api/wallet/deposit")]
    public async Task<IActionResult> Deposit(DepositDto dto)
    {
        var user = HttpContext.AuthUser ?? throw new InvalidOperationException();
        await _wallet.DepositAsync(user.Id, dto.Amount, dto.Note, HttpContext.RequestAborted);
        return Ok("Deposit successful");
    }

    [HttpPost("/api/wallet/withdraw")]
    public async Task<IActionResult> Withdraw(WithdrawDto dto)
    {
        var user = HttpContext.AuthUser ?? throw new InvalidOperationException();
        try
        {
            await _wallet.WithdrawAsync(user.Id, dto.Amount, dto.Note, HttpContext.RequestAborted);
            return Ok(new { message = "Withdrawal requested" });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}