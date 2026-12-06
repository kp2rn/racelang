using Cartable.Syntax.Green;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

// The file, `module` and `use` lines, and members: grammar.ebnf, "file and items" and "types you define".
internal sealed partial class Parser
{
    GreenNode ParseCompilationUnit()
    {
        var declarations = new List<GreenElement>();
        var (strayIndents, afterError) = (0, false);
        while (CurrentKind != EndOfFileToken)
        {
            if (SkipStrayLayout(ref strayIndents, afterError))
                continue;
            // The `}` that closes a `namespace` of C#, reported with it.
            if (CurrentKind == CloseBraceToken && namespaces > 0 && Peek(1) is NewLineToken or EndOfFileToken)
            {
                namespaces--;
                SkipLine();
                continue;
            }
            var (start, errors) = (index, diagnostics.Count);
            declarations.Add(
                CurrentKind switch
                {
                    ModuleKeyword => GreenFactory.ModuleDeclaration(Eat(), ParsePath(), ExpectNewLine()),
                    UseKeyword => ParseUse(),
                    _ => ParseMember(topLevel: true),
                }
            );
            afterError = diagnostics.Count > errors;
            if (index == start)
                Skip();
        }
        CloseStrayRun();
        return GreenFactory.CompilationUnit(List(declarations), Eat());
    }

    // `.` is the only separator; the last segment of the path is what is imported. A `:` of earlier
    // Race is reported once, with the line as it reads with `.`, and read as the `.`, so that the line still gives a
    // whole tree.
    GreenNode ParseUse()
    {
        var use = Eat();
        var python = Current is { Kind: IdentifierToken, Text: "python" } && AtName(1) ? Eat() : null;
        TextSpan? colon = null;
        var parts = new List<GreenElement> { ExpectName() };
        while (CurrentKind is DotToken or ColonToken && AtName(Peek(1) == ColonToken ? 2 : 1))
        {
            parts.Add(ReadUseSeparator(ref colon));
            parts.Add(ExpectName());
        }
        var path = GreenFactory.Path(List(parts));
        var alias = CurrentKind == AsKeyword ? ParseAlias() : null;
        var selection =
            alias is null && CurrentKind is DotToken or ColonToken && Peek(1) == OpenBraceToken
                ? ParseUseSelection(ref colon)
                : null;
        if (colon is { } span)
        {
            var written = Text(path) + (alias is null ? "" : " " + Text(alias)) + (selection is null ? "" : Text(selection));
            Report(
                DiagnosticCatalog.InvalidImport,
                span,
                MessageId.ImportColon,
                ("separator", span.Length == 2 ? "::" : ":"),
                ("fixed", "use " + (python is null ? "" : "python ") + written.Replace("::", ".").Replace(':', '.'))
            );
        }
        return GreenFactory.UseDeclaration(use, python, path, alias, selection, ExpectNewLine());
    }

    GreenNode ParseAlias() => GreenFactory.Alias(Eat(), ExpectName());

    GreenNode ParseUseSelection(ref TextSpan? colon) =>
        GreenFactory.UseSelection(
            ReadUseSeparator(ref colon),
            Eat(),
            ParseSeparated(ParseUseName, CloseBraceToken),
            Expect(CloseBraceToken)
        );

    // A separator of a path: a `.`, or the `:` of earlier Race or the `::` of Rust, whose first place is kept for the
    // error of the line.
    GreenToken ReadUseSeparator(ref TextSpan? colon)
    {
        if (CurrentKind == DotToken)
            return Eat();
        var doubled = Peek(1) == ColonToken;
        colon ??= new TextSpan(CurrentSpan.Start, doubled ? 2 : 1);
        Skip();
        if (doubled)
            Skip();
        return Missing(DotToken);
    }

    GreenNode ParseUseName() => GreenFactory.UseName(ExpectName(), CurrentKind == AsKeyword ? ParseAlias() : null);

    GreenNode ParsePath()
    {
        var parts = new List<GreenElement> { ExpectName() };
        while (CurrentKind == DotToken && AtName(1))
        {
            parts.Add(Eat());
            parts.Add(ExpectName());
        }
        return GreenFactory.Path(List(parts));
    }

    // What a declaration may start with: P2 checks which modifiers go together, and where.
    internal static bool IsModifier(SyntaxKind kind) =>
        IsVisibility(kind)
        || kind
            is StaticKeyword
                or AbstractKeyword
                or SealedKeyword
                or VirtualKeyword
                or OverrideKeyword
                or PartialKeyword
                or ReadonlyKeyword
                or LazyKeyword
                or SharedKeyword
                or AtomicKeyword;

    static bool IsVisibility(SyntaxKind kind) => kind is PublicKeyword or InternalKeyword or ProtectedKeyword or PrivateKeyword;

    static bool StartsDeclaration(SyntaxKind kind) =>
        kind
            is ConstKeyword
                or TypeKeyword
                or FnKeyword
                or StructKeyword
                or RecordKeyword
                or ClassKeyword
                or EnumKeyword
                or InterfaceKeyword;

    // `name: Type`; a keyword in the place of the name is reported by ParseField. `public: virtual fn f()` is C++.
    bool AtField() =>
        Peek(1) == ColonToken
        && (CurrentKind == IdentifierToken || AtKeywordName() && StartsType(Peek(2)) && !IsModifier(Peek(2)));

