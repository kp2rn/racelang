using System.Collections.Immutable;
using static Cartable.Syntax.DiagnosticSeverity;

namespace Cartable.Syntax;

/// <summary>
/// The catalog of diagnostics: every diagnostic Cartable reports, those that later phases will report, and
/// those it no longer reports. Each has a slug that never changes, <c>declare-with-is</c>, and a code of four
/// hexadecimal digits that files it, <c>4501</c>: category, subcategory, number. It is the one source of both: the
/// compiler and the command line report these entries, <c>cartable explain</c> shows them, and a test writes
/// <c>docs/diagnostics.md</c> from them.
/// </summary>
/// <remarks>
/// The digit of a category or a subcategory is set once, below: changing it renumbers every code under it, and
/// <c>just update-expected</c> rewrites the outputs that show them. 0 is never a category nor a subcategory, 00 never a
/// number. A slug is never given to another diagnostic: an entry that Cartable stops reporting stays,
/// <see cref="DiagnosticStatus.Removed"/>.
/// </remarks>
public static class DiagnosticCatalog
{
    // The categories and their subcategories, each digit in one place.

    static readonly DiagnosticCategory CommandLine = new(0x1, "command-line", "P1");
    static readonly DiagnosticSubcategory Commands = new(CommandLine, 0x1, "commands");
    static readonly DiagnosticSubcategory Paths = new(CommandLine, 0x2, "paths");

    static readonly DiagnosticCategory Files = new(0x2, "files", "P1");
    static readonly DiagnosticSubcategory FileAccessAndEncoding = new(Files, 0x1, "access");

    static readonly DiagnosticCategory Lexical = new(0x3, "lexical", "P1");
    static readonly DiagnosticSubcategory Identifiers = new(Lexical, 0x1, "names");
    static readonly DiagnosticSubcategory Numbers = new(Lexical, 0x2, "numbers");
    static readonly DiagnosticSubcategory TextLiterals = new(Lexical, 0x3, "text");
    static readonly DiagnosticSubcategory StrayCharacters = new(Lexical, 0x4, "stray");
    static readonly DiagnosticSubcategory Indentation = new(Lexical, 0x5, "indentation");
    static readonly DiagnosticSubcategory LineJoining = new(Lexical, 0x6, "joining");

    static readonly DiagnosticCategory Grammar = new(0x4, "syntax", "P1");
    static readonly DiagnosticSubcategory Tokens = new(Grammar, 0x1, "tokens");
    static readonly DiagnosticSubcategory Expressions = new(Grammar, 0x2, "expressions");
    static readonly DiagnosticSubcategory Declarations = new(Grammar, 0x3, "declarations");
    static readonly DiagnosticSubcategory Statements = new(Grammar, 0x4, "statements");
    static readonly DiagnosticSubcategory Habits = new(Grammar, 0x5, "habits");

    static readonly DiagnosticCategory RaceDoc = new(0x5, "racedoc", "P2");
    static readonly DiagnosticSubcategory DocPlacement = new(RaceDoc, 0x1, "placement");
    static readonly DiagnosticSubcategory DocTags = new(RaceDoc, 0x2, "tags");
    static readonly DiagnosticSubcategory DocLinks = new(RaceDoc, 0x3, "links");
    static readonly DiagnosticSubcategory DocExamples = new(RaceDoc, 0x4, "examples");

    static readonly DiagnosticCategory Scopes = new(0x6, "scopes", "P2");
    static readonly DiagnosticCategory Types = new(0x7, "types", "P2");
    static readonly DiagnosticSubcategory Conversions = new(Types, 0x1, "conversions");
    static readonly DiagnosticCategory Semantics = new(0x8, "semantics", "P2");

    static readonly DiagnosticCategory Ownership = new(0x9, "ownership", "P2");
    static readonly DiagnosticSubcategory Moves = new(Ownership, 0x1, "moves");

    static readonly DiagnosticCategory Concurrency = new(0xA, "concurrency", "P2");
    static readonly DiagnosticCategory Style = new(0xB, "style", "P2");
    static readonly DiagnosticCategory Rust = new(0xC, "rust", "P3");
    static readonly DiagnosticCategory Interop = new(0xD, "interop", "P5");

