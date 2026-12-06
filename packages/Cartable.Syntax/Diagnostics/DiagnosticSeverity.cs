namespace Cartable.Syntax;

/// <summary>
/// How serious a diagnostic is by default. The code of a diagnostic never depends on it: a project will raise or lower
/// the severity of a lint in cartable.toml (P4), with the same code.
/// </summary>
public enum DiagnosticSeverity
{
    /// <summary>The program is wrong: the command fails.</summary>
    Error,

    /// <summary>
    /// The program may be wrong, or could be clearer: the command still succeeds, but <c>cartable fmt --check</c>, which
    /// fails on a warning of the style family.
    /// </summary>
    Warning,
}
