using Cartable.Syntax.Green;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

// Statements, blocks and `match`: grammar.ebnf, "statements".
internal sealed partial class Parser
{
    GreenNode ParseBlock()
    {
        var (newLine, indent, statements, dedent) = ParseIndented(ParseStatement);
        return GreenFactory.Block(newLine, indent, statements, dedent);
    }

    GreenNode ParseStatement()
    {
        if (AtVariable())
            return ParseVariable();
        // `int count = 0`, `List<int> xs = []`, `string s` and `Point p = Point(1, 2)` of C, C# and Java: the type
        // before the name. Without `=`, only a word that names a type starts one.
        if (
            Current.Text is not ("let" or "var")
            && (
                TypeBeforeName(index) is { } name
                    ? TokenAt(name + 1).Kind is EqualsToken or NewLineToken or EndOfFileToken
                        || TokenAt(name + 1) is { Kind: BadToken, Text: ";" }
                    : (SyntaxFacts.IsPredefinedType(CurrentKind) || CurrentKind == IdentifierToken)
                        && Peek(1) == IdentifierToken
                        && Peek(2) == EqualsToken
            )
        )
            return ParseVariable(typeFirst: true);
        switch (CurrentKind)
        {
            // `for (int i = 0; i < n; i++)`, `for (const x of xs)`, `foreach (var x in xs)`.
            case ForKeyword or IdentifierToken when AtOtherLoop():
                return ParseOtherLoop();
            // Rust, C# and JavaScript habits: `let x = 1`, `let mut x = 1`, `var x = 1`.
            case IdentifierToken when Current.Text is "let" or "var" && AtName(1):
                return ParseVariable(habit: true);
            // A Python habit, `def greet(name):`.
            case IdentifierToken when Current.Text == "def" && AtName(1) && Peek(2) == OpenParenToken:
            {
                ReportPythonDef();
                var incomplete = GreenFactory.IncompleteStatement(SkipRestOfLine());
                SkipBlock();
                return incomplete;
            }
            case TryKeyword when AtTryBlock():
                return ParseTryBlock();
            case ElseKeyword:
            {
                Report(DiagnosticCatalog.InvalidIf, CurrentSpan, MessageId.ElseWithoutIf);
                var incomplete = GreenFactory.IncompleteStatement(SkipRestOfLine());
                SkipBlock();
                return incomplete;
            }
            case ReturnKeyword:
            {
                var keyword = Eat();
                if (CurrentKind == NewLineToken)
                    return GreenFactory.ReturnStatement(keyword, null, Eat());
                var (value, newLine) = ParseValue();
                return GreenFactory.ReturnStatement(keyword, value, newLine);
            }
            case IfKeyword:
                return ParseIf();
            case WhileKeyword:
                return GreenFactory.WhileStatement(Eat(), ParseExpression(), ParseBlock());
            case ForKeyword:
                return ParseFor(null);
            case ParallelKeyword when Peek(1) == ForKeyword:
                return ParseFor(Eat());
            case ParallelKeyword:
                return GreenFactory.ParallelStatement(Eat(), ParseBlock());
            case LockKeyword:
                return GreenFactory.LockStatement(Eat(), ParseSeparatedOnLine(ParseExpression), ParseBlock());
            case MatchKeyword:
                return GreenFactory.ExpressionStatement(ParseMatch(), null);
            case BreakKeyword or ContinueKeyword or PassKeyword:
                return GreenFactory.SimpleStatement(Eat(), ExpectNewLine());
            case YieldKeyword:
                return GreenFactory.YieldStatement(Eat(), ParseExpression(), ExpectNewLine());
            case AssertKeyword:
            {
                var keyword = Eat();
                var condition = ParseExpression();
                var comma = Accept(CommaToken);
                var message = comma is null ? null : ParseExpression();
                return GreenFactory.AssertStatement(keyword, condition, comma, message, ExpectNewLine());
            }
            case ConstKeyword
            or PublicKeyword
            or InternalKeyword
            or PrivateKeyword
            or FnKeyword
            or StructKeyword
            or RecordKeyword
            or ClassKeyword
            or EnumKeyword
            or InterfaceKeyword
            or TypeKeyword:
            case var kind when IsModifier(kind) && (IsModifier(Peek(1)) || StartsDeclaration(Peek(1))):
                return GreenFactory.DeclarationStatement(ParseMember(local: true));
            default:
                return ParseExpressionStatement();
        }
    }

