using System.Collections.Immutable;
using static Cartable.Syntax.DiagnosticSeverity;

namespace Cartable.Syntax;

/// <summary>
/// The catalog of diagnostics: every diagnostic Cartable reports. An entry is a rule of Race that one paragraph
/// explains, and a habit of another language is one of its messages, not an entry. Each has a name, the slug
/// <c>invalid-declaration</c>, and a code, <c>3014</c>: the digit of its category, then a number. It is the one source
/// of both: the compiler and the command line report these entries, <c>cartable explain</c> shows them, and a test
/// writes <c>docs/diagnostics.md</c> from them.
/// </summary>
/// <remarks>
/// A slug names what is wrong in Race's terms, never the fix nor another language: <c>invalid-&lt;construct&gt;</c>
/// when a construct is written in a form Race refuses, and the problem itself otherwise, such as
/// <c>unclosed-bracket</c>. A number is given in order within its category and never reused, and a category keeps its
/// digit. From the first release on, a slug and a code are never renamed nor given to another diagnostic, even once
/// Cartable stops reporting it, which the catalog will then mark; until that release, such an entry leaves it.
/// </remarks>
public static class DiagnosticCatalog
{
    // The categories, each digit in one place, those that later work fills included.

    static readonly DiagnosticCategory CommandLine = new(0x1, "command-line");
    static readonly DiagnosticCategory Files = new(0x2, "files");
    static readonly DiagnosticCategory Syntax = new(0x3, "syntax");
    static readonly DiagnosticCategory RaceDoc = new(0x4, "racedoc");
    static readonly DiagnosticCategory Scopes = new(0x5, "scopes");
    static readonly DiagnosticCategory Types = new(0x6, "types");
    static readonly DiagnosticCategory Semantics = new(0x7, "semantics");
    static readonly DiagnosticCategory Ownership = new(0x8, "ownership");
    static readonly DiagnosticCategory Concurrency = new(0x9, "concurrency");

    // Style, conventions and formatting: what the formatter finds and cannot fix.
    static readonly DiagnosticCategory Style = new(0xA, "style");
    static readonly DiagnosticCategory Rust = new(0xB, "rust");
    static readonly DiagnosticCategory Interop = new(0xC, "interop");
    static readonly DiagnosticCategory Bugs = new(0xF, "bugs");

    /// <summary>The categories, in the order of their digits; one without entries keeps its digit for later work.</summary>
    public static ImmutableArray<DiagnosticCategory> Categories { get; } =
    [CommandLine, Files, Syntax, RaceDoc, Scopes, Types, Semantics, Ownership, Concurrency, Style, Rust, Interop, Bugs];

    // The command line

    /// <summary><c>invalid-command-line</c>: a command, an option, a language or a diagnostic it does not know.</summary>
    public static DiagnosticDescriptor InvalidCommandLine { get; } =
        Entry(CommandLine, 1, "invalid-command-line", "cartable build", "cartable fmt");

    /// <summary><c>invalid-path</c>: a path that names nothing, or a file that is not <c>.race</c>.</summary>
    public static DiagnosticDescriptor InvalidPath { get; } =
        Entry(CommandLine, 2, "invalid-path", "cartable fmt srcs", "cartable fmt src");

    // Files

    /// <summary><c>file-access</c></summary>
    public static DiagnosticDescriptor FileAccess { get; } = Entry(Files, 1, "file-access");

    /// <summary><c>file-not-utf8</c></summary>
    public static DiagnosticDescriptor FileNotUtf8 { get; } = Entry(Files, 2, "file-not-utf8");

    /// <summary><c>invalid-editorconfig</c>: a line or a value of an <c>.editorconfig</c> that a Race file cannot follow.</summary>
    public static DiagnosticDescriptor InvalidEditorConfig { get; } = Entry(Files, 3, "invalid-editorconfig");

    // Syntax: characters, text and lines

    /// <summary><c>invalid-name</c>: ASCII only, and not a word of the language.</summary>
    public static DiagnosticDescriptor InvalidName { get; } = Entry(Syntax, 1, "invalid-name", "café is 1", "cafe is 1");

    /// <summary><c>invalid-number</c>: digits, <c>_</c>, the fraction, a suffix.</summary>
    public static DiagnosticDescriptor InvalidNumber { get; } =
        Entry(Syntax, 2, "invalid-number", "limit is 1__000", "limit is 1_000");

    /// <summary><c>invalid-text</c>: text and characters, their escapes, holes and formats, and <c>"""</c>.</summary>
    public static DiagnosticDescriptor InvalidText { get; } =
        Entry(Syntax, 3, "invalid-text", "greeting is \"Hello", "greeting is \"Hello\"");

