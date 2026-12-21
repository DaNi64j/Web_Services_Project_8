using System.ComponentModel.DataAnnotations;

namespace UtilityBilling.Dtos;

public record AccountCreateDto(
    [Required, MinLength(3), MaxLength(32)] string AccountNumber,
    [Required, MinLength(2), MaxLength(120)] string OwnerName,
    [Required, MinLength(5), MaxLength(255)] string Address,
    [Range(1, 10000)] decimal AreaSqm,
    [Range(1, 50)] int ResidentsCount = 1
);

public record AccountUpdateDto(
    string? OwnerName,
    string? Address,
    decimal? AreaSqm,
    int? ResidentsCount,
    bool? IsActive
);

public record AccountDto(
    int Id,
    string AccountNumber,
    string OwnerName,
    string Address,
    decimal AreaSqm,
    int ResidentsCount,
    bool IsActive,
    DateTime CreatedAt
);

public record TariffCreateDto(
    [Required] string ServiceType,
    [Required] string Title,
    [Required] string Unit,
    [Range(0, 1000000)] decimal RatePerUnit,
    [Range(0, 1000000)] decimal FixedFee = 0,
    string BillingMode = "meter",
    DateOnly? EffectiveFrom = null,
    bool IsActive = true
);

public record TariffUpdateDto(
    string? Title,
    string? Unit,
    decimal? RatePerUnit,
    decimal? FixedFee,
    string? BillingMode,
    DateOnly? EffectiveFrom,
    bool? IsActive
);

public record MeterCreateDto(
    [Range(1, int.MaxValue)] int AccountId,
    [Required] string ServiceType,
    [Required, MinLength(3), MaxLength(64)] string SerialNumber,
    [Range(0, 10000000)] decimal InitialReading = 0,
    DateOnly? InstalledAt = null
);

public record MeterUpdateDto(
    bool? IsActive,
    DateOnly? InstalledAt
);

public record MeterDto(
    int Id,
    int AccountId,
    string ServiceType,
    string SerialNumber,
    decimal InitialReading,
    DateOnly InstalledAt,
    bool IsActive
);

public record AccountSummaryDto(
    AccountDto Account,
    List<MeterDto> Meters,
    decimal TotalBilled,
    decimal TotalPaid,
    decimal BalanceDue,
    int UnpaidInvoicesCount
);

public record ReadingCreateDto(
    [Range(1, int.MaxValue)] int MeterId,
    [Required, RegularExpression(@"^\d{4}-(0[1-9]|1[0-2])$")] string Period,
    [Range(0, 100000000)] decimal Value,
    DateOnly? ReadingDate = null
);

public record ReadingDto(
    int Id,
    int MeterId,
    string Period,
    DateOnly ReadingDate,
    decimal Value,
    decimal PreviousValue,
    decimal Consumption,
    DateTime CreatedAt
);

public record LatestReadingDto(
    int MeterId,
    string SerialNumber,
    string ServiceType,
    string? LastPeriod,
    decimal LastValue
);

public record InvoiceGenerateDto(
    [Range(1, int.MaxValue)] int AccountId,
    [Required, RegularExpression(@"^\d{4}-(0[1-9]|1[0-2])$")] string Period
);

public record InvoiceBatchGenerateDto(
    [Required, RegularExpression(@"^\d{4}-(0[1-9]|1[0-2])$")] string Period
);

public record InvoiceItemDto(
    int Id,
    string ServiceType,
    string ServiceTitle,
    string Unit,
    decimal Quantity,
    decimal RatePerUnit,
    decimal FixedFee,
    decimal Amount,
    string? MeterSerial
);

public record InvoiceDto(
    int Id,
    string InvoiceNumber,
    int AccountId,
    string Period,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal BalanceDue,
    string Status,
    DateTime IssuedAt,
    DateOnly DueDate,
    List<InvoiceItemDto> Items
);

public record BatchSkippedDto(int AccountId, string AccountNumber, string Reason);

public record InvoiceBatchResultDto(
    string Period,
    List<InvoiceDto> Created,
    List<BatchSkippedDto> Skipped
);

public record PaymentCreateDto(
    [Range(0.01, 100000000)] decimal Amount,
    string PaymentMethod = "kaspi",
    string? Reference = null
);

public record PaymentDto(
    int Id,
    int InvoiceId,
    decimal Amount,
    string PaymentMethod,
    string? Reference,
    DateTime PaidAt
);

public record PaymentReceiptDto(
    PaymentDto Payment,
    int InvoiceId,
    string InvoiceNumber,
    string InvoiceStatus,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal BalanceDue
);

public record ServiceStatsDto(
    string ServiceType,
    string ServiceTitle,
    string Unit,
    decimal TotalQuantity,
    decimal TotalAmount
);

public record BillingStatsDto(
    string? Period,
    int AccountsTotal,
    int ActiveAccounts,
    int MetersTotal,
    int InvoicesTotal,
    int InvoicesPaid,
    int InvoicesPartial,
    int InvoicesUnpaid,
    decimal TotalBilled,
    decimal TotalPaid,
    decimal TotalDebt,
    double CollectionRatePercent,
    List<ServiceStatsDto> ByService
);
