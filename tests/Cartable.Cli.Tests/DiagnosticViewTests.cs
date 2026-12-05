using Cartable.Cli.Output;
using Cartable.Syntax;
using Xunit;

namespace Cartable.Cli.Tests;

/// <summary>The colors of a diagnostic in a terminal.</summary>
public sealed class DiagnosticViewTests
{
    // An error shows in the color of errors, a warning in the color that asks for attention.
    [Theory]
    [InlineData(DiagnosticStyle.Error)]
    [InlineData(DiagnosticStyle.Warning)]
    public void A_diagnostic_takes_the_color_of_its_severity(DiagnosticStyle style) =>
        Assert.Equal(style == DiagnosticStyle.Error ? Theme.Error : Theme.Attention, DiagnosticView.StyleOf(style));
}
