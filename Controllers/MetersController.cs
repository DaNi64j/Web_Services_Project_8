using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UtilityBilling.Data;
using UtilityBilling.Dtos;
using UtilityBilling.Models;

namespace UtilityBilling.Controllers;

[ApiController]
[Route("api/v1/meters")]
public class MetersController : ControllerBase
{
    private readonly AppDbContext _db;

    public MetersController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<List<MeterDto>>> GetAll(
        [FromQuery] int? accountId,
        [FromQuery] string? serviceType,
        [FromQuery] bool? isActive)
    {
        var query = _db.Meters.AsQueryable();

        if (accountId.HasValue)
            query = query.Where(m => m.AccountId == accountId.Value);

        if (!string.IsNullOrWhiteSpace(serviceType))
            query = query.Where(m => m.ServiceType == serviceType);

        if (isActive.HasValue)
            query = query.Where(m => m.IsActive == isActive.Value);

        var list = await query
            .OrderBy(m => m.AccountId)
            .ThenBy(m => m.Id)
            .Select(m => ToDto(m))
            .ToListAsync();

        return Ok(list);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<MeterDto>> GetById(int id)
    {
        var meter = await _db.Meters.FindAsync(id);
        if (meter is null)
            return NotFound(new { detail = $"Счётчик #{id} не найден." });

        return Ok(ToDto(meter));
    }

    [HttpPost]
    public async Task<ActionResult<MeterDto>> Create([FromBody] MeterCreateDto dto)
    {
        var accountExists = await _db.Accounts.AnyAsync(a => a.Id == dto.AccountId);
        if (!accountExists)
            return NotFound(new { detail = $"Лицевой счёт #{dto.AccountId} не найден." });

        var serialExists = await _db.Meters.AnyAsync(m => m.SerialNumber == dto.SerialNumber);
        if (serialExists)
            return Conflict(new { detail = $"Счётчик с номером '{dto.SerialNumber}' уже зарегистрирован." });

        var meter = new Meter
        {
            AccountId = dto.AccountId,
            ServiceType = dto.ServiceType.Trim(),
            SerialNumber = dto.SerialNumber.Trim(),
            InitialReading = dto.InitialReading,
            InstalledAt = dto.InstalledAt ?? DateOnly.FromDateTime(DateTime.UtcNow)
        };

        _db.Meters.Add(meter);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = meter.Id }, ToDto(meter));
    }

    [HttpPatch("{id:int}")]
    public async Task<ActionResult<MeterDto>> Update(int id, [FromBody] MeterUpdateDto dto)
    {
        var meter = await _db.Meters.FindAsync(id);
        if (meter is null)
            return NotFound(new { detail = $"Счётчик #{id} не найден." });

        if (dto.IsActive.HasValue) meter.IsActive = dto.IsActive.Value;
        if (dto.InstalledAt.HasValue) meter.InstalledAt = dto.InstalledAt.Value;

        await _db.SaveChangesAsync();
        return Ok(ToDto(meter));
    }

    private static MeterDto ToDto(Meter m) =>
        new(m.Id, m.AccountId, m.ServiceType, m.SerialNumber, m.InitialReading, m.InstalledAt, m.IsActive);
}
