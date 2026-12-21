namespace UtilityBilling.Models;

public class Account
{
    public int Id { get; set; }
    public string AccountNumber { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public decimal AreaSqm { get; set; }
    public int ResidentsCount { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Meter> Meters { get; set; } = new();
    public List<Invoice> Invoices { get; set; } = new();
}

public class Tariff
{
    public int Id { get; set; }
    public string ServiceType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal RatePerUnit { get; set; }
    public decimal FixedFee { get; set; }
    public string BillingMode { get; set; } = "meter";
    public DateOnly EffectiveFrom { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public bool IsActive { get; set; } = true;
}

public class Meter
{
    public int Id { get; set; }
    public int AccountId { get; set; }
    public string ServiceType { get; set; } = string.Empty;
    public string SerialNumber { get; set; } = string.Empty;
    public decimal InitialReading { get; set; }
    public DateOnly InstalledAt { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public bool IsActive { get; set; } = true;

    public Account? Account { get; set; }
    public List<MeterReading> Readings { get; set; } = new();
}

public class MeterReading
{
    public int Id { get; set; }
    public int MeterId { get; set; }
    public string Period { get; set; } = string.Empty;
    public DateOnly ReadingDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public decimal Value { get; set; }
    public decimal PreviousValue { get; set; }
    public decimal Consumption { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Meter? Meter { get; set; }
}

public class Invoice
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public int AccountId { get; set; }
    public string Period { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public string Status { get; set; } = "unpaid";
    public DateTime IssuedAt { get; set; } = DateTime.UtcNow;
    public DateOnly DueDate { get; set; }

    public Account? Account { get; set; }
    public List<InvoiceItem> Items { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();
}

public class InvoiceItem
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public string ServiceType { get; set; } = string.Empty;
    public string ServiceTitle { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal RatePerUnit { get; set; }
    public decimal FixedFee { get; set; }
    public decimal Amount { get; set; }
    public string? MeterSerial { get; set; }

    public Invoice? Invoice { get; set; }
}

public class Payment
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = "kaspi";
    public string? Reference { get; set; }
    public DateTime PaidAt { get; set; } = DateTime.UtcNow;

    public Invoice? Invoice { get; set; }
}