    // Items and members share one rule: P2 checks which declarations are valid where, but for what the top of a file
    // cannot hold (ReportMemberAtTop). Spec 4.2: a declaration without a visibility is private.
    GreenNode ParseMember(bool topLevel = false, bool local = false)
    {
        var first = index;
        var modifiers = new List<GreenElement>();
        while (IsModifier(CurrentKind) && !AtField())
            modifiers.Add(Eat());
        var list = List(modifiers);

        // `static init:` is the Python habit of a header colon, not a field `init: Type`: ParseBlock reports it.
        var staticHeader =
            IsInit
            && Peek(1) == ColonToken
            && Peek(2) == NewLineToken
            && modifiers.Any(modifier => modifier.Kind == StaticKeyword);
        var field = AtField() && !staticHeader;
        // `extend` is a name elsewhere. Without a modifier, `extend (` is a call that strayed out of a function, and
        // `extend fn` starts a type only as `extend fn(`.
        var extend =
            Current is { Kind: IdentifierToken, Text: "extend" }
            && StartsType(Peek(1))
            && (list is not null || Peek(1) != OpenParenToken)
            && (Peek(1) != FnKeyword || Peek(2) == OpenParenToken);
        // `init` is a name elsewhere (`public init: int`, `base.init(name)`). It starts a constructor when `(` follows
        // after modifiers or before a block, and `static init` ends its line, or its header colon. A bare
        // `init(x: int)` with no block is not one, as it was not before.
        var staticInit =
            !field
            && IsInit
            && (Peek(1) == NewLineToken || staticHeader)
            && modifiers.Any(modifier => modifier.Kind == StaticKeyword);
        var init =
            staticInit
            || !field
                && IsInit
                && Peek(1) == OpenParenToken
                && (list is not null || HasBlockAfterLine() || BracesFollow(index + 1));
        var declaration = field || extend || init || StartsDeclaration(CurrentKind);
        if (declaration)
            CloseStrayRun();
        if (topLevel && !field && declaration)
            ReportMemberAtTop(modifiers, first, init);

        if (field)
            return ParseField(list, topLevel);
        if (init)
            return ParseInit(list, modifiers.Any(modifier => modifier.Kind == StaticKeyword));
        if (extend)
            return GreenFactory.ExtendDeclaration(list, Eat(), ParseValueType(), ParseImplementsIfAny(), ParseTypeBody(None));
        switch (CurrentKind)
        {
            case ConstKeyword:
            {
                var (keyword, name, type) = (Eat(), ExpectName(), ParseTypeAnnotationIfAny());
                var isKeyword = ExpectIs(out var reported);
                var errors = diagnostics.Count;
                var value = ParseExpression();
                // In a function, `const parts = line.split(",")` of JavaScript is a variable: a constant of Race is known
                // before the program runs, and its name is in capitals.
                var variable = local && name.Text.Any(char.IsLower);
                FillDeclaration(
                    reported,
                    $"{(variable ? "" : $"{Words(list)}const ")}{name.Text}{(type is null ? "" : Text(type))}",
                    value,
                    errors
                );
                return GreenFactory.ConstDeclaration(list, keyword, name, type, isKeyword, value, ExpectNewLine());
            }
            case TypeKeyword:
            {
                var (keyword, name, generics) = (Eat(), ExpectName(), ParseGenericParameters());
                var isKeyword = ExpectIs(out var reported);
                var errors = diagnostics.Count;
                var aliased = ParseType();
                FillDeclaration(
                    reported,
                    $"{Words(list)}type {name.Text}{(generics is null ? "" : Text(generics))}",
                    aliased,
                    errors
                );
                return GreenFactory.TypeAliasDeclaration(list, keyword, name, generics, isKeyword, aliased, ExpectNewLine());
            }
            case FnKeyword:
                return ParseFunction(list, modifiers.Any(modifier => modifier.Kind == AbstractKeyword));
            case StructKeyword or RecordKeyword or ClassKeyword or EnumKeyword or InterfaceKeyword:
            {
                var keyword = Eat();
                var name = ExpectName();
                var generics = ParseGenericParameters();
                SkipOtherInheritance(keyword, name, generics);
                var extends =
                    CurrentKind == ExtendsKeyword
                        ? GreenFactory.ExtendsClause(Eat(), ParseSeparatedNamedTypes(CommaToken))
                        : null;
                var implements = ParseImplementsIfAny();
                // The parent comes first: after the interfaces, it is reported once and skipped.
                if (CurrentKind == ExtendsKeyword && extends is null)
                {
                    var (span, from) = (CurrentSpan, index);
                    while (CurrentKind is not (NewLineToken or EndOfFileToken or OpenBraceToken))
                        Skip();
                    var head = keyword.Text + " " + name.Text + (generics is null ? "" : Text(generics));
                    Report(
                        DiagnosticCatalog.InvalidInheritance,
                        span,
                        MessageId.ExtendsFirst,
                        ("fixed", $"{head} {Source(from, index)}{(implements is null ? "" : " " + Text(implements))}")
                    );
                }
                var body = ParseTypeBody(keyword.Kind);
                return GreenFactory.TypeDeclaration(list, keyword, name, generics, extends, implements, body);
            }
            case PassKeyword:
                return GreenFactory.PassMember(list, Eat(), ExpectNewLine());
            // Spec 2.2: a variant starts with an uppercase letter, alone on its line or before its fields; at the top of a
            // file, such a line is code.
            case IdentifierToken
                when char.IsUpper(Current.Text[0])
                    && !topLevel
                    && !AtOtherConstructor()
                    && Peek(1) is OpenParenToken or NewLineToken or EndOfFileToken or CommaToken:
                return GreenFactory.EnumVariant(
                    list,
                    Eat(),
                    CurrentKind == OpenParenToken ? ParseParameterList() : null,
                    ExpectNewLine()
                );
            case IdentifierToken when Current.Text == "namespace" && Peek(1) == IdentifierToken:
                return ParseNamespace(list);
            default:
                ReportMisplacedLine(list, topLevel);
                var incomplete = GreenFactory.IncompleteMember(list, SkipRestOfLine());
                SkipBlockOrBraces();
                return incomplete;
        }
    }

    bool IsInit => Current is { Kind: IdentifierToken, Text: "init" };

    // A `{` right after the bracket that opens at `open` closes: a block in braces on the line.
    bool BracesFollow(int open) => ClosingBracket(open) is { } close && TokenAt(close + 1).Kind == OpenBraceToken;

