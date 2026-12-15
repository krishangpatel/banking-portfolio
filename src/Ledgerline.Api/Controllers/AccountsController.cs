using Ledgerline.Accounts.Dtos;
using Ledgerline.Accounts.Services;
using Microsoft.AspNetCore.Mvc;

namespace Ledgerline.Api.Controllers;

[ApiController]
[Route("accounts")]
public sealed class AccountsController(AccountService accounts) : ControllerBase
{
    // Invalid input throws a ValidationException in the service; the global
    // ValidationExceptionHandler turns it into the 400 declared below.
    [HttpPost]
    [ProducesResponseType<AccountResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Open(OpenAccountRequest request, CancellationToken ct)
    {
        var account = await accounts.OpenAsync(request, ct);

        // The Location header is built from Get's route, so it can't point
        // at a URL that doesn't exist.
        return CreatedAtAction(nameof(Get), new { id = account.Id }, account);
    }

    // :guid means /accounts/banana matches no route, so it's a 404 like any
    // other missing account. No login until Phase 2, which is why the
    // response holds no personal data.
    [HttpGet("{id:guid}")]
    [ProducesResponseType<AccountResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var account = await accounts.GetAsync(id, ct);
        return account is null ? NotFound() : Ok(account);
    }
}
