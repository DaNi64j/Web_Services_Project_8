using Microsoft.EntityFrameworkCore;
using UtilityBilling.Data;
using UtilityBilling.Dtos;
using UtilityBilling.Models;

namespace UtilityBilling.Services;

public class ServiceException : Exception
{
    public int StatusCode { get; }

    public ServiceException(int statusCode, string message) : base(message)
    {
        StatusCode = statusCode;
    }
}

public class BillingService
{
    private readonly AppDbContext _db;

    public BillingService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<MeterReading?> GetLatestReadingAsync(int meterId)
    {
        return await _db.MeterReadings
            .Where(r => r.MeterId == meterId)
            .OrderByDescending(r => r.Period)
            .ThenByDescending(r => r.Id)
            .FirstOrDefaultAsync();
    }

    public async Task<MeterReading> SubmitReadingAsync(ReadingCreateDto dto)
    {
        var meter = await _db.Meters.FindAsync(dto.MeterId);
        if (meter is null)
            throw new ServiceException(404, $"Счётчик #{dto.MeterId} не найден.");

        if (!meter.IsActive)
            throw new ServiceException(400, $"Счётчик '{meter.SerialNumber}' деактивирован.");

        var duplicate = await _db.MeterReadings.AnyAsync(r => r.MeterId == meter.Id && r.Period == dto.Period);
        if (duplicate)
            throw new ServiceException(409, $"Показания для счётчика '{meter.SerialNumber}' за {dto.Period} уже переданы.");

        var latest = await GetLatestReadingAsync(meter.Id);
        if (latest is not null && string.CompareOrdinal(dto.Period, latest.Period) < 0)
            throw new ServiceException(400, $"Нельзя передать показания за {dto.Period}, так как уже есть более поздний период {latest.Period}.");

        var previousValue = Math.Round(latest?.Value ?? meter.InitialReading, 3, MidpointRounding.AwayFromZero);
        var currentValue = Math.Round(dto.Value, 3, MidpointRounding.AwayFromZero);

        if (currentValue < previousValue)
            throw new ServiceException(400, $"Новое показание ({currentValue}) не может быть меньше предыдущего ({previousValue}).");

        var reading = new MeterReading
        {
            MeterId = meter.Id,
            Period = dto.Period,
            ReadingDate = dto.ReadingDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
            Value = currentValue,
            PreviousValue = previousValue,
            Consumption = Math.Round(currentValue - previousValue, 3, MidpointRounding.AwayFromZero)
        };

        _db.MeterReadings.Add(reading);
        await _db.SaveChangesAsync();
        return reading;
    }

    public async Task<Invoice> GenerateInvoiceAsync(int accountId, string period)
    {
        var account = await _db.Accounts.FindAsync(accountId);
        if (account is null)
            throw new ServiceException(404, $"Лицевой счёт #{accountId} не найден.");

        if (!account.IsActive)
            throw new ServiceException(400, $"Лицевой счёт '{account.AccountNumber}' неактивен.");

        var existing = await _db.Invoices.FirstOrDefaultAsync(i => i.AccountId == account.Id && i.Period == period);
        if (existing is not null)
            throw new ServiceException(409, $"Квитанция для счёта '{account.AccountNumber}' за {period} уже существует ({existing.InvoiceNumber}).");

        var (periodEnd, dueDate) = GetPeriodBounds(period);
        var tariffs = await GetActiveTariffsMapAsync(periodEnd);
        if (tariffs.Count == 0)
            throw new ServiceException(400, "Нет действующих тарифов на указанный период.");

        var items = new List<InvoiceItem>();

        var meters = await _db.Meters
            .Where(m => m.AccountId == account.Id && m.IsActive)
            .OrderBy(m => m.Id)
            .ToListAsync();

        foreach (var meter in meters)
        {
            if (!tariffs.TryGetValue(meter.ServiceType, out var tariff) || tariff.BillingMode != "meter")
                continue;

            var reading = await _db.MeterReadings
                .FirstOrDefaultAsync(r => r.MeterId == meter.Id && r.Period == period);

            if (reading is null)
                continue;

            var amount = Money(reading.Consumption * tariff.RatePerUnit + tariff.FixedFee);
            items.Add(new InvoiceItem
            {
                ServiceType = tariff.ServiceType,
                ServiceTitle = tariff.Title,
                Unit = tariff.Unit,
                Quantity = reading.Consumption,
                RatePerUnit = tariff.RatePerUnit,
                FixedFee = tariff.FixedFee,
                Amount = amount,
                MeterSerial = meter.SerialNumber
            });
        }

        foreach (var tariff in tariffs.Values)
        {
            decimal qty;
            if (tariff.BillingMode == "area")
                qty = account.AreaSqm;
            else if (tariff.BillingMode == "per_resident")
                qty = account.ResidentsCount;
            else
                continue;

            var amount = Money(qty * tariff.RatePerUnit + tariff.FixedFee);
            items.Add(new InvoiceItem
            {
                ServiceType = tariff.ServiceType,
                ServiceTitle = tariff.Title,
                Unit = tariff.Unit,
                Quantity = qty,
                RatePerUnit = tariff.RatePerUnit,
                FixedFee = tariff.FixedFee,
                Amount = amount,
                MeterSerial = null
            });
        }

        if (items.Count == 0)
            throw new ServiceException(400, $"Нет данных для расчёта по счёту '{account.AccountNumber}' за {period}.");

        var total = Money(items.Sum(i => i.Amount));
        var invoice = new Invoice
        {
            InvoiceNumber = $"INV-{period.Replace("-", "")}-{account.Id:D4}",
            AccountId = account.Id,
            Period = period,
            TotalAmount = total,
            PaidAmount = 0m,
            Status = total == 0m ? "paid" : "unpaid",
            DueDate = dueDate,
            Items = items
        };

        _db.Invoices.Add(invoice);
        await _db.SaveChangesAsync();
        return invoice;
    }