    // `namespace Shop` of C#, with its braces or a `;`: reported once. What it holds is read as the declarations of the
    // file, which the layout leaves unjoined, and the `}` that closes it is skipped (ParseCompilationUnit).
    GreenNode ParseNamespace(GreenNode? list)
    {
        var (span, from) = (CurrentSpan, index + 1);
        var end = DottedNameEnd(from) ?? from;
        Report(
            DiagnosticCatalog.InvalidDeclaration,
            span,
            MessageId.Namespace,
            ("name", end > from ? Source(from, end) : "...")
        );
        var braceOnLine = TokenAt(end).Kind == OpenBraceToken;
        if (braceOnLine)
            namespaces++;
        var member = GreenFactory.IncompleteMember(list, SkipRestOfLine());
        // The `{` alone on the next line, as C# writes it, which the layout leaves on its line (OpensNamespace).
        if (!braceOnLine && CurrentKind == OpenBraceToken && Peek(1) is NewLineToken or EndOfFileToken)
        {
            namespaces++;
            SkipLine();
        }
        return member;
    }

    // Ends a run of statements outside any function: its one error counts them and marks the last.
    void CloseStrayRun()
    {
        if (inStrayRun && strayError >= 0)
            diagnostics[strayError] = diagnostics[strayError] with
            {
                Arguments = [strayWhere, MessageArgument.Number("count", strayCount)],
                Related = strayCount > 1 ? strayLast : null,
            };
        inStrayRun = false;
    }

    // The value after `=` or `is` on this line, quoted from the source when it reads as Race, a final `;` left out.
    string ValueOnLine(int from)
    {
        var end = from;
        while (TokenAt(end).Kind is not (NewLineToken or EndOfFileToken or IndentToken or DedentToken))
            end++;
        if (end > from && TokenAt(end - 1) is { Kind: BadToken, Text: ";" })
            end--;
        return end > from ? QuotedExpression(Source(from, end)) : "...";
    }

    // Spec 4: the top of a file holds constants, type aliases, functions, types and extensions. An `init` belongs in a
    // type, and so do the words that only a member takes; `static`, `abstract`, `sealed` and `partial` also start a
    // class. A field there is reported by ParseField.
    void ReportMemberAtTop(List<GreenElement> modifiers, int first, bool init)
    {
        if (init)
        {
            Report(DiagnosticCatalog.InvalidMember, CurrentSpan, MessageId.InitOutsideType);
            return;
        }
        var typeFollows = CurrentKind is StructKeyword or RecordKeyword or ClassKeyword or EnumKeyword or InterfaceKeyword;
        for (var i = 0; i < modifiers.Count; i++)
            if (
                modifiers[i].Kind
                    is VirtualKeyword
                        or OverrideKeyword
                        or ReadonlyKeyword
                        or LazyKeyword
                        or SharedKeyword
                        or AtomicKeyword
                        or ProtectedKeyword
                || !typeFollows && modifiers[i].Kind is StaticKeyword or AbstractKeyword or SealedKeyword or PartialKeyword
            )
            {
                var word = ((GreenToken)modifiers[i]).Text;
                Report(DiagnosticCatalog.InvalidMember, SpanOf(first + i), MessageId.MemberWordAtTop, ("word", word));
                return;
            }
    }

    // `public Dog(name: text)` of C# and its block, or an `init` without parentheses and its block.
    bool AtOtherConstructor() =>
        inConstructed && CurrentKind == IdentifierToken && (IsInit || char.IsUpper(Current.Text[0])) && HasBlockAfterLine();

    // The line that starts here is followed by an indented block.
    bool HasBlockAfterLine()
    {
        var at = index;
        while (TokenAt(at).Kind is not (NewLineToken or EndOfFileToken))
            at++;
        return TokenAt(at + 1).Kind == IndentToken;
    }

    // `init(parameters) ! Error` and its block, or `static init`. A result type is reported once and
    // skipped; a missing block is the one error of every block.
    GreenNode ParseInit(GreenNode? modifiers, bool isStatic)
    {
        var init = Eat();
        if (isStatic && CurrentKind == OpenParenToken)
            Report(DiagnosticCatalog.InvalidMember, CurrentSpan, MessageId.StaticInitParentheses);
        var parameters = CurrentKind == OpenParenToken ? ParseParameterList() : null;
        if (CurrentKind == ColonToken && Peek(1) != NewLineToken || CurrentKind == ArrowToken)
        {
            var (span, from) = (CurrentSpan, index);
            while (CurrentKind is not (BangToken or NewLineToken or EndOfFileToken))
                Skip();
            Report(DiagnosticCatalog.InvalidMember, span, MessageId.InitResult, ("result", Source(from, index)));
        }
        var errorType = CurrentKind == BangToken ? GreenFactory.ErrorClause(Eat(), ParseValueType()) : null;
        return GreenFactory.InitDeclaration(modifiers, init, parameters, errorType, ParseBlock());
    }

    // `class Dog(Animal)` of Python and `class Dog : Animal` of C#: reported once, then skipped. A colon with nothing
    // after it is the Python habit of a block header.
    void SkipOtherInheritance(GreenToken keyword, GreenToken name, GreenNode? generics)
    {
        var colon = CurrentKind == ColonToken && Peek(1) == IdentifierToken;
        if (!colon && CurrentKind != OpenParenToken)
            return;
        Report(
            DiagnosticCatalog.InvalidInheritance,
            CurrentSpan,
            MessageId.Inheritance,
            MessageArgument.Key("keyword", keyword.Text),
            ("name", name.Text + (generics is null ? "" : Text(generics))),
            ("parent", Parent(colon))
        );
        if (!colon)
        {
            SkipParenthesized();
            return;
        }
        while (CurrentKind is not (ImplementsKeyword or OpenBraceToken or NewLineToken or EndOfFileToken))
            Skip();
    }