    // Spec 6.1: a statement that starts with `mut`, `shared` or `atomic`, or with a name or a tuple of names followed by
    // `is` or `:`, declares a variable. An `is` test cannot start a statement, so `name is` is never one. `as` there
    // is the declaration of Race before its first release, reported by ParseVariable. A keyword in the place of the
    // name is reported there too.
    bool AtVariable()
    {
        if (CurrentKind is MutKeyword or SharedKeyword or AtomicKeyword)
            return true;
        if (AtKeywordName() && (Peek(1) == IsKeyword || Peek(1) == ColonToken && StartsType(Peek(2))))
            return true;
        var after = CurrentKind switch
        {
            IdentifierToken => Peek(1),
            OpenParenToken when ClosingBracket(index) is { } close => TokenAt(close + 1).Kind,
            _ => None,
        };
        return after is IsKeyword or ColonToken;
    }

    // `name is value`, `mut total: float is 0.0`, `(low, high) is bounds`. After `let` or `var`, a habit of another
    // language, the word is skipped, then reported with the declaration it stands for, `mut count is 0`, once the value is
    // read.
    GreenNode ParseVariable(bool habit = false, bool typeFirst = false)
    {
        var (habitSpan, habitWord) = (CurrentSpan, Current.Text);
        // A type written first is skipped whole, `List<int>`, and written after the name as Race names it.
        var nameAt = typeFirst ? TypeBeforeName(index) ?? index + 1 : index + 1;
        var foreignType = ForeignType(index, nameAt);
        if (typeFirst)
            habitSpan = new TextSpan(habitSpan.Start, SpanOf(nameAt - 1).End - habitSpan.Start);
        habit |= typeFirst;
        if (habit)
            while (index < nameAt)
                Skip();
        // `shared is 3` has no modifier: the keyword stands for the name.
        var modifier = CurrentKind is MutKeyword or SharedKeyword or AtomicKeyword && Peek(1) != IsKeyword ? Eat() : null;
        var errors = diagnostics.Count;
        var binding = ParseDeclaredNames();
        // A name Race refuses is not quoted: `let base = 3`. The habit, first on the line, is the one error shown.
        var badName = diagnostics.Count > errors;
        errors = diagnostics.Count;
        var type = ParseTypeAnnotationIfAny();
        var head =
            badName || diagnostics.Count > errors || type is not null && Unquotable(type)
                ? "..."
                : (modifier is null ? "" : modifier.Text + " ") + Text(binding) + (type is null ? "" : Text(type));

        GreenToken isKeyword;
        TextSpan? equals = null;
        if (CurrentKind == EqualsToken)
        {
            // A Python and JavaScript habit: `total: int = 0`.
            if (!habit)
                equals = CurrentSpan;
            Skip();
            isKeyword = Missing(IsKeyword);
        }
        else
            isKeyword = Expect(IsKeyword);
        errors = diagnostics.Count;
        var (value, newLine) = ParseValue(out var afterValue);
        if (typeFirst)
            Report(
                DiagnosticCatalog.InvalidDeclaration,
                habitSpan,
                MessageId.TypeFirst,
                (
                    "declaration",
                    $"{(head == "..." || InferredType(habitWord) ? head : $"{head}: {foreignType}")} is {Quoted(value, errors, until: afterValue)}"
                )
            );
        else if (habit)
            Report(
                DiagnosticCatalog.InvalidDeclaration,
                habitSpan,
                MessageId.LetOrVar,
                ("word", habitWord),
                ("head", head),
                ("value", Quoted(value, errors, until: afterValue)),
                MessageArgument.Key("mut", modifier?.Kind == MutKeyword ? "yes" : "no")
            );
        else if (equals is { } span)
            Report(
                DiagnosticCatalog.InvalidDeclaration,
                span,
                MessageId.DeclareWithEquals,
                ("head", head),
                ("value", Quoted(value, errors, until: afterValue))
            );
        return GreenFactory.VariableStatement(modifier, binding, type, isKeyword, value, newLine);
    }