    static readonly DiagnosticCategory Bugs = new(0xF, "bugs", "P1");
    static readonly DiagnosticSubcategory Internal = new(Bugs, 0x1, "internal");

    /// <summary>The categories, in the order of their digits; one without entries keeps its digit for its phase.</summary>
    public static ImmutableArray<DiagnosticCategory> Categories { get; } =
    [
        .. new[]
        {
            CommandLine,
            Files,
            Lexical,
            Grammar,
            RaceDoc,
            Scopes,
            Types,
            Semantics,
            Ownership,
            Concurrency,
            Style,
            Rust,
            Interop,
            Bugs,
        }.OrderBy(category => category.Digit),
    ];

    // Commands, options and arguments

    /// <summary><c>unknown-command</c></summary>
    public static DiagnosticDescriptor UnknownCommand { get; } =
        Reported(Commands, 0x01, "unknown-command", "cartable build", "cartable fmt");

    /// <summary><c>unknown-option</c></summary>
    public static DiagnosticDescriptor UnknownOption { get; } =
        Reported(Commands, 0x02, "unknown-option", "cartable fmt --fix", "cartable fmt --check");

    /// <summary><c>unknown-language</c></summary>
    public static DiagnosticDescriptor UnknownLanguage { get; } =
        Reported(Commands, 0x03, "unknown-language", "cartable --lang de --help", "cartable --lang fr --help");

    /// <summary><c>invalid-command-line</c>: an error of System.CommandLine itself.</summary>
    public static DiagnosticDescriptor InvalidCommandLine { get; } =
        Reported(Commands, 0x04, "invalid-command-line", "cartable --lang", "cartable --lang fr --help");

    /// <summary><c>unknown-diagnostic</c></summary>
    public static DiagnosticDescriptor UnknownDiagnostic { get; } =
        Reported(Commands, 0x05, "unknown-diagnostic", "cartable explain 0000", "cartable explain declare-with-is");

    // Paths

    /// <summary><c>no-such-path</c></summary>
    public static DiagnosticDescriptor NoSuchPath { get; } =
        Reported(Paths, 0x01, "no-such-path", "cartable fmt srcs", "cartable fmt src");

    /// <summary><c>not-race-file</c></summary>
    public static DiagnosticDescriptor NotRaceFile { get; } =
        Reported(Paths, 0x02, "not-race-file", "cartable fmt notes.txt", "cartable fmt main.race");

    // Reading and writing files

    /// <summary><c>file-access</c></summary>
    public static DiagnosticDescriptor FileAccess { get; } = Reported(FileAccessAndEncoding, 0x01, "file-access");

    /// <summary><c>file-not-utf8</c></summary>
    public static DiagnosticDescriptor FileNotUtf8 { get; } = Reported(FileAccessAndEncoding, 0x02, "file-not-utf8");

    // Names

    /// <summary><c>non-ascii-name</c></summary>
    public static DiagnosticDescriptor NonAsciiName { get; } =
        Reported(Identifiers, 0x01, "non-ascii-name", "café is 1", "cafe is 1");

    // Numbers

    /// <summary><c>invalid-number</c></summary>
    public static DiagnosticDescriptor InvalidNumber { get; } =
        Reported(Numbers, 0x01, "invalid-number", "limit is 1__000", "limit is 1_000");

    /// <summary><c>float-without-fraction</c></summary>
    public static DiagnosticDescriptor FloatWithoutFraction { get; } =
        Reported(Numbers, 0x02, "float-without-fraction", "rate is 1.", "rate is 1.0");

    /// <summary><c>number-suffix</c></summary>
    public static DiagnosticDescriptor NumberSuffix { get; } =
        Reported(Numbers, 0x03, "number-suffix", "size is 10u8", "size is 10 as u8");

    // Characters and text

    /// <summary><c>unterminated-char</c></summary>
    public static DiagnosticDescriptor UnterminatedChar { get; } =
        Reported(TextLiterals, 0x01, "unterminated-char", "letter is 'a", "letter is 'a'");