    // The parent named after `(` or `:`, with its type arguments, `zoo.Animal<T>`: `...` when it is no single type.
    string Parent(bool colon)
    {
        var (from, depth, at) = (index + 1, 0, index + 1);
        for (; TokenAt(at).Kind is IdentifierToken or DotToken or LessThanToken or GreaterThanToken or CommaToken; at++)
        {
            depth += TokenAt(at).Kind switch
            {
                LessThanToken => 1,
                GreaterThanToken => -1,
                _ => 0,
            };
            if (depth < 0 || depth == 0 && TokenAt(at).Kind == CommaToken)
                break;
        }
        var ends = colon
            ? TokenAt(at).Kind is NewLineToken or ImplementsKeyword or OpenBraceToken or CommaToken
            : TokenAt(at).Kind == CloseParenToken;
        return at > from && depth == 0 && TokenAt(from).Kind == IdentifierToken && ends ? Source(from, at) : "...";
    }

    GreenNode? ParseImplementsIfAny() =>
        CurrentKind == ImplementsKeyword ? GreenFactory.ImplementsClause(Eat(), ParseSeparatedNamedTypes(CommaToken)) : null;

    // The members of a type, which starts with `keyword`, or of an extension.
    GreenNode ParseTypeBody(SyntaxKind keyword)
    {
        var outer = (inInterface, inConstructed, inType);
        (inInterface, inConstructed, inType) = (
            keyword == InterfaceKeyword,
            keyword is ClassKeyword or StructKeyword or RecordKeyword,
            true
        );
        var body = ParseMemberBlock();
        (inInterface, inConstructed, inType) = outer;
        return body;
    }

    // A line that is not a declaration, at the top of a file or in a type: explain the habit it most likely comes from.
    // After a modifier, it was meant as a declaration, not as code.
    void ReportMisplacedLine(GreenNode? list, bool topLevel)
    {
        var hasModifiers = list is not null;
        var where = MessageArgument.Key("where", inType ? "type" : "file");
        var word = Current is { Kind: IdentifierToken, Text: var text } ? text : "";
        // The modifiers as a help writes them: `static` belongs to a member only.
        var words = topLevel ? Words(list).Replace("static ", "", StringComparison.Ordinal) : Words(list);
        if (word is "import" or "from" or "using")
            ReportImport();
        // `constructor(title)` of JavaScript.
        else if (word == "constructor" && Peek(1) == OpenParenToken)
            ReportInit(index);
        // `PASS_MARK = 10` of Python at the top of a file: a constant without `const`.
        else if (
            topLevel
            && word.Length > 0
            && word.All(letter => char.IsUpper(letter) || char.IsAsciiDigit(letter) || letter == '_')
            && Peek(1) is EqualsToken or IsKeyword
        )
            Report(
                DiagnosticCatalog.InvalidDeclaration,
                CurrentSpan,
                MessageId.FileVariable,
                ("head", word),
                ("value", ValueOnLine(index + 2))
            );
        // `main()` at the end of a JavaScript file, `if __name__ == "__main__":` of Python.
        else if (word == "main" && Peek(1) == OpenParenToken && Peek(2) == CloseParenToken)
            Report(
                DiagnosticCatalog.CodeOutsideFunction,
                CurrentSpan,
                MessageId.EntryCall,
                MessageArgument.Key("what", "line")
            );
        else if (CurrentKind == IfKeyword && TokenAt(index + 1) is { Kind: IdentifierToken, Text: "__name__" })
            Report(
                DiagnosticCatalog.CodeOutsideFunction,
                CurrentSpan,
                MessageId.EntryCall,
                MessageArgument.Key("what", "block")
            );
        else if (word is "def" or "function" && AtName(1) && Peek(2) == OpenParenToken)
            ReportPythonDef();
        // `export function f()` of JavaScript, `pub fn f()` of Rust.
        else if (word is "export" or "pub" && Peek(1) != OpenParenToken)
            Report(
                DiagnosticCatalog.InvalidDeclaration,
                CurrentSpan,
                MessageId.ShareWord,
                ("word", TokenAt(index + 1) is { Kind: IdentifierToken, Text: "default" } ? "export default" : word)
            );
        else if (word == "impl" && Peek(1) != OpenParenToken)
            ReportImpl();
        // `var size: int is 3` of Kotlin and Swift, `let` of Swift, in a type.
        else if (inType && word is "var" or "let" or "val" && AtName(1) && Peek(2) == ColonToken)
            Report(DiagnosticCatalog.InvalidDeclaration, CurrentSpan, MessageId.FieldWord, ("word", word));
        // `void main()`, `int Add(int a, int b)` of C, C# and Java: the result type before the name. `Main` at the top
        // of a file is the entry point, `fn main()`.
        else if (TypeBeforeName(index) is { } function && TokenAt(function + 1).Kind == OpenParenToken)
        {
            var name = TokenAt(function).Text;
            var entry = topLevel && name == "Main";
            var parameters = entry || TokenAt(function + 2).Kind == CloseParenToken ? "()" : "(...)";
            var result = word == "void" ? "" : ": " + ForeignType(index, function);
            Report(
                DiagnosticCatalog.InvalidFunction,
                CurrentSpan,
                MessageId.TypedFunction,
                ("declaration", $"{words}fn {(entry ? "main" : name)}{parameters}{result}")
            );
        }
        // `public string Name;` and `int count = 0` of C# and Java: a field or a variable, the type first.
        else if (
            TypeBeforeName(index) is { } field
            && TokenAt(field + 1).Kind is NewLineToken or EndOfFileToken or EqualsToken or BadToken
        )
        {
            var name = TokenAt(field).Text;
            var type = InferredType(word) ? "" : ": " + ForeignType(index, field);
            var value = TokenAt(field + 1).Kind == EqualsToken ? ValueOnLine(field + 2) : null;
            if (topLevel)
                Report(
                    DiagnosticCatalog.InvalidDeclaration,
                    CurrentSpan,
                    MessageId.FileVariable,
                    ("head", name + type),
                    ("value", value ?? "...")
                );
            else
                Report(
                    DiagnosticCatalog.InvalidDeclaration,
                    CurrentSpan,
                    MessageId.TypeFirst,
                    ("declaration", $"{words}{name}{type}{(value is null ? "" : " is " + value)}")
                );
        }
        else if (AtOtherConstructor())
            ReportInit(index);
        // `public override speak(): text` of C#, Java and Kotlin: a method without `fn`.
        else if (hasModifiers && CurrentKind == IdentifierToken && Peek(1) == OpenParenToken)
            Report(DiagnosticCatalog.InvalidFunction, CurrentSpan, MessageId.MethodWithoutFn, ("name", word));
        else if (
            !hasModifiers
            && (
                CurrentKind
                    is MutKeyword
                        or IfKeyword
                        or ForKeyword
                        or WhileKeyword
                        or MatchKeyword
                        or ReturnKeyword
                        or AssertKeyword
                        or ParallelKeyword
                        or LockKeyword
                        or TryKeyword
                        or YieldKeyword
                        or BaseKeyword
                || CurrentKind == IdentifierToken
                    && (
                        char.IsLower(word[0])
                        || Peek(1) is DotToken or OpenParenToken or OpenBracketToken or EqualsToken or PlusEqualsToken
                    )
            )
        )
        {
            // One error for the run, at its first line; CloseStrayRun counts the lines and marks the last.
            if (!inStrayRun)
            {
                (inStrayRun, strayCount, strayWhere) = (true, 0, where);
                strayError = ReportFirst(DiagnosticCatalog.CodeOutsideFunction, CurrentSpan, MessageId.CodeOutsideFunction);
            }
            strayCount++;
            strayLast = CurrentSpan;
        }
        else
            Report(
                DiagnosticCatalog.UnexpectedToken,
                CurrentSpan,
                MessageId.ExpectedDeclaration,
                Describe("found", Current),
                where
            );
    }

