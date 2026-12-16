namespace FlowBlox.Core.Models.Project;

/// <summary>
/// Compares publishable content with the last loaded or published Project Space baseline.
/// </summary>
public enum ProjectSpaceContentState
{
    NotApplicable,
    Saved,
    LocalChanges,
    Unknown
}