    // The names of a variable or of `for`: a pattern where nothing is tested, so `ok` and `err` are names and `:` is no type.
    GreenNode ParseDeclaredNames()
    {
        declaringNames = true;
        var names = ParseSinglePattern();
        declaringNames = false;
        return names;
    }

    GreenNode ParseIf()
    {
        var ifKeyword = Eat();
        var condition = ParseExpression();
        var body = ParseBlock();
        var clauses = new List<GreenElement>();
        while (CurrentKind == ElseKeyword || Current is { Kind: IdentifierToken, Text: "elif" })
        {
            if (CurrentKind == IdentifierToken)
            {
                Report(DiagnosticCatalog.InvalidIf, CurrentSpan, MessageId.Elif);
                Skip();
                clauses.Add(GreenFactory.ElseClause(Missing(ElseKeyword), Missing(IfKeyword), ParseExpression(), ParseBlock()));
                continue;
            }
            var elseKeyword = Eat();
            var elseIf = Accept(IfKeyword);
            var elseCondition = elseIf is null ? null : ParseExpression();
            clauses.Add(GreenFactory.ElseClause(elseKeyword, elseIf, elseCondition, ParseBlock()));
        }
        return GreenFactory.IfStatement(ifKeyword, condition, body, List(clauses));
    }

    // The loops of C, C# and JavaScript: one error, with the Race loop when its parts read simply, then the line and
    // its block skipped.
    // The parentheses after `for` hold what no pattern of Race holds, a `;`, or `in` or `of` at their top level, or
    // start with a declaration, `int i` without its `;`, and `in` does not follow them: `for (a, b) in pairs` is Race.
    // After `foreach`, a call is Race too, `foreach(x in xs)` among them: a declaration word must start the parentheses,
    // `foreach (var x in xs)`.
    bool AtOtherLoop()
    {
        var foreachWord = Current is { Kind: IdentifierToken, Text: "foreach" };
        if (
            CurrentKind != ForKeyword && !foreachWord
            || Peek(1) != OpenParenToken
            || ClosingBracket(index + 1) is not { } close
        )
            return false;
        if (
            foreachWord
            && !(Peek(3) == IdentifierToken && (Peek(2) == IdentifierToken || SyntaxFacts.IsPredefinedType(Peek(2))))
        )
            return false;
        if (!foreachWord && TokenAt(close + 1).Kind == InKeyword)
            return false;
        if (LoopDeclaration(index + 2) is not null)
            return true;
        for (var (at, depth) = (index + 2, 0); at < close; at++)
        {
            var token = TokenAt(at);
            depth += token.Kind switch
            {
                OpenParenToken or OpenBracketToken or OpenBraceToken => 1,
                CloseParenToken or CloseBracketToken or CloseBraceToken => -1,
                _ => 0,
            };
            if (
                depth == 0
                && (token.Kind == InKeyword || token is { Kind: BadToken, Text: ";" } or { Kind: IdentifierToken, Text: "of" })
            )
                return true;
        }
        return false;
    }