    // `import math`, `import numpy as np` and `from collections import Counter, deque` of Python give the `use python`
    // line to write. Another form, such as `import { readFileSync } from "fs"` of JavaScript or `using System;` of C#,
    // gives the rule alone: no Python package stands behind it.
    void ReportImport()
    {
        var (word, span) = (Current.Text, CurrentSpan);
        if (
            word == "import"
            && DottedNameEnd(index + 1) is { } end
            && Aliased(end) is var last
            && TokenAt(last).Kind == NewLineToken
        )
        {
            Report(DiagnosticCatalog.InvalidImport, span, MessageId.PythonImport, ("module", Source(index + 1, last)));
            return;
        }
        if (
            word == "from"
            && DottedNameEnd(index + 1) is { } module
            && TokenAt(module) is { Kind: IdentifierToken, Text: "import" }
        )
        {
            var names = new List<string>();
            var at = module + 1;
            while (TokenAt(at).Kind == IdentifierToken)
            {
                var after = Aliased(at + 1);
                names.Add(Source(at, after));
                at = TokenAt(after).Kind == CommaToken ? after + 1 : after;
                if (TokenAt(after).Kind != CommaToken)
                    break;
            }
            if (names.Count > 0 && TokenAt(at).Kind == NewLineToken)
            {
                Report(
                    DiagnosticCatalog.InvalidImport,
                    span,
                    MessageId.PythonFromImport,
                    ("module", Source(index + 1, module)),
                    ("name", names.Count == 1 ? names[0] : $"{{{string.Join(", ", names)}}}")
                );
                return;
            }
        }
        Report(DiagnosticCatalog.InvalidImport, span, MessageId.OtherImport);
    }

    // The end of the dotted name that starts at a token, `numpy.linalg`, or null when no name starts there.
    int? DottedNameEnd(int at)
    {
        if (TokenAt(at).Kind != IdentifierToken)
            return null;
        for (at++; TokenAt(at).Kind == DotToken && TokenAt(at + 1).Kind == IdentifierToken; at += 2) { }
        return at;
    }

    // After a name, the end of its `as alias` if it has one.
    int Aliased(int at) => TokenAt(at).Kind == AsKeyword && TokenAt(at + 1).Kind == IdentifierToken ? at + 2 : at;

    // `impl Point` and `impl Display for Point` of Rust: the extension to write.
    void ReportImpl()
    {
        var head =
            Peek(1) == IdentifierToken && Peek(2) is NewLineToken or OpenBraceToken ? TokenAt(index + 1).Text
            : Peek(1) == IdentifierToken && Peek(2) == ForKeyword && Peek(3) == IdentifierToken
                ? $"{TokenAt(index + 3).Text} implements {TokenAt(index + 1).Text}"
            : "...";
        Report(DiagnosticCatalog.InvalidDeclaration, CurrentSpan, MessageId.ImplBlock, ("head", head));
    }

    // A Python habit: `def greet(name):`, at the top of a file or inside a function. `__init__` is no Race name.
    void ReportPythonDef()
    {
        if (TokenAt(index + 1).Text == "__init__")
        {
            ReportInit(index + 1);
            return;
        }
        var header = RaceHeader(index + 1, $"fn {TokenAt(index + 1).Text}");
        Report(
            DiagnosticCatalog.InvalidFunction,
            CurrentSpan,
            MessageId.PythonDef,
            ("word", Current.Text),
            ("name", TokenAt(index + 1).Text),
            MessageArgument.Key(
                "parameters",
                header is not null ? "written"
                    : Peek(3) == CloseParenToken ? "none"
                    : "some"
            ),
            ("header", header ?? "")
        );
    }

