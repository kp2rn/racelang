using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Cartable.Syntax;
using Cartable.Tests;
using Xunit;

namespace Cartable.Examples.Tests;

/// <summary>
/// Freezes the golden examples (spec, section 19): each source parses without errors, gives back its exact text and is
/// in canonical form, and each expected Rust crate compiles without warnings, passes its doctests, names the places of
/// its traces right, and prints what its <c>expected/stdout.txt</c> holds. P3 adds the comparison of the emitted crate
/// with <c>expected/</c>.
/// </summary>
public sealed class GoldenExamplesTests
{
    static readonly string ExamplesDirectory = Path.Combine(Expected.RepositoryRoot, "examples");

    public static TheoryData<string> Examples() =>
        new(
            Directory
                .GetDirectories(ExamplesDirectory)
                .Where(dir => File.Exists(Path.Combine(dir, "main.race")))
                .Select(dir => Path.GetFileName(dir))
                .Order()
        );

    // No compiler generates the expected crates yet: each of their files says that it is written by hand.
    [Fact]
    public void Expected_files_say_that_they_are_written_by_hand() =>
        Assert.All(
            Examples().SelectMany(row => Directory.GetFiles(Path.Combine(ExamplesDirectory, row.Data, "expected", "src"))),
            file => Assert.StartsWith("// Written by hand: ", File.ReadAllText(file))
        );

    // Spec 3.5: every example is in canonical form, so cartable fmt gives it back unchanged, and within the default limits.
    [Theory]
    [MemberData(nameof(Examples))]
    public void Source_is_in_canonical_form(string name)
    {
        var text = File.ReadAllText(Path.Combine(ExamplesDirectory, name, "main.race"));
        var formatted = Formatter.Format(SyntaxTree.Parse(text), FormatOptions.Default);
        Assert.Equal(text, formatted?.Text);
        Assert.Empty(formatted!.Findings);
    }

    [Theory]
    [MemberData(nameof(Examples))]
    public void Source_parses_without_errors_and_gives_back_its_text(string name)
    {
        var text = File.ReadAllText(Path.Combine(ExamplesDirectory, name, "main.race"));
        var tree = SyntaxTree.Parse(text);
        Assert.Empty(
            tree.Diagnostics.Select(diagnostic =>
                $"line {text[..diagnostic.Span.Start].Count(c => c == '\n') + 1}: {diagnostic.Code}: {diagnostic.GetMessage()}"
            )
        );
        Assert.Equal(text, tree.Root.ToFullString());
        ReadEveryProperty(tree.Root);
    }

    // Every doc comment of the examples reads, and every one of their examples has its code.
    [Theory]
    [MemberData(nameof(Examples))]
    public void Doc_comments_read_with_the_code_of_their_examples(string name)
    {
        var root = SyntaxTree.Parse(File.ReadAllText(Path.Combine(ExamplesDirectory, name, "main.race"))).Root;
        var docs = Members(root).Select(DocComment.Of).Append(DocComment.OfModule(root)).OfType<DocComment>();
        Assert.All(docs.SelectMany(doc => doc.Tags), tag => Assert.True(tag.Example is null or { Code: not null }));
    }

    // Example 12 uses every RaceDoc feature (racedoc.md).
    [Fact]
    public void Example_12_doc_comments_read_into_their_parts()
    {
        var root = SyntaxTree.Parse(File.ReadAllText(Path.Combine(ExamplesDirectory, "12-inventory", "main.race"))).Root;

        var module = DocComment.OfModule(root)!;
        Assert.Equal("Product catalog and stock management for the shop.", module.Summary);
        Assert.Equal(["Inventory", "Inventory.add", "Inventory.take", "StockError"], module.Links.Select(link => link.Target));
        Assert.Equal(
            ["setup", "", "ignore(\"sketch: `...` stands for your own code\")"],
            module.Tags.Select(tag => string.Join(" ", tag.Example!.Options))
        );
        Assert.Equal("Stock value: 99.80", module.Tags[1].Example!.Output);

        var take = DocComment.Of(Members(root).OfType<FunctionDeclarationSyntax>().Single(f => f.Name.Text == "take"))!;
        Assert.Equal(
            ["param name", "param quantity", "returns ", "fails NotFound", "fails OutOfStock"],
            take.Tags.Where(tag => tag.Example is null).Select(tag => $"{tag.Name} {tag.Argument}")
        );
        Assert.Equal(
            ["", "", "fails(OutOfStock)", "no_run"],
            take.Tags.Where(tag => tag.Example is not null).Select(tag => string.Join(" ", tag.Example!.Options))
        );
        Assert.Equal("If fewer than `quantity` units are in stock. The stock is left unchanged.", take.Tags[4].Text);
    }