    GreenNode ParseOtherLoop()
    {
        var span = CurrentSpan;
        var open = index + 1;
        var close = ClosingBracket(open) ?? open;
        var parts = new List<(int From, int To)>();
        for (var (from, at) = (open + 1, open + 1); at <= close; at++)
            if (at == close || TokenAt(at) is { Kind: BadToken, Text: ";" })
            {
                parts.Add((from, at));
                from = at + 1;
            }
        // `(int i = 0; i < n; i++)`: a counter that goes up by a known step to a bound it stops before.
        if (parts.Count == 3 && Counted(parts) is { } range)
            Report(
                DiagnosticCatalog.InvalidLoop,
                span,
                MessageId.CountingLoop,
                ("name", TokenText(parts[1].From)),
                ("range", range)
            );
        // `([const | var | let | type] x of|in xs)`: the loop variable and what it goes through.
        else if (parts.Count == 1 && Each(parts[0]) is var (each, values))
            Report(DiagnosticCatalog.InvalidLoop, span, MessageId.LoopForm, ("name", each), ("values", values));
        else
        {
            // A counter that counts down or by an unknown step: its name only.
            var counter = parts.Count == 3 && TokenAt(parts[1].From).Kind == IdentifierToken ? TokenText(parts[1].From) : "...";
            Report(DiagnosticCatalog.InvalidLoop, span, MessageId.LoopForm, ("name", counter), ("values", "..."));
        }
        var incomplete = GreenFactory.IncompleteStatement(SkipRestOfLine());
        SkipBlockOrBraces();
        return incomplete;
    }

    string TokenText(int at) => TokenAt(at).Text;

    // A declaration that opens the parentheses of a loop at `at`, `int i`, `let i` or `const line`: where its name is.
    int? LoopDeclaration(int at) =>
        TokenAt(at) is { Kind: ConstKeyword } or { Kind: IdentifierToken, Text: "let" }
            ? TokenAt(at + 1).Kind == IdentifierToken
                ? at + 1
                : null
            : TypeBeforeName(at);

    // `int i = 0; i < n; i++`: the `range` that counts the same, or null when the loop counts down, by an unknown step,
    // or to a bound other than `<`. The parts are quoted only when they read as Race.
    string? Counted(List<(int From, int To)> parts)
    {
        var (init, test, step) = (parts[0], parts[1], parts[2]);
        var at = init.From;
        if (TokenAt(at + 1).Kind == IdentifierToken)
            at++;
        if (TokenAt(at).Kind != IdentifierToken || TokenAt(at + 1).Kind != EqualsToken)
            return null;
        var name = TokenText(at);
        if (TokenText(test.From) != name || TokenAt(test.From + 1).Kind != LessThanToken)
            return null;
        var by = StepOf(step, name);
        if (by is null)
            return null;
        var (start, stop) = (QuotedExpression(Source(at + 2, init.To)), QuotedExpression(Source(test.From + 2, test.To)));
        return by == "1" ? $"range({start}, {stop})" : $"range({start}, {stop}, {by})";
    }

    // `i++`, `++i` and `i += 1` count by 1, `i += 2` by 2; any other step gives null.
    string? StepOf((int From, int To) part, string name)
    {
        var (from, length) = (part.From, part.To - part.From);
        bool Plus(int at) => TokenAt(at).Kind == PlusToken;
        if (length == 3 && TokenText(from) == name && Plus(from + 1) && Plus(from + 2))
            return "1";
        if (length == 3 && Plus(from) && Plus(from + 1) && TokenText(from + 2) == name)
            return "1";
        if (
            length == 3
            && TokenText(from) == name
            && TokenAt(from + 1).Kind == PlusEqualsToken
            && TokenAt(from + 2).Kind == IntLiteralToken
        )
            return TokenText(from + 2);
        return null;
    }

    // `const x of xs`, `var x in xs`, `x in xs`: the loop variable and what it goes through, quoted when it reads as Race.
    (string Name, string Values) Each((int From, int To) part)
    {
        var at = part.From;
        if (TokenAt(at + 1).Kind == IdentifierToken)
            at++;
        // Not `x in xs`: the name of a declaration that starts the part, `int i = 0 i < n` whose `;` are gone, if any.
        if (TokenAt(at).Kind != IdentifierToken || TokenAt(at + 1) is not ({ Kind: InKeyword } or { Text: "of" }))
            return (LoopDeclaration(part.From) is { } name ? TokenText(name) : "...", "...");
        return (TokenText(at), QuotedExpression(Source(at + 2, part.To)));
    }