    // A constructor of Python, JavaScript or C#, whose parameters open after `name`.
    void ReportInit(int name)
    {
        var header = RaceHeader(name, "public init");
        Report(
            DiagnosticCatalog.InvalidMember,
            CurrentSpan,
            MessageId.WriteInit,
            MessageArgument.Key("shown", header is null ? "no" : "yes"),
            ("header", header ?? "")
        );
    }

    // A header as Race writes it, `fn letter(avg: float): text`: `start`, then the parameters that open after `name`
    // without `self`, then the result written after `->`. Null unless each parameter has its type and the whole reads
    // as Race, so that the help never writes code Race refuses.
    string? RaceHeader(int name, string start)
    {
        if (TokenAt(name + 1).Kind != OpenParenToken || ClosingBracket(name + 1) is not { } close)
            return null;
        var from = name + 2;
        if (TokenAt(from).Kind == SelfKeyword)
            from += TokenAt(from + 1).Kind == CommaToken ? 2 : 1;
        // Each parameter, from its start to the next `,` outside brackets, is `name: Type`; its type as Race names it.
        var (parameters, depth, segment) = (new List<string>(), 0, from);
        for (var at = from; at <= close; at++)
            if (at == close || depth == 0 && TokenAt(at).Kind == CommaToken)
            {
                if (at > segment && TokenAt(segment + 1).Kind != ColonToken)
                    return null;
                if (at > segment)
                    parameters.Add($"{TokenAt(segment).Text}: {ForeignType(segment + 2, at)}");
                segment = at + 1;
            }
            else if (TokenAt(at).Kind is OpenParenToken or OpenBracketToken or LessThanToken)
                depth++;
            else if (TokenAt(at).Kind is CloseParenToken or CloseBracketToken or GreaterThanToken)
                depth--;
        // `end` is the last token of the header: the `)`, or the last of the result type after `->`, which `None` of
        // Python leaves out.
        var (end, result) = (close, "");
        if (TokenAt(close + 1).Kind == ArrowToken)
        {
            for (
                end = close + 1;
                TokenAt(end + 1).Kind is not (ColonToken or NewLineToken or OpenBraceToken or EndOfFileToken);

            )
                end++;
            result =
                end == close + 1 ? ": ..."
                : end == close + 2 && TokenAt(end).Text == "None" ? ""
                : ": " + ForeignType(close + 2, end + 1);
        }
        // Then the line ends, or a `:` or a `{` opens the block; `: base(name)` of C# is more than a header.
        if (
            TokenAt(end + 1).Kind == ColonToken
                ? TokenAt(end + 2).Kind is not (NewLineToken or EndOfFileToken)
                : TokenAt(end + 1).Kind is not (NewLineToken or OpenBraceToken or EndOfFileToken)
        )
            return null;
        var header = $"{start}({string.Join(", ", parameters)}){result}";
        return
            header.Length <= 60
            && !header.Contains('\n')
            && SyntaxTree.Parse($"class C\n    {header}\n        pass\n").Diagnostics.IsEmpty
            ? header
            : null;
    }

    GreenNode ParseFunction(GreenNode? modifiers, bool isAbstract)
    {
        var fn = Eat();
        var name = ExpectName();
        var generics = ParseGenericParameters();
        var parameters = ParseFunctionParameters(name);
        var returnType = ParseReturnClause(ParseValueType);
        var errorType = CurrentKind == BangToken ? GreenFactory.ErrorClause(Eat(), ParseValueType()) : null;
        // A body is an indented block; a required interface method and an `abstract` one end with their line. P2
        // reports an `abstract` method with a body.
        var body = !inInterface && !isAbstract || CurrentKind == NewLineToken && Peek(1) == IndentToken ? ParseBlock() : null;
        var newLine = body is null ? ExpectNewLine() : null;
        return GreenFactory.FunctionDeclaration(
            modifiers,
            fn,
            name,
            generics,
            parameters,
            returnType,
            errorType,
            body,
            newLine
        );
    }

    // Parentheses are always written: a missing list is reported, then read as an empty one.
    GreenNode ParseFunctionParameters(GreenToken name)
    {
        if (CurrentKind == OpenParenToken)
            return ParseParameterList();
        Report(
            DiagnosticCatalog.InvalidFunction,
            new TextSpan(PreviousEnd(), 0),
            MessageId.FunctionParentheses,
            ("name", name.Text)
        );
        return GreenFactory.ParameterList(Missing(OpenParenToken), List([]), Missing(CloseParenToken));
    }

    // `: Product`, the result of a function or of a function type. A Rust `->` is reported once, then read as the `:`.
    GreenNode? ParseReturnClause(Func<GreenNode> parseType)
    {
        // `fn main():` at the end of a line is the header colon of a block, not a result.
        if (CurrentKind == ColonToken && Peek(1) != NewLineToken)
            return GreenFactory.ReturnClause(Eat(), parseType());
        if (CurrentKind != ArrowToken)
            return null;
        var arrow = CurrentSpan;
        Skip();
        var errors = diagnostics.Count;
        var type = parseType();
        Report(DiagnosticCatalog.InvalidFunction, arrow, MessageId.ResultArrow, ("type", Quoted(type, errors)));
        return GreenFactory.ReturnClause(Missing(ColonToken), type);
    }