    // Spec 17, rule 43: in an expected crate, every `?` follows a place, a statement has one place, and the places are
    // the function and the line of each `try`, `fail` and `use python` of the source, in their order. Not caught: a
    // place left out where no `?` follows, at the end of a function, when another call of that line has it. An example
    // whose `try` is on an optional (its `?` has no place), or whose one statement tries on two lines, needs more here.
    [Theory]
    [MemberData(nameof(Examples))]
    public void Places_of_traces_are_those_of_the_source(string name)
    {
        var race = File.ReadAllText(Path.Combine(ExamplesDirectory, name, "main.race"));
        var files = Directory.GetFiles(Path.Combine(ExamplesDirectory, name, "expected", "src"));
        var rust = Regex.Replace(string.Concat(files.Select(File.ReadAllText)), @"(?m)^\s*//.*$", "");
        // The place of a `fail` is inside the closure that builds the error.
        const string place = """\.at\(\s*"([^"]+)",?\s*\)""";
        Assert.Empty(
            Regex
                .Matches(rust, $@".*[\w)\]](?<!{place}(\s*\}}\))?)\?[;,.)\s]")
                .Select(match => $"no place: {match.Value.Trim()}")
        );
        var statements = Regex
            .Split(rust, "[;{}]|=>")
            .Select(statement => Regex.Matches(statement, place).Select(match => match.Groups[1].Value).Distinct().ToList())
            .Where(places => places.Count > 0)
            .ToList();
        Assert.All(statements, places => Assert.Single(places));
        Assert.Equal(
            WithoutRepeats(Places(SyntaxTree.Parse(race).Root, "", "", race)),
            WithoutRepeats(statements.SelectMany(places => places))
        );
    }

    // The names that rule 43 gives to each kind of member; a lambda is in the function around it.
    static IEnumerable<string> Places(SyntaxNode node, string owner, string function, string text)
    {
        (owner, function) = node switch
        {
            TypeDeclarationSyntax type => ($"{type.Name.Text}.", function),
            ExtendDeclarationSyntax extend => ($"{Regex.Replace(extend.Type.ToString().Trim(), "<.*>", "")}.", function),
            FunctionDeclarationSyntax declaration => (owner, owner + declaration.Name.Text),
            InitDeclarationSyntax => (owner, $"{owner}init"),
            FieldDeclarationSyntax field => (owner, owner + field.Name.Text),
            _ => (owner, function),
        };
        var place = node switch
        {
            TryExpressionSyntax or FailExpressionSyntax => function,
            UseDeclarationSyntax { PythonKeyword: not null } use => $"use {use.Path}".Trim(),
            _ => null,
        };
        var inner = node.ChildNodes().SelectMany(child => Places(child, owner, function, text));
        return place is null
            ? inner
            : inner.Prepend($"{place} (main.race:{text[..node.Span.Start].Count(c => c == '\n') + 1})");
    }

    // Two calls of one line have the same place.
    static IEnumerable<string> WithoutRepeats(IEnumerable<string> places)
    {
        string? previous = null;
        foreach (var place in places)
        {
            if (place != previous)
                yield return place;
            previous = place;
        }
    }

