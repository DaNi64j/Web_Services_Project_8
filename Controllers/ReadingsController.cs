using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UtilityBilling.Data;
using UtilityBilling.Dtos;
using UtilityBilling.Services;

namespace UtilityBilling.Controllers;

[ApiController]
[Route("api/v1/readings")]
public class ReadingsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly BillingService _billing;

    public ReadingsController(AppDbContext db, BillingService billing)
    {
        _db = db;
        _billing = billing;
    }

    [HttpGet]
    public async Task<ActionResult<List<ReadingDto>>> GetAll(
        [FromQuery] int? meterId,
        [FromQuery] int? accountId,
        [FromQuery] string? period)
    {
        var query = _db.MeterReadings.Include(r => r.Meter).AsQueryable();

        if (meterId.HasValue)
            query = query.Where(r => r.MeterId == meterId.Value);

        if (accountId.HasValue)
            query = query.Where(r => r.Meter != null && r.Meter.AccountId == accountId.Value);

        if (!string.IsNullOrWhiteSpace(period))
            query = query.Where(r => r.Period == period);

        var list = await query
            .OrderByDescending(r => r.Period)
            .ThenByDescending(r => r.Id)
            .Select(r => new ReadingDto(r.Id, r.MeterId, r.Period, r.ReadingDate, r.Value, r.PreviousValue, r.Consumption, r.CreatedAt))
            .ToListAsync();

        return Ok(list);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ReadingDto>> GetById(int id)
    {
        var r = await _db.MeterReadings.FindAsync(id);
        if (r is null)
            return NotFound(new { detail = $"Показание #{id} не найдено." });

        return Ok(new ReadingDto(r.Id, r.MeterId, r.Period, r.ReadingDate, r.Value, r.PreviousValue, r.Consumption, r.CreatedAt));
    }

    [HttpGet("meter/{meterId:int}/latest")]
    public async Task<ActionResult<LatestReadingDto>> GetLatest(int meterId)
    {
        var meter = await _db.Meters.FindAsync(meterId);
        if (meter is null)
            return NotFound(new { detail = $"Счётчик #{meterId} не найден." });

        var latest = await _billing.GetLatestReadingAsync(meterId);
        return Ok(new LatestReadingDto(
            meter.Id,
            meter.SerialNumber,
            meter.ServiceType,
            latest?.Period,
            latest?.Value ?? meter.InitialReading));
    }

    [HttpPost]
    public async Task<ActionResult<ReadingDto>> Create([FromBody] ReadingCreateDto dto)
    {
        try
        {
            var r = await _billing.SubmitReadingAsync(dto);
            var outDto = new ReadingDto(r.Id, r.MeterId, r.Period, r.ReadingDate, r.Value, r.PreviousValue, r.Consumption, r.CreatedAt);
            return CreatedAtAction(nameof(GetById), new { id = r.Id }, outDto);
        }
        catch (ServiceException ex)
        {
            return StatusCode(ex.StatusCode, new { detail = ex.Message });
        }
    }
}