    /// <summary><c>invalid-char</c></summary>
    public static DiagnosticDescriptor InvalidChar { get; } =
        Reported(TextLiterals, 0x02, "invalid-char", "word is 'ab'", "word is \"ab\"");

    /// <summary><c>invalid-escape</c></summary>
    public static DiagnosticDescriptor InvalidEscape { get; } =
        Reported(TextLiterals, 0x03, "invalid-escape", "path is \"\\q\"", "path is \"\\\\q\"");

    /// <summary><c>unterminated-text</c></summary>
    public static DiagnosticDescriptor UnterminatedText { get; } =
        Reported(TextLiterals, 0x04, "unterminated-text", "print(\"Hello)", "print(\"Hello\")");

    /// <summary><c>multiline-text-opening</c></summary>
    public static DiagnosticDescriptor MultilineTextOpening { get; } =
        Reported(
            TextLiterals,
            0x05,
            "multiline-text-opening",
            "report is \"\"\"Total\n    \"\"\"",
            "report is \"\"\"\n    Total\n    \"\"\""
        );

    /// <summary><c>multiline-text-closing</c></summary>
    public static DiagnosticDescriptor MultilineTextClosing { get; } =
        Reported(
            TextLiterals,
            0x06,
            "multiline-text-closing",
            "report is \"\"\"\n    Total\"\"\"",
            "report is \"\"\"\n    Total\n    \"\"\""
        );

    /// <summary><c>multiline-text-indentation</c></summary>
    public static DiagnosticDescriptor MultilineTextIndentation { get; } =
        Reported(
            TextLiterals,
            0x07,
            "multiline-text-indentation",
            "report is \"\"\"\n  Total\n    \"\"\"",
            "report is \"\"\"\n    Total\n    \"\"\""
        );

    /// <summary><c>lone-brace</c></summary>
    public static DiagnosticDescriptor LoneBrace { get; } =
        Reported(TextLiterals, 0x08, "lone-brace", "print(\"a } b\")", "print(\"a }} b\")");

    /// <summary><c>unclosed-hole</c></summary>
    public static DiagnosticDescriptor UnclosedHole { get; } =
        Reported(TextLiterals, 0x09, "unclosed-hole", "print(\"Total: {total\")", "print(\"Total: {total}\")");

    /// <summary><c>invalid-format-spec</c></summary>
    public static DiagnosticDescriptor InvalidFormatSpec { get; } =
        Reported(TextLiterals, 0x0A, "invalid-format-spec", "print(\"{price:.2f}\")", "print(\"{price:.2}\")");

    /// <summary><c>unterminated-regex</c></summary>
    public static DiagnosticDescriptor UnterminatedRegex { get; } =
        Reported(TextLiterals, 0x0B, "unterminated-regex", "digits is /\\d+", "digits is /\\d+/");

    /// <summary><c>invalid-regex-flag</c></summary>
    public static DiagnosticDescriptor InvalidRegexFlag { get; } =
        Reported(TextLiterals, 0x0C, "invalid-regex-flag", "digits is /\\d+/g", "digits is /\\d+/");

    /// <summary><c>invalid-regex</c>: the pattern, checked with the syntax of the <c>regex</c> crate.</summary>
    public static DiagnosticDescriptor InvalidRegex { get; } = Planned(TextLiterals, 0x0D, "invalid-regex", Error);

    // Characters that start nothing

    /// <summary><c>unexpected-character</c></summary>
    public static DiagnosticDescriptor UnexpectedCharacter { get; } =
        Reported(StrayCharacters, 0x01, "unexpected-character", "total is 1;", "total is 1");

    /// <summary><c>text-direction</c>. Its wrong example would hide itself.</summary>
    public static DiagnosticDescriptor TextDirection { get; } =
        Reported(StrayCharacters, 0x02, "text-direction", right: "mark is \"\\u{202E}\"");

    // Indentation

    /// <summary><c>tab-indentation</c>. A tab in its example would be invisible.</summary>
    public static DiagnosticDescriptor TabIndentation { get; } = Reported(Indentation, 0x01, "tab-indentation");