    static IEnumerable<MemberSyntax> Members(SyntaxNode node) =>
        node.ChildNodes().SelectMany(child => child is MemberSyntax member ? Members(child).Prepend(member) : Members(child));

    // Reading every property of every node checks that each child has the type Syntax.xml gives it: a wrong one
    // fails its cast.
    static void ReadEveryProperty(SyntaxNode node)
    {
        foreach (var property in node.GetType().GetProperties())
            if (property.GetValue(node) is System.Collections.IEnumerable children and not string)
                foreach (var _ in children) { }
        foreach (var child in node.ChildNodes())
            ReadEveryProperty(child);
    }

    [Fact]
    [Trait("Requires", "cargo")]
    public Task Expected_crates_compile_without_warnings() => RunCargo("check", "--workspace", "--quiet");

    // RaceDoc examples are emitted as rustdoc doctests (racedoc.md, section 7). The programs that call Python have none,
    // and would turn on the feature `python` of race-std: every doctest would then need a Python library to link.
    [Fact]
    [Trait("Requires", "cargo")]
    public Task Expected_doc_examples_pass() =>
        RunCargo(["test", "--workspace", "--doc", "--quiet", .. PythonCrates.Select(crate => $"--exclude={crate}")]);

    // The crate that the expected crates with errors depend on (spec, section 17, rule 41).
    [Fact]
    [Trait("Requires", "cargo")]
    public Task Race_std_passes_its_tests() => RunCargo("test", "--package=race-std", "--tests", "--quiet");

