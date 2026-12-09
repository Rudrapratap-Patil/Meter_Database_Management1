using MDMS.Application.BillingContracts;
using Xunit;

namespace MDMS.UnitTests;

public sealed class ElectricityBillCalculatorTests
{
    [Fact]
    public void ZeroUnitsChargedOnlyFixedAndTax()
    {
        var bill = ElectricityBillCalculator.CalculateBill(0, ElectricityTariff.Official);
        Assert.Equal(0m, bill.EnergyCharge);
        Assert.Equal(50m, bill.FixedCharge);
        Assert.Equal(2.5m, bill.ElectricityTax);
        Assert.Equal(52.5m, bill.Total);
    }

    [Fact]
    public void FirstSlabBoundaryIs100Units() => Assert.Equal(420m,
        ElectricityBillCalculator.CalculateBill(100, ElectricityTariff.Official).Total);

    [Fact]
    public void Unit101UsesSecondSlab() => Assert.Equal(425.04m,
        ElectricityBillCalculator.CalculateBill(101, ElectricityTariff.Official).Total);

    [Fact]
    public void SecondSlabBoundaryIs200Units() => Assert.Equal(924m,
        ElectricityBillCalculator.CalculateBill(200, ElectricityTariff.Official).Total);

    [Fact]
    public void Unit201UsesRemainingSlab() => Assert.Equal(930.3m,
        ElectricityBillCalculator.CalculateBill(201, ElectricityTariff.Official).Total);

    [Fact]
    public void Phase3Example256UnitsIs127680() => Assert.Equal(1276.8m,
        ElectricityBillCalculator.CalculateBill(256, ElectricityTariff.Official).Total);

    [Fact]
    public void NegativeUnitsAreRejected() => Assert.Throws<ArgumentOutOfRangeException>(() =>
        ElectricityBillCalculator.CalculateBill(-0.001m, ElectricityTariff.Official));

    [Fact]
    public void ZeroSlabSizeIsRejected() => Assert.Throws<ArgumentException>(() =>
        ElectricityBillCalculator.CalculateBill(1, ElectricityTariff.Official with { FirstSlabUnits = 0 }));

    [Fact]
    public void NegativeRatesAreRejected() => Assert.Throws<ArgumentException>(() =>
        ElectricityBillCalculator.CalculateBill(1, ElectricityTariff.Official with { RemainingRate = -1 }));

    [Fact]
    public void TotalRoundsOnceToCurrencyPrecision() => Assert.Equal(52.51m,
        ElectricityBillCalculator.CalculateBill(0.001m, ElectricityTariff.Official with { ElectricityTaxRate = 0.0501m }).Total);
}
