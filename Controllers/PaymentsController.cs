using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UtilityBilling.Data;
using UtilityBilling.Dtos;

namespace UtilityBilling.Controllers;

[ApiController]
[Route("api/v1/payments")]
public class PaymentsController : ControllerBase
{
    private readonly AppDbContext _db;

    public PaymentsController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<List<PaymentDto>>> GetAll(
        [FromQuery] int? invoiceId,
        [FromQuery] int? accountId,
        [FromQuery] string? paymentMethod)
    {
        var query = _db.Payments.Include(p => p.Invoice).AsQueryable();

        if (invoiceId.HasValue)
            query = query.Where(p => p.InvoiceId == invoiceId.Value);

        if (accountId.HasValue)
            query = query.Where(p => p.Invoice != null && p.Invoice.AccountId == accountId.Value);

        if (!string.IsNullOrWhiteSpace(paymentMethod))
            query = query.Where(p => p.PaymentMethod == paymentMethod);

        var list = await query
            .OrderByDescending(p => p.PaidAt)
            .ThenByDescending(p => p.Id)
            .Select(p => new PaymentDto(p.Id, p.InvoiceId, p.Amount, p.PaymentMethod, p.Reference, p.PaidAt))
            .ToListAsync();

        return Ok(list);
    }
}