    // Each expected program runs in a folder of its own, with a copy of the files that it reads, and prints what
    // expected/stdout.txt holds: `just update-expected` rewrites it. A program that reads the clock prints how long it
    // ran, which changes at each run: the number of milliseconds is masked.
    [Theory]
    [MemberData(nameof(Examples))]
    [Trait("Requires", "cargo")]
    public async Task Expected_program_prints_its_expected_output(string name)
    {
        if (PythonCrates.Contains(name[3..]) && !RunsPython)
            Assert.Skip("This program calls Python: it runs only with CARTABLE_PYTHON_EXAMPLES=1 (tests/README.md).");
        var folder = Directory.CreateTempSubdirectory("race-example-").FullName;
        try
        {
            foreach (var file in Directory.GetFiles(Path.Combine(ExamplesDirectory, name)))
                if (Inputs.Contains(Path.GetFileName(file)))
                    File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
            var (code, output, errors) = await RunProgram(name, folder);
            Assert.True(code == 0, errors);
            if (File.ReadAllText(Path.Combine(ExamplesDirectory, name, "main.race")).Contains("\nuse std.time\n"))
                output = Regex.Replace(output, @"\b\d+ ms\b", "<elapsed> ms");
            Expected.Match(Path.Combine("examples", name, "expected", "stdout.txt"), output);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // Example 10 reports a todo.txt that it cannot read and leaves it as it is, rather than save an empty list over it.
    [Fact]
    [Trait("Requires", "cargo")]
    public async Task Todo_list_that_cannot_be_read_is_reported_and_kept()
    {
        byte[] list = [0xFF, (byte)'\n'];
        var (code, output, errors, after) = await RunTodo(list, "add", "Call the bank");
        Assert.Equal((1, ""), (code, output));
        Assert.StartsWith("error: stream did not contain valid UTF-8\n  at load (main.race:", errors);
        Assert.Equal(list, after);
    }

    // Example 10 leaves out a line of todo.txt too short to be a task, such as a blank one, rather than stop.
    [Fact]
    [Trait("Requires", "cargo")]
    public async Task Todo_list_leaves_out_lines_too_short_to_be_tasks()
    {
        var (code, output, errors, _) = await RunTodo("[x] Buy milk\n\n[ ] Call the bank\n"u8.ToArray(), "list");
        Assert.True(code == 0, errors);
        Assert.Equal("1. [x] Buy milk\n2. [ ] Call the bank\n", output);
    }

    // Runs example 10 on a todo.txt: its exit code, standard output and standard error, and the todo.txt it leaves.
    static async Task<(int Code, string Output, string Errors, byte[] List)> RunTodo(byte[] list, params string[] arguments)
    {
        var folder = Directory.CreateTempSubdirectory("race-example-").FullName;
        try
        {
            var file = Path.Combine(folder, "todo.txt");
            File.WriteAllBytes(file, list);
            var (code, output, errors) = await RunProgram("10-cli-todo", folder, arguments);
            return (code, output, errors, File.ReadAllBytes(file));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // The data files that the sources of the examples read: not the files that a local run leaves there (.gitignore).
    static readonly string[] Inputs = ["speech.txt", "sales.csv", "access.log", "trades.csv"];

    // The programs that call Python link only where Python and its libraries are installed, which CARTABLE_PYTHON_EXAMPLES=1
    // says. They are built apart, so that the feature `python` of race-std stays off for the others.
    static readonly string[] PythonCrates = ["pandas-best-trade", "numpy-fft", "matplotlib-chart"];
    static readonly bool RunsPython = Environment.GetEnvironmentVariable("CARTABLE_PYTHON_EXAMPLES") == "1";

    // One cargo command builds the programs, the first time one of them runs; another one builds those that call Python.
    static readonly Lazy<Task> Programs = new(() =>
        RunCargo(["build", "--workspace", "--quiet", .. PythonCrates.Select(crate => $"--exclude={crate}")])
    );
    static readonly Lazy<Task> PythonPrograms = new(() =>
        RunCargo(["build", "--quiet", .. PythonCrates.Select(crate => $"--package={crate}")])
    );

    // Runs the expected program of an example in a folder: its exit code, standard output and standard error. A program
    // still running after two minutes is stopped and fails its test, which would otherwise hold up the whole run.
    static async Task<(int Code, string Output, string Errors)> RunProgram(
        string name,
        string folder,
        params string[] arguments
    )
    {
        await (PythonCrates.Contains(name[3..]) ? PythonPrograms : Programs).Value;
        var program = Path.Combine(ExamplesDirectory, "target", "debug", name[3..]);
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        try
        {
            return await Run(new ProcessStartInfo(program, arguments) { WorkingDirectory = folder }, limit.Token);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested)
        {
            throw new TimeoutException($"{name} was still running after two minutes: it was stopped.");
        }
    }

    static async Task RunCargo(params string[] arguments)
    {
        var start = new ProcessStartInfo("cargo", arguments) { WorkingDirectory = ExamplesDirectory };
        start.Environment["RUSTFLAGS"] = "-D warnings";
        // RunProgram runs the programs from there, whatever target folder the machine gives cargo.
        start.Environment["CARGO_TARGET_DIR"] = Path.Combine(ExamplesDirectory, "target");
        try
        {
            var (code, output, errors) = await Run(start);
            Assert.True(code == 0, output + errors);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // No cargo on the PATH: the crates cannot be checked here; CI and the dev container have it.
            Assert.Skip("cargo is not installed: install Rust with rustup (rust-toolchain.toml) to check the expected crates.");
        }
    }

    // Runs a process with its standard input closed, so that a read ends at once. When the test run is cancelled or
    // `limit` comes, it stops the process and every process that it started.
    static async Task<(int Code, string Output, string Errors)> Run(ProcessStartInfo start, CancellationToken limit = default)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken, limit);
        start.RedirectStandardInput = true;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        // Rust writes UTF-8, whatever the code page of the console.
        start.StandardOutputEncoding = Encoding.UTF8;
        start.StandardErrorEncoding = Encoding.UTF8;
        using var process = Process.Start(start)!;
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync(stop.Token);
        var errors = process.StandardError.ReadToEndAsync(stop.Token);
        try
        {
            await process.WaitForExitAsync(stop.Token);
            return (process.ExitCode, await output, await errors);
        }
        catch (OperationCanceledException)
        {
            // A process left running keeps its folder: on Windows, the test could not delete it.
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None);
            throw;
        }
    }
}