    /// <summary><c>invalid-regex</c>: a regular expression literal and its flags.</summary>
    public static DiagnosticDescriptor InvalidRegex { get; } =
        Entry(Syntax, 4, "invalid-regex", "digits is /\\d+/g", "digits is /\\d+/");

    /// <summary><c>unexpected-character</c></summary>
    public static DiagnosticDescriptor UnexpectedCharacter { get; } =
        Entry(Syntax, 5, "unexpected-character", "total is 1;", "total is 1");

    /// <summary><c>text-direction</c>. Its wrong example would hide itself.</summary>
    public static DiagnosticDescriptor TextDirection { get; } =
        Entry(Syntax, 6, "text-direction", right: "mark is \"\\u{202E}\"");

    /// <summary><c>invalid-indentation</c>: tabs, a line between two levels, a continuation not deeper.</summary>
    public static DiagnosticDescriptor InvalidIndentation { get; } =
        Entry(Syntax, 7, "invalid-indentation", "if ready\n    start()\n  stop()", "if ready\n    start()\nstop()");

    /// <summary><c>invalid-block</c>: a header and its block, and no block without a header.</summary>
    public static DiagnosticDescriptor InvalidBlock { get; } =
        Entry(Syntax, 8, "invalid-block", "for n in range(3):\n    print(n)", "for n in range(3)\n    print(n)");

    /// <summary><c>unclosed-bracket</c></summary>
    public static DiagnosticDescriptor UnclosedBracket { get; } =
        Entry(Syntax, 9, "unclosed-bracket", "print(max(1, 2)", "print(max(1, 2))");

    /// <summary><c>missing-comma</c></summary>
    public static DiagnosticDescriptor MissingComma { get; } = Entry(Syntax, 10, "missing-comma", "print(a b)", "print(a, b)");

    /// <summary><c>unexpected-token</c>: the one fallback, when no other entry fits.</summary>
    public static DiagnosticDescriptor UnexpectedToken { get; } =
        Entry(Syntax, 11, "unexpected-token", "total is 1 2", "total is 1 + 2");

    /// <summary><c>nesting-too-deep</c></summary>
    public static DiagnosticDescriptor NestingTooDeep { get; } = Entry(Syntax, 12, "nesting-too-deep");

    /// <summary><c>code-outside-function</c></summary>
    public static DiagnosticDescriptor CodeOutsideFunction { get; } =
        Entry(Syntax, 13, "code-outside-function", "print(1)", "fn main()\n    print(1)");

    // Syntax: constructs, each with the habits of other languages that write it another way

    /// <summary><c>invalid-declaration</c>: <c>is</c> gives a name its value.</summary>
    public static DiagnosticDescriptor InvalidDeclaration { get; } =
        Entry(Syntax, 14, "invalid-declaration", "total: float = 0.0", "total: float is 0.0");

    /// <summary><c>invalid-function</c></summary>
    public static DiagnosticDescriptor InvalidFunction { get; } =
        Entry(Syntax, 15, "invalid-function", "def greet(name):\n    pass", "fn greet(name: text)\n    pass");

    /// <summary><c>invalid-lambda</c></summary>
    public static DiagnosticDescriptor InvalidLambda { get; } =
        Entry(Syntax, 16, "invalid-lambda", "xs |> map(x => x * 2)", "xs |> map(lambda x => x * 2)");

    /// <summary><c>invalid-call</c>: arguments, construction and conversions.</summary>
    public static DiagnosticDescriptor InvalidCall { get; } =
        Entry(Syntax, 17, "invalid-call", "connect(port=9000)", "connect(port: 9000)");

    /// <summary><c>invalid-operator</c>: logic in words, comparisons and their chains.</summary>
    public static DiagnosticDescriptor InvalidOperator { get; } =
        Entry(Syntax, 18, "invalid-operator", "if a && b\n    pass", "if a and b\n    pass");

    /// <summary><c>invalid-if</c>: <c>if</c>, <c>else</c> and the conditional value.</summary>
    public static DiagnosticDescriptor InvalidIf { get; } =
        Entry(
            Syntax,
            19,
            "invalid-if",
            "if x < 0\n    print(1)\nelif x > 0\n    print(2)",
            "if x < 0\n    print(1)\nelse if x > 0\n    print(2)"
        );

    /// <summary><c>invalid-pattern</c>: patterns and the arms of <c>match</c>.</summary>
    public static DiagnosticDescriptor InvalidPattern { get; } =
        Entry(Syntax, 20, "invalid-pattern", "match code\n    => print(code)", "match code\n    _ => print(code)");