    /// <summary><c>misaligned-dedent</c></summary>
    public static DiagnosticDescriptor MisalignedDedent { get; } =
        Reported(Indentation, 0x02, "misaligned-dedent", "if ready\n    go()\n  stop()", "if ready\n    go()\nstop()");

    /// <summary><c>unexpected-indentation</c></summary>
    public static DiagnosticDescriptor UnexpectedIndentation { get; } =
        Reported(Indentation, 0x03, "unexpected-indentation", "total is 1\n    print(total)", "total is 1\nprint(total)");

    /// <summary><c>expected-block</c></summary>
    public static DiagnosticDescriptor ExpectedBlock { get; } =
        Reported(Indentation, 0x04, "expected-block", "if ready\ngo()", "if ready\n    go()");

    // Line joining

    /// <summary><c>continuation-indentation</c></summary>
    public static DiagnosticDescriptor ContinuationIndentation { get; } =
        Reported(
            LineJoining,
            0x01,
            "continuation-indentation",
            "names is people\n|> map(lambda p => p.name)",
            "names is people\n    |> map(lambda p => p.name)"
        );

    /// <summary><c>unclosed-bracket</c></summary>
    public static DiagnosticDescriptor UnclosedBracket { get; } =
        Reported(LineJoining, 0x02, "unclosed-bracket", "print(max(1, 2)", "print(max(1, 2))");

    // Tokens and separators

    /// <summary><c>expected-token</c></summary>
    public static DiagnosticDescriptor ExpectedToken { get; } =
        Reported(Tokens, 0x01, "expected-token", "for x\n    pass", "for x in xs\n    pass");

    /// <summary><c>unexpected-token</c></summary>
    public static DiagnosticDescriptor UnexpectedToken { get; } =
        Reported(Tokens, 0x02, "unexpected-token", "total is 1 2", "total is 1 + 2");

    /// <summary><c>missing-comma</c></summary>
    public static DiagnosticDescriptor MissingComma { get; } =
        Reported(Tokens, 0x03, "missing-comma", "print(a b)", "print(a, b)");

    // Expressions

    /// <summary><c>expected-expression</c></summary>
    public static DiagnosticDescriptor ExpectedExpression { get; } =
        Reported(Expressions, 0x01, "expected-expression", "total is 1 +", "total is 1 + 2");

    /// <summary><c>conditional-without-else</c></summary>
    public static DiagnosticDescriptor ConditionalWithoutElse { get; } =
        Reported(Expressions, 0x02, "conditional-without-else", "size is 2 if big", "size is 2 if big else 1");

    /// <summary><c>chained-comparison</c>: chains are allowed, in one direction.</summary>
    public static DiagnosticDescriptor ChainedComparison { get; } =
        Removed(Expressions, 0x03, "chained-comparison", "0.1.0-alpha.1");

    /// <summary><c>comma-in-lambda-block</c></summary>
    public static DiagnosticDescriptor CommaInLambdaBlock { get; } =
        Reported(
            Expressions,
            0x04,
            "comma-in-lambda-block",
            "steps is [\n    lambda x =>\n        return x,\n    lambda y => y,\n]",
            "steps is [\n    lambda x =>\n        return x\n    ,\n    lambda y => y,\n]"
        );

    /// <summary><c>comparison-chain-direction</c></summary>
    public static DiagnosticDescriptor ComparisonChainDirection { get; } =
        Reported(
            Expressions,
            0x05,
            "comparison-chain-direction",
            "if low < x > high\n    pass",
            "if low < x and x > high\n    pass"
        );

    /// <summary><c>nesting-too-deep</c></summary>
    public static DiagnosticDescriptor NestingTooDeep { get; } = Reported(Expressions, 0x06, "nesting-too-deep");

    // Declarations and types

    /// <summary><c>expected-declaration</c></summary>
    public static DiagnosticDescriptor ExpectedDeclaration { get; } =
        Reported(Declarations, 0x01, "expected-declaration", "1 + 2", "const THREE is 1 + 2");

