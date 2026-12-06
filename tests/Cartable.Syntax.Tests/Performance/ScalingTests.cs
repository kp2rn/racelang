using System.Diagnostics;
using System.Globalization;
using Xunit;

namespace Cartable.Syntax.Tests;

/// <summary>
/// Paths whose time once grew as the square of their input. Each test times its work at two sizes, n and 2n: twice the
/// input takes twice the time on a linear path and four times on a quadratic one, whatever the speed of the machine.
/// </summary>
[Collection(nameof(RunsAlone))]
public sealed class ScalingTests
{
    // Halfway between the 2 of a linear path and the 4 of a quadratic one: the noise of a loaded machine stays below it,
    // and the quadratic paths that these tests guard measured 3.5 and more at these sizes.
    const double Bound = 3;

    // Each run reads a new red tree: one already read keeps its nodes.
    [Fact]
    public void Reading_every_token_of_a_long_list_through_the_red_tree_is_linear() => AssertLinear(10_000, size =>
        {
            var green = SyntaxTree.Parse($"private const X is [{string.Join(", ", Enumerable.Repeat(1, size))}]\n").Root.Green;
            return () =>
            {
                foreach (var token in SyntaxNode.CreateRed(green, null, 0).DescendantTokens())
                    _ = token.Span;
            };
        });

    [Fact]
    public void Reading_every_declaration_of_a_long_file_is_linear() => AssertLinear(10_000, size =>
        {
            var green = SyntaxTree.Parse(string.Concat(Enumerable.Repeat("private const X is 1\n", size))).Root.Green;
            return () =>
            {
                foreach (var declaration in ((CompilationUnitSyntax)SyntaxNode.CreateRed(green, null, 0)).Declarations)
                    _ = declaration.Span;
            };
        });

    [Fact]
    public void Formatting_lists_nested_as_deep_as_the_parser_takes_is_linear() =>
        // 126 levels, the deepest the parser takes in a function, and half as many; formatted 20 times to last long
        // enough to time.
        AssertLinear(63, depth =>
        {
            var tree = SyntaxTree.Parse($"private fn main()\n    x is {new string('[', depth)}1{new string(']', depth)}\n");
            Assert.Empty(tree.Diagnostics);
            return () =>
            {
                for (var i = 0; i < 20; i++)
                    Formatter.Format(tree);
            };
        });

    [Fact]
    public void Formatting_a_long_sum_is_linear() => AssertLinear(5_000, terms =>
        {
            var tree = SyntaxTree.Parse($"private fn main()\n    x is 1{string.Concat(Enumerable.Repeat(" + 1", terms))}\n");
            return () => Formatter.Format(tree);
        });

    // A line of calls side by side, far wider than the limit: a round of the line width breaks them all, not one each.
    [Fact]
    public void Formatting_a_long_line_of_calls_is_linear() => AssertLinear(2_000, calls =>
        {
            var tree = SyntaxTree.Parse(
                $"private fn main()\n    x is f(1){string.Concat(Enumerable.Repeat(" + f(1)", calls))}\n"
            );
            return () => Formatter.Format(tree);
        });

    // Chains side by side on a line far wider than the limit: they are operands, after `not` or in parentheses too, which
    // do not break, and their lists break in one round, not a round each.
    [Theory]
    [InlineData("a.f(1).g(2)", " + ")]
    [InlineData("not a.f(1).g(2)", " and ")]
    [InlineData("(a.f(1).g(2))", " + ")]
    public void Formatting_a_long_line_of_chains_is_linear(string chain, string between) => AssertLinear(1_000, chains =>
        {
            var tree = SyntaxTree.Parse(
                $"private fn main()\n    x is {string.Join(between, Enumerable.Repeat(chain, chains + 1))}\n"
            );
            return () => Formatter.Format(tree);
        });

    [Fact]
    public void Formatting_a_long_run_of_doc_tags_is_linear() => AssertLinear(2_500, tags =>
        {
            var lines = Enumerable.Range(0, tags).Select(i => $"/// @param p{i} text {i}\n");
            var tree = SyntaxTree.Parse($"{string.Concat(lines)}public fn f()\n    pass\n");
            Assert.Empty(tree.Diagnostics);
            return () => Formatter.Format(tree);
        });

    [Fact]
    public void Laying_out_the_diagnostics_of_a_long_file_is_linear()
    {
        // One error moved to each line of a file of long lines: as many errors as the audit's broken file of 1 MB, then
        // twice as many.
        var diagnostic = SyntaxTree.Parse("private fn main()\n    mut x = 1\n").Diagnostics[0];
        var english = CultureInfo.GetCultureInfo("en");
        AssertLinear(2_448, size =>
        {
            var line = new string('x', 511) + "\n";
            var text = string.Concat(Enumerable.Repeat(line, size));
            var diagnostics = Enumerable
                .Range(0, size)
                .Select(i => diagnostic with { Span = new(i * line.Length + 4, 3) })
                .ToList();
            return () =>
            {
                foreach (var each in diagnostics)
                    DiagnosticFormatter.Layout(each, text, "main.race", english);
            };
        });
    }

    // The work of each size is built first, untimed; then the two sizes are timed in turn, so that a change of load on
    // the machine reaches both, and the best run of each counts. A ratio over the bound is measured again, for five
    // seconds at most, before it fails: noise does not last, a quadratic path does.
    static void AssertLinear(int n, Func<int, Action> prepare)
    {
        var (small, large) = (prepare(n), prepare(2 * n));
        var (bestSmall, bestLarge) = (double.MaxValue, double.MaxValue);
        var clock = Stopwatch.StartNew();
        double ratio;
        do
        {
            for (var run = 0; run < 3; run++)
            {
                bestSmall = Math.Min(bestSmall, Time(small));
                bestLarge = Math.Min(bestLarge, Time(large));
            }
            ratio = bestLarge / bestSmall;
        } while (ratio >= Bound && clock.Elapsed.TotalSeconds < 5);
        Assert.True(
            ratio < Bound,
            $"twice the input took {ratio:F2} times as long ({bestSmall:F2} ms, then {bestLarge:F2} ms)"
        );
    }

    static double Time(Action work)
    {
        var clock = Stopwatch.StartNew();
        work();
        return clock.Elapsed.TotalMilliseconds;
    }
}