    // A stored field and a computed property have one shape: P2 tells them apart by what the value
    // reads. A `match` value ends with its arms, so the line break is optional.
    GreenNode ParseField(GreenNode? modifiers, bool topLevel = false)
    {
        // A field at the top of a file is a variable: reported before the name is read, then with its declaration.
        var variable = topLevel ? ReportFirst(DiagnosticCatalog.InvalidDeclaration, CurrentSpan, MessageId.FileVariable) : -1;
        var name = ExpectName();
        var type = GreenFactory.TypeAnnotation(Eat(), ParseType());
        var head = Words(modifiers) + name.Text + Text(type);
        if (CurrentKind is not (IsKeyword or EqualsToken or FatArrowToken))
        {
            Fill(variable, ("head", name.Text + Text(type)), ("value", "..."));
            return FinishField(modifiers, name, type, null, ExpectNewLine());
        }
        int reported;
        GreenToken isKeyword;
        if (CurrentKind == FatArrowToken)
        {
            // The old `total: int => e` is read as `is`, so that the value is still read, then reported once, with it.
            reported = ReportFirst(DiagnosticCatalog.InvalidDeclaration, CurrentSpan, MessageId.PropertyArrow);
            Skip();
            isKeyword = Missing(IsKeyword);
        }
        else
            isKeyword = ExpectIs(out reported);
        var errors = diagnostics.Count;
        var (value, newLine) = ParseValue(out var afterValue);
        FillDeclaration(reported, head, value, errors, afterValue);
        FillDeclaration(variable, name.Text + Text(type), value, errors, afterValue);
        return FinishField(modifiers, name, type, GreenFactory.DefaultValueClause(isKeyword, value), newLine);
    }

    // The block under a field line is read as accessors only when it starts with one; any other block
    // keeps the error of an indentation that opens nothing.
    GreenNode FinishField(GreenNode? modifiers, GreenToken name, GreenNode type, GreenNode? value, GreenToken? newLine) =>
        GreenFactory.FieldDeclaration(
            modifiers,
            name,
            type,
            value,
            newLine,
            CurrentKind == IndentToken && AtAccessor(index + 1) ? ParseAccessors() : null
        );

    // Modifiers, then `get` or `set`: both stay names elsewhere (`map.get(key)`, `set is Set()`). A name followed by
    // `:` and a type is a field (`public get: int`), unless it has no modifier and a block under it: `get: int` and its
    // block is an accessor written with a type, which ParseAccessor reports. `get:` at the end of a line is the
    // Python habit of a header colon.
    bool AtAccessor(int at)
    {
        var start = at;
        while (IsModifier(TokenAt(at).Kind))
            at++;
        if (TokenAt(at) is not { Kind: IdentifierToken, Text: "get" or "set" })
            return false;
        if (TokenAt(at + 1).Kind != ColonToken || !StartsType(TokenAt(at + 2).Kind))
            return true;
        if (at != start)
            return false;
        while (TokenAt(at).Kind is not (NewLineToken or EndOfFileToken))
            at++;
        return TokenAt(at + 1).Kind == IndentToken;
    }

    // `set(value)` with a block and no `get` with a block gives one `invalid-member`, on the `set`, unless an accessor
    // line is broken: one mistake, one error. An error in a body does not hide it. What P2 checks (two `get`, an `is`
    // value with a `get`) is not here.
    GreenNode ParseAccessors()
    {
        var hasGet = false;
        var broken = false;
        TextSpan? setBlock = null;
        var indent = Eat();
        var (accessors, dedent) = ParseItems(() =>
        {
            var accessor = ParseAccessor(out var keywordSpan, out var lineBroken);
            broken |= lineBroken;
            var hasBody = accessor.GetSlot(AccessorDeclarationSyntax.BodySlot) is not null;
            if (hasBody && accessor.GetSlot(AccessorDeclarationSyntax.KeywordSlot) is GreenToken { Text: "get" })
                hasGet = true;
            else if (hasBody)
                setBlock ??= keywordSpan;
            return accessor;
        });
        if (!hasGet && setBlock is { } span && !broken)
            Report(
                DiagnosticCatalog.InvalidMember,
                span,
                MessageId.SetWithoutGet,
                MessageArgument.Key("where", inInterface ? "interface" : "type")
            );
        return GreenFactory.AccessorBlock(indent, accessors, dedent);
    }

    // The rest of a line in error, its line break, and the block under it, so that nothing under it is read again.
    GreenToken SkipLineAndBlock()
    {
        while (CurrentKind is not (NewLineToken or DedentToken or EndOfFileToken))
            Skip();
        var newLine = Expect(NewLineToken);
        SkipBlock();
        return newLine;
    }