    /// <summary><c>code-outside-function</c></summary>
    public static DiagnosticDescriptor CodeOutsideFunction { get; } =
        Reported(Declarations, 0x03, "code-outside-function", "print(1)", "fn main()\n    print(1)");

    /// <summary><c>expected-type</c></summary>
    public static DiagnosticDescriptor ExpectedType { get; } =
        Reported(
            Declarations,
            0x04,
            "expected-type",
            "private fn square(x: ): int\n    return x * x",
            "private fn square(x: int): int\n    return x * x"
        );

    /// <summary><c>reserved-word</c></summary>
    public static DiagnosticDescriptor ReservedWord { get; } =
        Reported(Declarations, 0x05, "reserved-word", "spawn is 1", "spawned is 1");

    /// <summary><c>function-parentheses</c></summary>
    public static DiagnosticDescriptor FunctionParentheses { get; } =
        Reported(Declarations, 0x06, "function-parentheses", "private fn main\n    pass", "private fn main()\n    pass");

    /// <summary><c>import-colon</c></summary>
    public static DiagnosticDescriptor ImportColon { get; } =
        Reported(Declarations, 0x07, "import-colon", "use std:fs", "use std.fs");

    /// <summary><c>property-arrow</c></summary>
    public static DiagnosticDescriptor PropertyArrow { get; } =
        Reported(
            Declarations,
            0x08,
            "property-arrow",
            "public total: int => price * quantity",
            "public total: int is price * quantity"
        );

    /// <summary><c>set-without-get</c></summary>
    public static DiagnosticDescriptor SetWithoutGet { get; } =
        Reported(
            Declarations,
            0x09,
            "set-without-get",
            "public class C\n    public x: int\n        set(value)\n            pass",
            "public class C\n    public x: int\n        get\n            return 1\n        set(value)\n            pass"
        );

    // Statements and patterns

    /// <summary><c>expected-pattern</c></summary>
    public static DiagnosticDescriptor ExpectedPattern { get; } =
        Reported(Statements, 0x01, "expected-pattern", "match code\n    => print(code)", "match code\n    _ => print(code)");

    /// <summary><c>expected-arrow</c></summary>
    public static DiagnosticDescriptor ExpectedArrow { get; } =
        Reported(
            Statements,
            0x02,
            "expected-arrow",
            "match code\n    404 print(\"lost\")",
            "match code\n    404 => print(\"lost\")"
        );

    /// <summary><c>else-without-if</c></summary>
    public static DiagnosticDescriptor ElseWithoutIf { get; } =
        Reported(
            Statements,
            0x03,
            "else-without-if",
            "print(0)\nelse\n    print(1)",
            "if ready\n    print(0)\nelse\n    print(1)"
        );

    /// <summary><c>error-needs-name</c></summary>
    public static DiagnosticDescriptor ErrorNeedsName { get; } =
        Reported(
            Statements,
            0x04,
            "error-needs-name",
            "match take()\n    ok => pass\n    err => pass",
            "match take()\n    ok => pass\n    err e => pass"
        );

    // Habits of other languages

    /// <summary><c>declare-with-is</c></summary>
    public static DiagnosticDescriptor DeclareWithIs { get; } =
        Reported(Habits, 0x01, "declare-with-is", "total: float = 0.0", "total: float is 0.0");

    /// <summary><c>let-and-var</c></summary>
    public static DiagnosticDescriptor LetAndVar { get; } =
        Reported(Habits, 0x02, "let-and-var", "let total = 0", "total is 0");

    /// <summary><c>python-def</c></summary>
    public static DiagnosticDescriptor PythonDef { get; } =
        Reported(Habits, 0x03, "python-def", "def greet(name):\n    pass", "fn greet(name: text)\n    pass");

    /// <summary><c>python-import</c></summary>
    public static DiagnosticDescriptor PythonImport { get; } =
        Reported(Habits, 0x04, "python-import", "import pandas as pd", "use python pandas as pd");

    /// <summary><c>python-lambda</c></summary>
    public static DiagnosticDescriptor PythonLambda { get; } =
        Reported(Habits, 0x05, "python-lambda", "xs |> map(lambda x: x * 2)", "xs |> map(lambda x => x * 2)");