    public async Task<InvoiceBatchResultDto> GenerateBatchAsync(string period)
    {
        var accounts = await _db.Accounts
            .Where(a => a.IsActive)
            .OrderBy(a => a.Id)
            .ToListAsync();

        var created = new List<InvoiceDto>();
        var skipped = new List<BatchSkippedDto>();

        foreach (var acc in accounts)
        {
            try
            {
                var inv = await GenerateInvoiceAsync(acc.Id, period);
                created.Add(ToInvoiceDto(inv));
            }
            catch (ServiceException ex)
            {
                skipped.Add(new BatchSkippedDto(acc.Id, acc.AccountNumber, ex.Message));
            }
        }

        return new InvoiceBatchResultDto(period, created, skipped);
    }

    public async Task<(Payment Payment, Invoice Invoice)> RecordPaymentAsync(int invoiceId, PaymentCreateDto dto)
    {
        var invoice = await _db.Invoices.FindAsync(invoiceId);
        if (invoice is null)
            throw new ServiceException(404, $"Квитанция #{invoiceId} не найдена.");

        var remaining = Money(invoice.TotalAmount - invoice.PaidAmount);
        if (invoice.Status == "paid" || remaining <= 0m)
            throw new ServiceException(400, $"Квитанция {invoice.InvoiceNumber} уже полностью оплачена.");

        var amount = Money(dto.Amount);
        if (amount > remaining)
            throw new ServiceException(400, $"Сумма оплаты ({amount} ₸) превышает остаток ({remaining} ₸).");

        var reference = string.IsNullOrWhiteSpace(dto.Reference)
            ? $"PAY-{invoice.Id:D4}-{DateTime.UtcNow:yyyyMMddHHmmss}"
            : dto.Reference.Trim();

        var payment = new Payment
        {
            InvoiceId = invoice.Id,
            Amount = amount,
            PaymentMethod = string.IsNullOrWhiteSpace(dto.PaymentMethod) ? "kaspi" : dto.PaymentMethod.Trim(),
            Reference = reference
        };

        _db.Payments.Add(payment);

        invoice.PaidAmount = Money(invoice.PaidAmount + amount);
        invoice.Status = invoice.PaidAmount >= invoice.TotalAmount ? "paid" : "partial";

        await _db.SaveChangesAsync();
        return (payment, invoice);
    }

    public static InvoiceDto ToInvoiceDto(Invoice inv)
    {
        var balance = Math.Max(0m, Money(inv.TotalAmount - inv.PaidAmount));
        var items = inv.Items
            .Select(it => new InvoiceItemDto(
                it.Id, it.ServiceType, it.ServiceTitle, it.Unit,
                it.Quantity, it.RatePerUnit, it.FixedFee, it.Amount, it.MeterSerial))
            .ToList();

        return new InvoiceDto(
            inv.Id, inv.InvoiceNumber, inv.AccountId, inv.Period,
            inv.TotalAmount, inv.PaidAmount, balance, inv.Status,
            inv.IssuedAt, inv.DueDate, items);
    }

    private async Task<Dictionary<string, Tariff>> GetActiveTariffsMapAsync(DateOnly periodEnd)
    {
        var list = await _db.Tariffs
            .Where(t => t.IsActive && t.EffectiveFrom <= periodEnd)
            .OrderByDescending(t => t.EffectiveFrom)
            .ThenByDescending(t => t.Id)
            .ToListAsync();

        var result = new Dictionary<string, Tariff>();
        foreach (var t in list)
        {
            result.TryAdd(t.ServiceType, t);
        }
        return result;
    }

    private static (DateOnly PeriodEnd, DateOnly DueDate) GetPeriodBounds(string period)
    {
        var parts = period.Split('-');
        var year = int.Parse(parts[0]);
        var month = int.Parse(parts[1]);
        var lastDay = DateTime.DaysInMonth(year, month);
        var periodEnd = new DateOnly(year, month, lastDay);

        var nextYear = month == 12 ? year + 1 : year;
        var nextMonth = month == 12 ? 1 : month + 1;
        var dueDate = new DateOnly(nextYear, nextMonth, 25);

        return (periodEnd, dueDate);
    }

    private static decimal Money(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