    // `get`, `set(value)` and their blocks, or a bare `private set`. The habits of C# and Python are reported once and
    // read on: `get => x`, `get { }`, `get:`, `get()`, `set(value: int)`. `broken` tells that the line has an error.
    GreenNode ParseAccessor(out TextSpan keywordSpan, out bool broken)
    {
        broken = true;
        // After the first line, anything else in the block is reported once and skipped, with the lines under it.
        if (!AtAccessor(index))
        {
            keywordSpan = CurrentSpan;
            Report(DiagnosticCatalog.InvalidMember, CurrentSpan, MessageId.ExpectedAccessor);
            return GreenFactory.AccessorDeclaration(null, Missing(IdentifierToken), null, null, SkipLineAndBlock());
        }
        var modifiers = new List<GreenElement>();
        while (IsModifier(CurrentKind))
            modifiers.Add(Eat());
        keywordSpan = CurrentSpan;
        var keyword = Eat();
        var isSet = keyword.Text == "set";
        var errors = diagnostics.Count;
        GreenNode? value = null;
        if (CurrentKind == OpenParenToken)
        {
            // `set(value)`, with the trailing comma `cartable fmt` writes when the list spans several lines.
            var simple =
                Peek(1) == IdentifierToken
                && (Peek(2) == CloseParenToken || Peek(2) == CommaToken && Peek(3) == CloseParenToken);
            if (!isSet || !simple)
                Report(DiagnosticCatalog.InvalidMember, CurrentSpan, isSet ? MessageId.SetParameter : MessageId.GetParentheses);
            value = ParseParameterList();
        }
        var atBlock =
            CurrentKind == NewLineToken && Peek(1) == IndentToken
            || CurrentKind == ColonToken && Peek(1) == NewLineToken
            || CurrentKind == OpenBraceToken;
        // Anything else after the keyword: one error for the line (none more after a bad `get()`), and its block skipped.
        if (!atBlock && CurrentKind is not (NewLineToken or EndOfFileToken))
        {
            if (diagnostics.Count == errors && CurrentKind == FatArrowToken)
                Report(DiagnosticCatalog.InvalidMember, CurrentSpan, MessageId.AccessorArrow, ("keyword", keyword.Text));
            // `get -> int`, a type written after the keyword: the property has it.
            else if (
                diagnostics.Count == errors
                && (CurrentKind == ArrowToken || CurrentKind == ColonToken && StartsType(Peek(1)))
            )
                Report(DiagnosticCatalog.InvalidMember, CurrentSpan, MessageId.AccessorType, ("keyword", keyword.Text));
            else if (diagnostics.Count == errors)
                Report(DiagnosticCatalog.UnexpectedToken, CurrentSpan, MessageId.LineShouldEnd, Describe("found", Current));
            return GreenFactory.AccessorDeclaration(List(modifiers), keyword, value, null, SkipLineAndBlock());
        }
        broken = diagnostics.Count > errors || CurrentKind is ColonToken or OpenBraceToken;
        if (isSet && value is null && atBlock)
        {
            Report(DiagnosticCatalog.InvalidMember, keywordSpan, MessageId.SetWithoutValue);
            broken = true;
        }
        // A `set(value)` without its block gets the one error of every block.
        if (atBlock || value is not null && diagnostics.Count == errors)
            return GreenFactory.AccessorDeclaration(List(modifiers), keyword, value, ParseBlock(), null);
        // `get` has a block everywhere: a property without `get` is read already.
        if (!isSet && diagnostics.Count == errors)
        {
            Report(DiagnosticCatalog.InvalidMember, keywordSpan, MessageId.GetWithoutBlock);
            broken = true;
        }
        return GreenFactory.AccessorDeclaration(List(modifiers), keyword, value, null, ExpectNewLine());
    }

    GreenNode ParseMemberBlock()
    {
        var (newLine, indent, members, dedent) = ParseIndented(() => ParseMember());
        return GreenFactory.MemberBlock(newLine, indent, members, dedent);
    }

    GreenNode? ParseGenericParameters() =>
        CurrentKind == LessThanToken
            ? GreenFactory.GenericParameterList(
                Eat(),
                ParseSeparated(ParseGenericParameter, GreaterThanToken),
                Expect(GreaterThanToken)
            )
            : null;

    GreenNode ParseGenericParameter() =>
        GreenFactory.GenericParameter(
            ExpectName(),
            CurrentKind == ColonToken ? GreenFactory.GenericConstraint(Eat(), ParseSeparatedNamedTypes(PlusToken)) : null
        );

    GreenNode ParseParameterList() =>
        GreenFactory.ParameterList(
            Eat(),
            InBrackets(() => ParseSeparated(ParseParameter, CloseParenToken)),
            Expect(CloseParenToken)
        );

    GreenNode ParseParameter()
    {
        // A Python habit: `self` first among the parameters of a method, which Race gives without a declaration.
        if (CurrentKind == SelfKeyword)
            Report(DiagnosticCatalog.InvalidFunction, CurrentSpan, MessageId.SelfParameter);
        // `string name`, `int[] xs` and `final int x` of C, C# and Java: the type before the name, reported once and
        // skipped. The help writes this parameter and the next ones written the same way, which one error per line would
        // leave for later rounds.
        else if (ForeignParameter(index) is { } first)
        {
            // The first of a run reports the run, whose other parameters are read once each: a long run costs no more.
            if (index > foreignParametersEnd)
            {
                var (parameters, last) = (new List<string>(), first.Name);
                for (var at = index; ForeignParameter(at) is { } parameter; at = parameter.Name + 2)
                {
                    var written = TokenAt(parameter.Name).Text;
                    parameters.Add(
                        InferredType(TokenAt(parameter.Type).Text)
                            ? written
                            : $"{written}: {ForeignType(parameter.Type, parameter.Name)}"
                    );
                    last = parameter.Name;
                    if (TokenAt(parameter.Name + 1).Kind != CommaToken)
                        break;
                }
                foreignParametersEnd = last;
                var help = string.Join(", ", parameters);
                Report(
                    DiagnosticCatalog.InvalidFunction,
                    new TextSpan(CurrentSpan.Start, SpanOf(last).End - CurrentSpan.Start),
                    MessageId.ParameterTypeFirst,
                    ("parameters", help.Length <= 60 ? help : parameters[0] + ", ...")
                );
            }
            while (index < first.Name)
                Skip();
        }
        var (name, type) = (ExpectName(), ParseTypeAnnotationIfAny());
        return GreenFactory.Parameter(name, type, ParseDefaultValue(name.Text + (type is null ? "" : Text(type))));
    }

    // A parameter of C, C# or Java at a token: `final` or `const` if any, a type, its name and what ends a parameter.
    (int Type, int Name)? ForeignParameter(int at)
    {
        var type = TokenAt(at) is { Text: "final" } or { Kind: ConstKeyword } ? at + 1 : at;
        return TypeBeforeName(type) is { } name && TokenAt(name + 1).Kind is CommaToken or CloseParenToken or EqualsToken
            ? (type, name)
            : null;
    }

    // `is 1`, the default value of a parameter, if any.
    GreenNode? ParseDefaultValue(string head)
    {
        if (CurrentKind is not (IsKeyword or EqualsToken))
            return null;
        var isKeyword = ExpectIs(out var reported);
        var errors = diagnostics.Count;
        var value = ParseExpression();
        FillDeclaration(reported, head, value, errors);
        return GreenFactory.DefaultValueClause(isKeyword, value);
    }

    GreenNode? ParseTypeAnnotationIfAny() => CurrentKind == ColonToken ? GreenFactory.TypeAnnotation(Eat(), ParseType()) : null;
}
