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
    [ProducesResponseType<OpenAccountResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Open(OpenAccountRequest request, CancellationToken ct)
    {
        var account = await accounts.OpenAsync(request, ct);
        return Created(
            $"/accounts/{account.Id}",
            new OpenAccountResponse(account.Id, account.Status.ToString()));
    }
}