    /// <summary><c>f-string</c></summary>
    public static DiagnosticDescriptor FString { get; } =
        Reported(Habits, 0x06, "f-string", "print(f\"Total: {total}\")", "print(\"Total: {total}\")");

    /// <summary><c>elif</c></summary>
    public static DiagnosticDescriptor Elif { get; } =
        Reported(
            Habits,
            0x07,
            "elif",
            "if x < 0\n    print(1)\nelif x > 0\n    print(2)",
            "if x < 0\n    print(1)\nelse if x > 0\n    print(2)"
        );

    /// <summary><c>use-and</c></summary>
    public static DiagnosticDescriptor UseAnd { get; } =
        Reported(Habits, 0x08, "use-and", "if a && b\n    pass", "if a and b\n    pass");

    /// <summary><c>use-or</c></summary>
    public static DiagnosticDescriptor UseOr { get; } =
        Reported(Habits, 0x09, "use-or", "if a || b\n    pass", "if a or b\n    pass");

    /// <summary><c>use-not</c></summary>
    public static DiagnosticDescriptor UseNot { get; } =
        Reported(Habits, 0x0A, "use-not", "if !done\n    pass", "if not done\n    pass");

    /// <summary><c>named-argument-equals</c></summary>
    public static DiagnosticDescriptor NamedArgumentEquals { get; } =
        Reported(Habits, 0x0B, "named-argument-equals", "connect(port=9000)", "connect(port: 9000)");

    /// <summary><c>header-colon</c></summary>
    public static DiagnosticDescriptor HeaderColon { get; } =
        Reported(Habits, 0x0C, "header-colon", "for n in range(3):\n    print(n)", "for n in range(3)\n    print(n)");

    /// <summary><c>braces-block</c></summary>
    public static DiagnosticDescriptor BracesBlock { get; } =
        Reported(Habits, 0x0D, "braces-block", "if ready {\n    go()\n}", "if ready\n    go()");

    /// <summary><c>equals-in-condition</c></summary>
    public static DiagnosticDescriptor EqualsInCondition { get; } =
        Reported(Habits, 0x0E, "equals-in-condition", "if x = 1\n    pass", "if x == 1\n    pass");

    /// <summary><c>inheritance</c></summary>
    public static DiagnosticDescriptor Inheritance { get; } =
        Reported(
            Habits,
            0x0F,
            "inheritance",
            "private class Circle(Shape)\n    pass",
            "private class Circle extends Shape\n    pass"
        );

    /// <summary><c>convert-with-as</c></summary>
    public static DiagnosticDescriptor ConvertWithAs { get; } =
        Reported(Habits, 0x10, "convert-with-as", "ratio is float(done) / 2.0", "ratio is done as float / 2.0");

    /// <summary><c>result-arrow</c></summary>
    public static DiagnosticDescriptor ResultArrow { get; } =
        Reported(
            Habits,
            0x11,
            "result-arrow",
            "private fn total() -> int\n    return 3",
            "private fn total(): int\n    return 3"
        );

    /// <summary><c>lambda-keyword</c></summary>
    public static DiagnosticDescriptor LambdaKeyword { get; } =
        Reported(Habits, 0x12, "lambda-keyword", "xs |> map(x => x * 2)", "xs |> map(lambda x => x * 2)");

    /// <summary><c>throw</c></summary>
    public static DiagnosticDescriptor Throw { get; } =
        Reported(Habits, 0x13, "throw", "throw NotFound(sku)", "fail NotFound(sku)");

    /// <summary><c>try-catch</c></summary>
    public static DiagnosticDescriptor TryCatch { get; } =
        Reported(
            Habits,
            0x14,
            "try-catch",
            "try:\n    take(sku)\nexcept NotFound as e:\n    print(e)",
            "match take(sku)\n    ok => pass\n    err e: NotFound => print(e)\n    err e => fail e"
        );

    // RaceDoc: where doc comments go (racedoc.md, section 6)

    /// <summary><c>missing-doc</c></summary>
    public static DiagnosticDescriptor MissingDoc { get; } = Planned(DocPlacement, 0x01, "missing-doc", Warning);

