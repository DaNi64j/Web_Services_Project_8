using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UtilityBilling.Data;
using UtilityBilling.Dtos;
using UtilityBilling.Services;

namespace UtilityBilling.Controllers;

[ApiController]
[Route("api/v1/invoices")]
public class InvoicesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly BillingService _billing;

    public InvoicesController(AppDbContext db, BillingService billing)
    {
        _db = db;
        _billing = billing;
    }

    [HttpGet]
    public async Task<ActionResult<List<InvoiceDto>>> GetAll(
        [FromQuery] int? accountId,
        [FromQuery] string? period,
        [FromQuery] string? status)
    {
        var query = _db.Invoices.Include(i => i.Items).AsQueryable();

        if (accountId.HasValue)
            query = query.Where(i => i.AccountId == accountId.Value);

        if (!string.IsNullOrWhiteSpace(period))
            query = query.Where(i => i.Period == period);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(i => i.Status == status);

        var list = await query
            .OrderByDescending(i => i.Period)
            .ThenByDescending(i => i.Id)
            .ToListAsync();

        return Ok(list.Select(BillingService.ToInvoiceDto).ToList());
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<InvoiceDto>> GetById(int id)
    {
        var inv = await _db.Invoices.Include(i => i.Items).FirstOrDefaultAsync(i => i.Id == id);
        if (inv is null)
            return NotFound(new { detail = $"Квитанция #{id} не найдена." });

        return Ok(BillingService.ToInvoiceDto(inv));
    }

    [HttpPost("generate")]
    public async Task<ActionResult<InvoiceDto>> Generate([FromBody] InvoiceGenerateDto dto)
    {
        try
        {
            var inv = await _billing.GenerateInvoiceAsync(dto.AccountId, dto.Period);
            return CreatedAtAction(nameof(GetById), new { id = inv.Id }, BillingService.ToInvoiceDto(inv));
        }
        catch (ServiceException ex)
        {
            return StatusCode(ex.StatusCode, new { detail = ex.Message });
        }
    }

    [HttpPost("generate-batch")]
    public async Task<ActionResult<InvoiceBatchResultDto>> GenerateBatch([FromBody] InvoiceBatchGenerateDto dto)
    {
        var result = await _billing.GenerateBatchAsync(dto.Period);
        return Ok(result);
    }

    [HttpPost("{invoiceId:int}/payments")]
    public async Task<ActionResult<PaymentReceiptDto>> Pay(int invoiceId, [FromBody] PaymentCreateDto dto)
    {
        try
        {
            var (payment, invoice) = await _billing.RecordPaymentAsync(invoiceId, dto);
            var balance = Math.Max(0m, Math.Round(invoice.TotalAmount - invoice.PaidAmount, 2));
            var receipt = new PaymentReceiptDto(
                new PaymentDto(payment.Id, payment.InvoiceId, payment.Amount, payment.PaymentMethod, payment.Reference, payment.PaidAt),
                invoice.Id,
                invoice.InvoiceNumber,
                invoice.Status,
                invoice.TotalAmount,
                invoice.PaidAmount,
                balance);
            return StatusCode(201, receipt);
        }
        catch (ServiceException ex)
        {
            return StatusCode(ex.StatusCode, new { detail = ex.Message });
        }
    }
}