    GreenNode ParseFor(GreenToken? parallel) =>
        GreenFactory.ForStatement(parallel, Eat(), ParseDeclaredNames(), Expect(InKeyword), ParseExpression(), ParseBlock());

    // A `try` block: `try:` (Python), a block under `try`, or `try {` and its `catch` (C#, JavaScript). After `try` and a
    // map, `try {"a": f()}`, the next statement may use `catch` or `finally` as a name.
    bool AtTryBlock()
    {
        if (Peek(1) != OpenBraceToken)
            return Peek(1) == ColonToken || Peek(1) == NewLineToken && Peek(2) is IndentToken or OpenBraceToken;
        if (ClosingBracket(index + 1) is not { } close)
            return false;
        var nextLine = TokenAt(close + 1).Kind == NewLineToken;
        var next = nextLine ? close + 2 : close + 1;
        if (TokenAt(next).Kind != IdentifierToken || TokenAt(next + 1).Kind == ColonToken)
            return false;
        // A handler word after the `}` is no valid Race, so a line that is not finished yet (`} catch (E e)`) is a handler.
        return nextLine ? AtHandler(next) : TokenAt(next).Text is "catch" or "except" or "finally";
    }

    // What follows a `try` block, `catch (E e) {`, `except E as e:`, `else:` or `finally {`: a word that no statement
    // starts with, or a name before what cannot follow one.
    bool AtHandler(int at)
    {
        if (TokenAt(at).Kind == ElseKeyword)
            return true;
        if (TokenAt(at) is not { Kind: IdentifierToken, Text: "catch" or "except" or "finally" })
            return false;
        var next = TokenAt(at + 1).Kind == OpenParenToken && ClosingBracket(at + 1) is { } close ? close + 1 : at + 1;
        return TokenAt(next).Kind switch
        {
            NewLineToken => TokenAt(next + 1).Kind is IndentToken or OpenBraceToken,
            StarToken or AsKeyword => TokenAt(at).Text == "except",
            var kind => kind is ColonToken or OpenBraceToken or IdentifierToken,
        };
    }

    // One error for the whole construct, whose lines are skipped.
    GreenNode ParseTryBlock()
    {
        Report(DiagnosticCatalog.InvalidErrorHandling, CurrentSpan, MessageId.TryCatch);
        var incomplete = GreenFactory.IncompleteStatement(SkipRestOfLine());
        SkipBlockOrBraces();
        while (AtHandler(index))
        {
            SkipLine();
            SkipBlockOrBraces();
        }
        return incomplete;
    }

    // The block of a line that was skipped: indented, or in braces that start the next line.
    void SkipBlockOrBraces()
    {
        SkipBlock();
        if (CurrentKind == OpenBraceToken)
            SkipLine();
    }

    void SkipLine()
    {
        SkipToLineEnd();
        if (CurrentKind == NewLineToken)
            Skip();
    }

    // An expression, then either an assignment operator and a value, or the end of the line.
    GreenNode ParseExpressionStatement()
    {
        var expression = ParseExpression();
        if (EatAssignmentOperator() is { } assignment)
        {
            var (value, newLine) = ParseValue();
            return GreenFactory.AssignmentStatement(expression, assignment, value, newLine);
        }
        return GreenFactory.ExpressionStatement(expression, ExpectNewLine());
    }

    GreenToken? EatAssignmentOperator()
    {
        if (
            CurrentKind
            is EqualsToken
                or PlusEqualsToken
                or MinusEqualsToken
                or StarEqualsToken
                or SlashEqualsToken
                or PercentEqualsToken
                or AmpersandEqualsToken
                or BarEqualsToken
                or CaretEqualsToken
                or LessThanLessThanEqualsToken
        )
            return Eat();
        return AtJoined(GreaterThanEqualsToken) ? EatJoined(GreaterThanGreaterThanEqualsToken) : null;
    }

    // Grammar `value`: an expression and its line break, or a `match`, which ends with its arms.
    (GreenNode Value, GreenToken? NewLine) ParseValue() => ParseValue(out _);