    /// <summary><c>misplaced-doc</c></summary>
    public static DiagnosticDescriptor MisplacedDoc { get; } = Planned(DocPlacement, 0x02, "misplaced-doc", Error);

    /// <summary><c>empty-summary</c></summary>
    public static DiagnosticDescriptor EmptySummary { get; } = Planned(DocPlacement, 0x03, "empty-summary", Warning);

    // RaceDoc: tags

    /// <summary><c>missing-param-doc</c></summary>
    public static DiagnosticDescriptor MissingParamDoc { get; } = Planned(DocTags, 0x01, "missing-param-doc", Error);

    /// <summary><c>unknown-param</c></summary>
    public static DiagnosticDescriptor UnknownParam { get; } = Planned(DocTags, 0x02, "unknown-param", Error);

    /// <summary><c>duplicate-tag</c></summary>
    public static DiagnosticDescriptor DuplicateTag { get; } = Planned(DocTags, 0x03, "duplicate-tag", Error);

    /// <summary><c>tag-order</c></summary>
    public static DiagnosticDescriptor TagOrder { get; } = Planned(DocTags, 0x04, "tag-order", Warning);

    /// <summary><c>returns-without-result</c></summary>
    public static DiagnosticDescriptor ReturnsWithoutResult { get; } = Planned(DocTags, 0x05, "returns-without-result", Error);

    /// <summary><c>unknown-fails</c></summary>
    public static DiagnosticDescriptor UnknownFails { get; } = Planned(DocTags, 0x06, "unknown-fails", Error);

    /// <summary><c>missing-fails-doc</c></summary>
    public static DiagnosticDescriptor MissingFailsDoc { get; } = Planned(DocTags, 0x07, "missing-fails-doc", Warning);

    /// <summary><c>deprecated-use</c></summary>
    public static DiagnosticDescriptor DeprecatedUse { get; } = Planned(DocTags, 0x08, "deprecated-use", Warning);

    // RaceDoc: links

    /// <summary><c>broken-doc-link</c></summary>
    public static DiagnosticDescriptor BrokenDocLink { get; } = Planned(DocLinks, 0x01, "broken-doc-link", Error);

    // RaceDoc: examples

    /// <summary><c>example-without-code</c></summary>
    public static DiagnosticDescriptor ExampleWithoutCode { get; } = Planned(DocExamples, 0x01, "example-without-code", Error);

    /// <summary><c>example-uses-non-public</c></summary>
    public static DiagnosticDescriptor ExampleUsesNonPublic { get; } =
        Planned(DocExamples, 0x02, "example-uses-non-public", Error);

    /// <summary><c>example-without-library</c></summary>
    public static DiagnosticDescriptor ExampleWithoutLibrary { get; } =
        Planned(DocExamples, 0x03, "example-without-library", Error);

    /// <summary><c>unknown-example-option</c></summary>
    public static DiagnosticDescriptor UnknownExampleOption { get; } =
        Planned(DocExamples, 0x04, "unknown-example-option", Error);

    /// <summary><c>bad-without-good</c></summary>
    public static DiagnosticDescriptor BadWithoutGood { get; } = Planned(DocExamples, 0x05, "bad-without-good", Warning);

    // Types: conversions

    /// <summary><c>invalid-cast</c>: a pair of types that <c>as</c> does not convert.</summary>
    public static DiagnosticDescriptor InvalidCast { get; } = Planned(Conversions, 0x01, "invalid-cast", Error);

    // Ownership (spec 12.2): moves

    /// <summary><c>use-after-move</c></summary>
    public static DiagnosticDescriptor UseAfterMove { get; } = Planned(Moves, 0x01, "use-after-move", Error);

    // Bugs in cartable

    /// <summary><c>internal-error</c></summary>
    public static DiagnosticDescriptor InternalError { get; } = Reported(Internal, 0x01, "internal-error");

