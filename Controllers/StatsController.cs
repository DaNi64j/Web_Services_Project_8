using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UtilityBilling.Data;
using UtilityBilling.Dtos;

namespace UtilityBilling.Controllers;

[ApiController]
[Route("api/v1/stats")]
public class StatsController : ControllerBase
{
    private readonly AppDbContext _db;

    public StatsController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<BillingStatsDto>> GetStats([FromQuery] string? period)
    {
        var accountsTotal = await _db.Accounts.CountAsync();
        var activeAccounts = await _db.Accounts.CountAsync(a => a.IsActive);
        var metersTotal = await _db.Meters.CountAsync();

        var invQuery = _db.Invoices.Include(i => i.Items).AsQueryable();
        if (!string.IsNullOrWhiteSpace(period))
            invQuery = invQuery.Where(i => i.Period == period);

        var invoices = await invQuery.ToListAsync();

        var totalBilled = Math.Round(invoices.Sum(i => i.TotalAmount), 2);
        var totalPaid = Math.Round(invoices.Sum(i => i.PaidAmount), 2);
        var totalDebt = Math.Max(0m, Math.Round(totalBilled - totalPaid, 2));
        var rate = totalBilled > 0m ? Math.Round((double)(totalPaid / totalBilled * 100m), 1) : 0.0;

        var byService = invoices
            .SelectMany(i => i.Items)
            .GroupBy(it => new { it.ServiceType, it.ServiceTitle, it.Unit })
            .Select(g => new ServiceStatsDto(
                g.Key.ServiceType,
                g.Key.ServiceTitle,
                g.Key.Unit,
                Math.Round(g.Sum(x => x.Quantity), 3),
                Math.Round(g.Sum(x => x.Amount), 2)))
            .OrderByDescending(s => s.TotalAmount)
            .ToList();

        return Ok(new BillingStatsDto(
            period,
            accountsTotal,
            activeAccounts,
            metersTotal,
            invoices.Count,
            invoices.Count(i => i.Status == "paid"),
            invoices.Count(i => i.Status == "partial"),
            invoices.Count(i => i.Status == "unpaid"),
            totalBilled,
            totalPaid,
            totalDebt,
            rate,
            byService));
    }
}
