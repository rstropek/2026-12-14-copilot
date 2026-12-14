namespace SolarLogic.Panels;

/// <summary>A type of solar panel that can be placed on a roof.</summary>
public sealed record PanelType(string Id, string Name, int WidthMm, int HeightMm, int PowerWp, decimal WeightKg, decimal PriceEur)
{
    /// <summary>Power per area at 1000 W/m² irradiance, in percent with one decimal. Calculated, never stored.</summary>
    public decimal EfficiencyPercent =>
        decimal.Round(PowerWp * 100_000m / (WidthMm * HeightMm), 1, MidpointRounding.AwayFromZero);
}

/// <summary>Values of a panel type as entered by a user: anything may be missing or invalid.</summary>
public sealed record PanelTypeDraft(string? Name, int? WidthMm, int? HeightMm, int? PowerWp, decimal? WeightKg, decimal? PriceEur);