    /// <summary><c>invalid-error-handling</c>: <c>fail</c>, <c>try</c>, and no exceptions.</summary>
    public static DiagnosticDescriptor InvalidErrorHandling { get; } =
        Entry(Syntax, 21, "invalid-error-handling", "throw NotFound(sku)", "fail NotFound(sku)");

    /// <summary><c>invalid-import</c></summary>
    public static DiagnosticDescriptor InvalidImport { get; } =
        Entry(Syntax, 22, "invalid-import", "import pandas as pd", "use python pandas as pd");

    /// <summary><c>invalid-inheritance</c></summary>
    public static DiagnosticDescriptor InvalidInheritance { get; } =
        Entry(Syntax, 23, "invalid-inheritance", "class Circle(Shape)\n    pass", "class Circle extends Shape\n    pass");

    /// <summary><c>invalid-member</c>: fields, properties and their accessors, constructors.</summary>
    public static DiagnosticDescriptor InvalidMember { get; } =
        Entry(
            Syntax,
            24,
            "invalid-member",
            "public class C\n    public x: int\n        set(value)\n            pass",
            "public class C\n    public x: int\n        get\n            return 1\n        set(value)\n            pass"
        );

    /// <summary><c>invalid-loop</c>: <c>for name in values</c>, and <c>range</c> to count.</summary>
    public static DiagnosticDescriptor InvalidLoop { get; } =
        Entry(Syntax, 25, "invalid-loop", "for (int i = 0; i < 3; i++)\n    print(i)", "for i in range(0, 3)\n    print(i)");

    // Style: what goes over a limit of .editorconfig, which the formatter cannot fix

    /// <summary><c>line-too-long</c>: a line wider than <c>max_line_length</c> that no rule of the format breaks.</summary>
    public static DiagnosticDescriptor LineTooLong { get; } = Entry(Style, 1, "line-too-long", severity: Warning);

    /// <summary><c>too-many-parameters</c>: a function or an <c>init</c> with more than <c>cartable_max_parameters</c>.</summary>
    public static DiagnosticDescriptor TooManyParameters { get; } = Entry(Style, 2, "too-many-parameters", severity: Warning);

    /// <summary><c>too-many-nested-blocks</c>: a block deeper in its function than <c>cartable_max_nesting</c>.</summary>
    public static DiagnosticDescriptor TooManyNestedBlocks { get; } =
        Entry(Style, 3, "too-many-nested-blocks", severity: Warning);

    // Bugs in cartable

    /// <summary><c>internal-error</c></summary>
    public static DiagnosticDescriptor InternalError { get; } = Entry(Bugs, 1, "internal-error");

    /// <summary>Every entry, in the order of their codes.</summary>
    public static ImmutableArray<DiagnosticDescriptor> All { get; } =
    [
        .. new[]
        {
            InvalidCommandLine,
            InvalidPath,
            FileAccess,
            FileNotUtf8,
            InvalidEditorConfig,
            InvalidName,
            InvalidNumber,
            InvalidText,
            InvalidRegex,
            UnexpectedCharacter,
            TextDirection,
            InvalidIndentation,
            InvalidBlock,
            UnclosedBracket,
            MissingComma,
            UnexpectedToken,
            NestingTooDeep,
            CodeOutsideFunction,
            InvalidDeclaration,
            InvalidFunction,
            InvalidLambda,
            InvalidCall,
            InvalidOperator,
            InvalidIf,
            InvalidPattern,
            InvalidErrorHandling,
            InvalidImport,
            InvalidInheritance,
            InvalidMember,
            InvalidLoop,
            LineTooLong,
            TooManyParameters,
            TooManyNestedBlocks,
            InternalError,
        }.OrderBy(entry => entry.Code, StringComparer.Ordinal),
    ];

    /// <summary>The entry of a slug or a code, in any case: <c>invalid-declaration</c>, <c>3014</c>, <c>f001</c>.</summary>
    /// <param name="slugOrCode">What the user typed.</param>
    /// <returns>The entry, or null when no entry has that slug or code.</returns>
    public static DiagnosticDescriptor? Find(string slugOrCode) =>
        All.FirstOrDefault(entry =>
            string.Equals(entry.Slug, slugOrCode, StringComparison.OrdinalIgnoreCase)
            || string.Equals(entry.Code, slugOrCode, StringComparison.OrdinalIgnoreCase)
        );

    static DiagnosticDescriptor Entry(
        DiagnosticCategory category,
        int number,
        string slug,
        string? wrong = null,
        string? right = null,
        DiagnosticSeverity severity = Error
    ) => new(category, number, slug, severity, wrong, right);
}
