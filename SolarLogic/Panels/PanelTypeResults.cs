namespace SolarLogic.Panels;

/// <summary>Every outcome of <see cref="IPanelCatalog.FindAsync"/>.</summary>
public readonly union FindPanelTypeResult(PanelType, PanelTypeNotFound);

/// <summary>Every outcome of <see cref="IPanelCatalog.CreateAsync"/>.</summary>
public readonly union CreatePanelTypeResult(PanelType, PanelTypeRejected);

/// <summary>Every outcome of <see cref="IPanelCatalog.UpdateAsync"/>.</summary>
public readonly union UpdatePanelTypeResult(PanelType, PanelTypeNotFound, PanelTypeRejected);

/// <summary>Every outcome of <see cref="IPanelCatalog.DeleteAsync"/>.</summary>
public readonly union DeletePanelTypeResult(PanelTypeDeleted, PanelTypeNotFound, PanelTypeInUse);

public sealed record PanelTypeNotFound(string Id);

/// <summary>The draft breaks a rule. Key: property of <see cref="PanelTypeDraft"/>, value: German messages for the user.</summary>
public sealed record PanelTypeRejected(IReadOnlyDictionary<string, string[]> Errors);

public sealed record PanelTypeDeleted(string Id);

/// <summary>Projects still use the panel type, so it cannot be deleted. Names sorted.</summary>
public sealed record PanelTypeInUse(string Id, string Name, IReadOnlyList<string> ProjectNames);
