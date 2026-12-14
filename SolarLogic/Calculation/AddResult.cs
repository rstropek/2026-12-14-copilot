namespace SolarLogic.Calculation;

/// <summary>Every outcome of <see cref="ICalculator.Add"/>. The compiler makes callers handle all of them.</summary>
public readonly union AddResult(Sum, LimitExceeded);

public sealed record Sum(int Value);

/// <summary>The sum is below -<paramref name="Limit"/> or above <paramref name="Limit"/>.</summary>
public sealed record LimitExceeded(int Limit);