    // A value, then the end of its line; a `match` value ends with its arms. `afterValue` counts the errors once the
    // value and its line are read: a help quotes the value only when nothing else stands on the line, but a `;` at its
    // end, which is reported apart, so that `x = 1;` gives `x is 1` and `x = a ? b : c` never gives `x is a`.
    (GreenNode Value, GreenToken? NewLine) ParseValue(out int afterValue)
    {
        if (CurrentKind == MatchKeyword)
        {
            var match = ParseMatch();
            afterValue = diagnostics.Count;
            return (match, null);
        }
        var value = ParseExpression();
        var semicolon = Current is { Kind: BadToken, Text: ";" } && Peek(1) is NewLineToken or EndOfFileToken;
        afterValue = diagnostics.Count;
        var newLine = ExpectNewLine();
        if (!semicolon)
            afterValue = diagnostics.Count;
        return (value, newLine);
    }

    GreenNode ParseMatch()
    {
        var match = Eat();
        var value = ParseExpression();
        var (newLine, indent, arms, dedent) = ParseIndented(ParseMatchArm);
        return GreenFactory.MatchExpression(match, value, newLine, indent, arms, dedent);
    }

    GreenNode ParseMatchArm()
    {
        // `case Circle(r):` of Python, or of C# and JavaScript: one error for the arm, skipped with its block. `case (` may
        // be a pattern.
        if (Current is { Kind: IdentifierToken, Text: "case" } && StartsPattern(Peek(1)) && Peek(1) != OpenParenToken)
        {
            Report(DiagnosticCatalog.InvalidPattern, CurrentSpan, MessageId.PatternCase);
            return GreenFactory.MatchArm(
                GreenFactory.NamePattern(Missing(IdentifierToken)),
                null,
                Missing(FatArrowToken),
                GreenFactory.IncompleteStatement(SkipLineAndBlock()),
                null
            );
        }
        var pattern = ParsePattern();
        var guard = CurrentKind == IfKeyword ? GreenFactory.MatchGuard(Eat(), ParseOr()) : null;
        if (CurrentKind == NewLineToken || CurrentKind == ColonToken && Peek(1) == NewLineToken)
            return GreenFactory.MatchArm(pattern, guard, null, null, ParseBlock());
        // What stands between the pattern and its `=>` is reported once, or was with a missing pattern, and skipped.
        if (CurrentKind != FatArrowToken && FatArrowFollows())
        {
            var span = new TextSpan(PreviousEnd(), 0);
            // A C# habit: `Circle c =>`, and `err Failure e =>`.
            var named =
                pattern.Kind == NamePattern ? pattern
                : pattern.Kind == WrappedPattern
                && pattern.GetSlot(0) is GreenToken { Text: "err" }
                && pattern.GetSlot(1) is GreenNode { Kind: NamePattern } inner
                    ? inner
                : null;
            if (
                guard is null
                && CurrentKind == IdentifierToken
                && named is not null
                && Text(named) is [var first, ..] type
                && char.IsUpper(first)
            )
                Report(
                    DiagnosticCatalog.InvalidPattern,
                    span,
                    MessageId.PatternNameFirst,
                    ("name", named == pattern ? Current.Text : $"err {Current.Text}"),
                    ("type", type)
                );
            else if (pattern.FullWidth > 0)
                Report(DiagnosticCatalog.InvalidPattern, span, MessageId.ExpectedArrow);
            while (CurrentKind != FatArrowToken)
                Skip();
        }
        var arrow = Expect(FatArrowToken, DiagnosticCatalog.InvalidPattern, MessageId.ExpectedArrow);
        // After `=>`: return, break, continue, pass, an assignment or an expression (an `if` there is a conditional).
        var body = CurrentKind is ReturnKeyword or BreakKeyword or ContinueKeyword or PassKeyword
            ? ParseStatement()
            : ParseExpressionStatement();
        return GreenFactory.MatchArm(pattern, guard, arrow, body, null);
    }
}
