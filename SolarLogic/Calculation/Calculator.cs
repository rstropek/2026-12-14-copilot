namespace SolarLogic.Calculation;

public sealed class Calculator : ICalculator
{
    /// <summary>Largest absolute value of operands and sums.</summary>
    public const int Limit = 1_000_000;

    public AddResult Add(int a, int b)
    {
        long sum = (long)a + b;
        return sum is >= -Limit and <= Limit ? new Sum((int)sum) : new LimitExceeded(Limit);
    }
}
