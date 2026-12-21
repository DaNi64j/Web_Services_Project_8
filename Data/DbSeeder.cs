using Microsoft.EntityFrameworkCore;
using UtilityBilling.Dtos;
using UtilityBilling.Models;
using UtilityBilling.Services;

namespace UtilityBilling.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db, BillingService billing, bool reset = false)
    {
        if (reset)
        {
            await db.Database.EnsureDeletedAsync();
        }

        await db.Database.EnsureCreatedAsync();

        if (await db.Accounts.AnyAsync())
            return;

        var tariffs = new List<Tariff>
        {
            new() { ServiceType = "cold_water", Title = "Холодная вода", Unit = "м³", RatePerUnit = 118.50m, FixedFee = 0m, BillingMode = "meter", EffectiveFrom = new DateOnly(2026, 1, 1) },
            new() { ServiceType = "hot_water", Title = "Горячая вода", Unit = "м³", RatePerUnit = 540.00m, FixedFee = 0m, BillingMode = "meter", EffectiveFrom = new DateOnly(2026, 1, 1) },
            new() { ServiceType = "electricity", Title = "Электроэнергия", Unit = "кВт·ч", RatePerUnit = 31.40m, FixedFee = 0m, BillingMode = "meter", EffectiveFrom = new DateOnly(2026, 1, 1) },
            new() { ServiceType = "gas", Title = "Природный газ", Unit = "м³", RatePerUnit = 34.20m, FixedFee = 150.00m, BillingMode = "meter", EffectiveFrom = new DateOnly(2026, 1, 1) },
            new() { ServiceType = "heating", Title = "Центральное отопление", Unit = "м²", RatePerUnit = 165.00m, FixedFee = 0m, BillingMode = "area", EffectiveFrom = new DateOnly(2026, 1, 1) }
        };
        db.Tariffs.AddRange(tariffs);

        var accounts = new List<Account>
        {
            new() { AccountNumber = "LS-1001", OwnerName = "Тимошенко Даниил Геннадьевич", Address = "г. Алматы, ул. Сатпаева, д. 22, кв. 14", AreaSqm = 64.50m, ResidentsCount = 3 },
            new() { AccountNumber = "LS-1002", OwnerName = "Ахметова Айгуль Сериковна", Address = "г. Алматы, пр. Абая, д. 44, кв. 88", AreaSqm = 78.00m, ResidentsCount = 4 },
            new() { AccountNumber = "LS-1003", OwnerName = "Нурланов Тимур Ерланович", Address = "г. Алматы, пр. Достык, д. 105, кв. 31", AreaSqm = 52.00m, ResidentsCount = 2 },
            new() { AccountNumber = "LS-1004", OwnerName = "Соколова Елена Викторовна", Address = "г. Алматы, ул. Розыбакиева, д. 72, кв. 5", AreaSqm = 46.50m, ResidentsCount = 1 }
        };
        db.Accounts.AddRange(accounts);
        await db.SaveChangesAsync();

        var a1 = accounts[0];
        var a2 = accounts[1];
        var a3 = accounts[2];
        var a4 = accounts[3];

        var metersSpec = new (int AccountId, string Service, string Serial, decimal Initial, (string Period, decimal Value)[] Readings)[]
        {
            (a1.Id, "cold_water", "CW-2026-1001", 140m, [("2026-10", 149.5m), ("2026-11", 158.2m), ("2026-12", 167.8m)]),
            (a1.Id, "hot_water", "HW-2026-1001", 82m, [("2026-10", 87.4m), ("2026-11", 93.1m), ("2026-12", 99.0m)]),
            (a1.Id, "electricity", "EL-2026-1001", 3420m, [("2026-10", 3650m), ("2026-11", 3910m), ("2026-12", 4195m)]),

            (a2.Id, "cold_water", "CW-2026-1002", 210m, [("2026-10", 224m), ("2026-11", 239.5m), ("2026-12", 253m)]),
            (a2.Id, "hot_water", "HW-2026-1002", 115m, [("2026-10", 123.5m), ("2026-11", 132m), ("2026-12", 141.2m)]),
            (a2.Id, "electricity", "EL-2026-1002", 5100m, [("2026-10", 5440m), ("2026-11", 5810m), ("2026-12", 6190m)]),
            (a2.Id, "gas", "GS-2026-1002", 60m, [("2026-10", 74.5m), ("2026-11", 91m), ("2026-12", 108.5m)]),

            (a3.Id, "cold_water", "CW-2026-1003", 95m, [("2026-10", 101.2m), ("2026-11", 107.8m)]),
            (a3.Id, "electricity", "EL-2026-1003", 1980m, [("2026-10", 2150m), ("2026-11", 2340m)]),

            (a4.Id, "cold_water", "CW-2026-1004", 54m, [("2026-10", 58m), ("2026-11", 62.3m)]),
            (a4.Id, "hot_water", "HW-2026-1004", 31m, [("2026-10", 34.2m), ("2026-11", 37.6m)]),
            (a4.Id, "electricity", "EL-2026-1004", 1240m, [("2026-10", 1375m), ("2026-11", 1520m)])
        };

        foreach (var spec in metersSpec)
        {
            var meter = new Meter
            {
                AccountId = spec.AccountId,
                ServiceType = spec.Service,
                SerialNumber = spec.Serial,
                InitialReading = spec.Initial,
                InstalledAt = new DateOnly(2025, 9, 1)
            };
            db.Meters.Add(meter);
            await db.SaveChangesAsync();

            foreach (var (period, val) in spec.Readings)
            {
                var p = period.Split('-');
                await billing.SubmitReadingAsync(new ReadingCreateDto(
                    meter.Id,
                    period,
                    val,
                    new DateOnly(int.Parse(p[0]), int.Parse(p[1]), 24)));
            }
        }

        string[] methods = ["kaspi", "card", "kaspi", "bank_transfer"];
        for (var i = 0; i < accounts.Count; i++)
        {
            var invOct = await billing.GenerateInvoiceAsync(accounts[i].Id, "2026-10");
            await billing.RecordPaymentAsync(invOct.Id, new PaymentCreateDto(invOct.TotalAmount, methods[i], $"DEMO-OCT-{accounts[i].AccountNumber}"));
        }

        var invNov1 = await billing.GenerateInvoiceAsync(a1.Id, "2026-11");
        await billing.RecordPaymentAsync(invNov1.Id, new PaymentCreateDto(invNov1.TotalAmount, "kaspi", "DEMO-NOV-LS-1001"));

        var invNov2 = await billing.GenerateInvoiceAsync(a2.Id, "2026-11");
        await billing.RecordPaymentAsync(invNov2.Id, new PaymentCreateDto(15000m, "card", "DEMO-NOV-LS-1002-PART"));

        await billing.GenerateInvoiceAsync(a3.Id, "2026-11");

        var invNov4 = await billing.GenerateInvoiceAsync(a4.Id, "2026-11");
        await billing.RecordPaymentAsync(invNov4.Id, new PaymentCreateDto(8000m, "kaspi", "DEMO-NOV-LS-1004-PART"));
    }
}