    /// <summary>Every entry, in the order of their codes.</summary>
    public static ImmutableArray<DiagnosticDescriptor> All { get; } =
    [
        .. new[]
        {
            UnknownCommand,
            UnknownOption,
            UnknownLanguage,
            InvalidCommandLine,
            UnknownDiagnostic,
            NoSuchPath,
            NotRaceFile,
            FileAccess,
            FileNotUtf8,
            NonAsciiName,
            InvalidNumber,
            FloatWithoutFraction,
            NumberSuffix,
            UnterminatedChar,
            InvalidChar,
            InvalidEscape,
            UnterminatedText,
            MultilineTextOpening,
            MultilineTextClosing,
            MultilineTextIndentation,
            LoneBrace,
            UnclosedHole,
            InvalidFormatSpec,
            UnterminatedRegex,
            InvalidRegexFlag,
            InvalidRegex,
            UnexpectedCharacter,
            TextDirection,
            TabIndentation,
            MisalignedDedent,
            UnexpectedIndentation,
            ExpectedBlock,
            ContinuationIndentation,
            UnclosedBracket,
            ExpectedToken,
            UnexpectedToken,
            MissingComma,
            ExpectedExpression,
            ConditionalWithoutElse,
            ChainedComparison,
            CommaInLambdaBlock,
            ComparisonChainDirection,
            NestingTooDeep,
            ExpectedDeclaration,
            CodeOutsideFunction,
            ExpectedType,
            ReservedWord,
            FunctionParentheses,
            ImportColon,
            ExpectedPattern,
            ExpectedArrow,
            ElseWithoutIf,
            ErrorNeedsName,
            DeclareWithIs,
            LetAndVar,
            PythonDef,
            PythonImport,
            PythonLambda,
            FString,
            Elif,
            UseAnd,
            UseOr,
            UseNot,
            NamedArgumentEquals,
            HeaderColon,
            BracesBlock,
            EqualsInCondition,
            Inheritance,
            ConvertWithAs,
            ResultArrow,
            LambdaKeyword,
            Throw,
            TryCatch,
            PropertyArrow,
            SetWithoutGet,
            InvalidCast,
            MissingDoc,
            MisplacedDoc,
            EmptySummary,
            MissingParamDoc,
            UnknownParam,
            DuplicateTag,
            TagOrder,
            ReturnsWithoutResult,
            UnknownFails,
            MissingFailsDoc,
            DeprecatedUse,
            BrokenDocLink,
            ExampleWithoutCode,
            ExampleUsesNonPublic,
            ExampleWithoutLibrary,
            UnknownExampleOption,
            BadWithoutGood,
            UseAfterMove,
            InternalError,
        }.OrderBy(entry => entry.Code, StringComparer.Ordinal),
    ];

    /// <summary>
    /// The entry of a slug or a code, in any case: <c>declare-with-is</c>, <c>4501</c>, <c>0x4501</c>.
    /// </summary>
    /// <param name="slugOrCode">What the user typed.</param>
    /// <returns>The entry, or null when no entry has that slug or code.</returns>
    public static DiagnosticDescriptor? Find(string slugOrCode)
    {
        var code = slugOrCode.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? slugOrCode[2..] : slugOrCode;
        return All.FirstOrDefault(entry =>
            string.Equals(entry.Slug, slugOrCode, StringComparison.OrdinalIgnoreCase)
            || string.Equals(entry.Code, code, StringComparison.OrdinalIgnoreCase)
        );
    }

    static DiagnosticDescriptor Reported(
        DiagnosticSubcategory subcategory,
        int number,
        string slug,
        string? wrong = null,
        string? right = null
    ) => new(subcategory, number, slug, DiagnosticSeverity.Error, "P1", DiagnosticStatus.Implemented, wrong, right);

    static DiagnosticDescriptor Removed(DiagnosticSubcategory subcategory, int number, string slug, string removedIn) =>
        new(subcategory, number, slug, DiagnosticSeverity.Error, "P1", DiagnosticStatus.Removed, RemovedIn: removedIn);

    static DiagnosticDescriptor Planned(
        DiagnosticSubcategory subcategory,
        int number,
        string slug,
        DiagnosticSeverity severity
    ) => new(subcategory, number, slug, severity, "P2", DiagnosticStatus.Planned);
}
