using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UtilityBilling.Data;
using UtilityBilling.Dtos;
using UtilityBilling.Models;

namespace UtilityBilling.Controllers;

[ApiController]
[Route("api/v1/accounts")]
public class AccountsController : ControllerBase
{
    private readonly AppDbContext _db;

    public AccountsController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<List<AccountDto>>> GetAll([FromQuery] string? search, [FromQuery] bool? isActive)
    {
        var query = _db.Accounts.AsQueryable();

        if (isActive.HasValue)
            query = query.Where(a => a.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(a =>
                a.AccountNumber.ToLower().Contains(term) ||
                a.OwnerName.ToLower().Contains(term) ||
                a.Address.ToLower().Contains(term));
        }

        var list = await query
            .OrderBy(a => a.Id)
            .Select(a => ToDto(a))
            .ToListAsync();

        return Ok(list);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<AccountDto>> GetById(int id)
    {
        var acc = await _db.Accounts.FindAsync(id);
        if (acc is null)
            return NotFound(new { detail = $"Лицевой счёт #{id} не найден." });

        return Ok(ToDto(acc));
    }

    [HttpGet("{id:int}/summary")]
    public async Task<ActionResult<AccountSummaryDto>> GetSummary(int id)
    {
        var acc = await _db.Accounts.FindAsync(id);
        if (acc is null)
            return NotFound(new { detail = $"Лицевой счёт #{id} не найден." });

        var meters = await _db.Meters
            .Where(m => m.AccountId == id)
            .OrderBy(m => m.Id)
            .Select(m => new MeterDto(m.Id, m.AccountId, m.ServiceType, m.SerialNumber, m.InitialReading, m.InstalledAt, m.IsActive))
            .ToListAsync();

        var invoices = await _db.Invoices
            .Where(i => i.AccountId == id)
            .ToListAsync();

        var totalBilled = Math.Round(invoices.Sum(i => i.TotalAmount), 2);
        var totalPaid = Math.Round(invoices.Sum(i => i.PaidAmount), 2);
        var balanceDue = Math.Max(0m, totalBilled - totalPaid);
        var unpaidCount = invoices.Count(i => i.Status != "paid");

        return Ok(new AccountSummaryDto(ToDto(acc), meters, totalBilled, totalPaid, balanceDue, unpaidCount));
    }

    [HttpPost]
    public async Task<ActionResult<AccountDto>> Create([FromBody] AccountCreateDto dto)
    {
        var exists = await _db.Accounts.AnyAsync(a => a.AccountNumber == dto.AccountNumber);
        if (exists)
            return Conflict(new { detail = $"Лицевой счёт '{dto.AccountNumber}' уже существует." });

        var acc = new Account
        {
            AccountNumber = dto.AccountNumber.Trim(),
            OwnerName = dto.OwnerName.Trim(),
            Address = dto.Address.Trim(),
            AreaSqm = dto.AreaSqm,
            ResidentsCount = dto.ResidentsCount
        };

        _db.Accounts.Add(acc);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = acc.Id }, ToDto(acc));
    }

    [HttpPatch("{id:int}")]
    public async Task<ActionResult<AccountDto>> Update(int id, [FromBody] AccountUpdateDto dto)
    {
        var acc = await _db.Accounts.FindAsync(id);
        if (acc is null)
            return NotFound(new { detail = $"Лицевой счёт #{id} не найден." });

        if (!string.IsNullOrWhiteSpace(dto.OwnerName)) acc.OwnerName = dto.OwnerName.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Address)) acc.Address = dto.Address.Trim();
        if (dto.AreaSqm.HasValue && dto.AreaSqm.Value > 0) acc.AreaSqm = dto.AreaSqm.Value;
        if (dto.ResidentsCount.HasValue && dto.ResidentsCount.Value >= 1) acc.ResidentsCount = dto.ResidentsCount.Value;
        if (dto.IsActive.HasValue) acc.IsActive = dto.IsActive.Value;

        await _db.SaveChangesAsync();
        return Ok(ToDto(acc));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var acc = await _db.Accounts.FindAsync(id);
        if (acc is null)
            return NotFound(new { detail = $"Лицевой счёт #{id} не найден." });

        _db.Accounts.Remove(acc);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private static AccountDto ToDto(Account a) =>
        new(a.Id, a.AccountNumber, a.OwnerName, a.Address, a.AreaSqm, a.ResidentsCount, a.IsActive, a.CreatedAt);
}
