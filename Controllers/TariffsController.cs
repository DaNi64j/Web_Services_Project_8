using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UtilityBilling.Data;
using UtilityBilling.Dtos;
using UtilityBilling.Models;

namespace UtilityBilling.Controllers;

[ApiController]
[Route("api/v1/tariffs")]
public class TariffsController : ControllerBase
{
    private readonly AppDbContext _db;

    public TariffsController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<List<Tariff>>> GetAll([FromQuery] string? serviceType, [FromQuery] bool? isActive)
    {
        var query = _db.Tariffs.AsQueryable();

        if (!string.IsNullOrWhiteSpace(serviceType))
            query = query.Where(t => t.ServiceType == serviceType);

        if (isActive.HasValue)
            query = query.Where(t => t.IsActive == isActive.Value);

        var list = await query
            .OrderBy(t => t.ServiceType)
            .ThenByDescending(t => t.EffectiveFrom)
            .ToListAsync();

        return Ok(list);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Tariff>> GetById(int id)
    {
        var tariff = await _db.Tariffs.FindAsync(id);
        if (tariff is null)
            return NotFound(new { detail = $"Тариф #{id} не найден." });

        return Ok(tariff);
    }

    [HttpPost]
    public async Task<ActionResult<Tariff>> Create([FromBody] TariffCreateDto dto)
    {
        var tariff = new Tariff
        {
            ServiceType = dto.ServiceType.Trim(),
            Title = dto.Title.Trim(),
            Unit = dto.Unit.Trim(),
            RatePerUnit = dto.RatePerUnit,
            FixedFee = dto.FixedFee,
            BillingMode = dto.BillingMode.Trim(),
            EffectiveFrom = dto.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow),
            IsActive = dto.IsActive
        };

        _db.Tariffs.Add(tariff);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = tariff.Id }, tariff);
    }

    [HttpPatch("{id:int}")]
    public async Task<ActionResult<Tariff>> Update(int id, [FromBody] TariffUpdateDto dto)
    {
        var tariff = await _db.Tariffs.FindAsync(id);
        if (tariff is null)
            return NotFound(new { detail = $"Тариф #{id} не найден." });

        if (!string.IsNullOrWhiteSpace(dto.Title)) tariff.Title = dto.Title.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Unit)) tariff.Unit = dto.Unit.Trim();
        if (dto.RatePerUnit.HasValue && dto.RatePerUnit.Value >= 0) tariff.RatePerUnit = dto.RatePerUnit.Value;
        if (dto.FixedFee.HasValue && dto.FixedFee.Value >= 0) tariff.FixedFee = dto.FixedFee.Value;
        if (!string.IsNullOrWhiteSpace(dto.BillingMode)) tariff.BillingMode = dto.BillingMode.Trim();
        if (dto.EffectiveFrom.HasValue) tariff.EffectiveFrom = dto.EffectiveFrom.Value;
        if (dto.IsActive.HasValue) tariff.IsActive = dto.IsActive.Value;

        await _db.SaveChangesAsync();
        return Ok(tariff);
    }
}
