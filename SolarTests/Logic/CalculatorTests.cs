using SolarLogic.Calculation;

namespace SolarTests.Logic;

public sealed class CalculatorTests
{
    private readonly Calculator _calculator = new();

    [Theory]
    [InlineData(2, 3, 5)]
    [InlineData(-2, 2, 0)]
    [InlineData(Calculator.Limit, 0, Calculator.Limit)]
    public void Add_WithinLimit_ReturnsSum(int a, int b, int expected)
    {
        Assert.Equal(new Sum(expected), _calculator.Add(a, b));
    }

    [Theory]
    [InlineData(Calculator.Limit, 1)]
    [InlineData(-Calculator.Limit, -1)]
    [InlineData(int.MaxValue, 1)]
    public void Add_OutsideLimit_ReturnsLimitExceeded(int a, int b)
    {
        Assert.Equal(new LimitExceeded(Calculator.Limit), _calculator.Add(a, b));
    }
}
