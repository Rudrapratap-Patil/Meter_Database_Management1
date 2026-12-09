namespace MDMS.Application.BillingContracts;

public sealed record ElectricityTariff(
    decimal FirstSlabUnits,
    decimal FirstSlabRate,
    decimal SecondSlabUnits,
    decimal SecondSlabRate,
    decimal RemainingRate,
    decimal MonthlyFixedCharge,
    decimal ElectricityTaxRate,
    decimal LateFee)
{
    public static ElectricityTariff Official { get; } = new(100m, 3.50m, 100m, 4.80m, 6.00m, 50m, 0.05m, 25m);
}

public sealed record BillCalculation(decimal EnergyCharge, decimal FixedCharge, decimal ElectricityTax, decimal Total);

/// <summary>Pure tariff calculation shared by monthly billing and daily cost allocation.</summary>
public static class ElectricityBillCalculator
{
    public static BillCalculation CalculateBill(decimal units, ElectricityTariff tariff)
    {
        ArgumentNullException.ThrowIfNull(tariff);
        if (units < 0) throw new ArgumentOutOfRangeException(nameof(units), "Units cannot be negative.");
        if (tariff.FirstSlabUnits <= 0 || tariff.SecondSlabUnits <= 0 || tariff.FirstSlabRate < 0 ||
            tariff.SecondSlabRate < 0 || tariff.RemainingRate < 0 || tariff.MonthlyFixedCharge < 0 ||
            tariff.ElectricityTaxRate < 0 || tariff.LateFee < 0)
            throw new ArgumentException("Tariff values must be non-negative and slab sizes must be positive.", nameof(tariff));

        decimal first = Math.Min(units, tariff.FirstSlabUnits);
        decimal second = Math.Min(Math.Max(units - tariff.FirstSlabUnits, 0), tariff.SecondSlabUnits);
        decimal remaining = Math.Max(units - tariff.FirstSlabUnits - tariff.SecondSlabUnits, 0);
        decimal energy = first * tariff.FirstSlabRate + second * tariff.SecondSlabRate + remaining * tariff.RemainingRate;
        decimal tax = (energy + tariff.MonthlyFixedCharge) * tariff.ElectricityTaxRate;
        return new(energy, tariff.MonthlyFixedCharge, tax, decimal.Round(energy + tariff.MonthlyFixedCharge + tax, 2, MidpointRounding.AwayFromZero));
    }
}
