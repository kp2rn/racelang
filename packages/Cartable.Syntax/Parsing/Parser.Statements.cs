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
        switch (CurrentKind)
        {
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
                return GreenFactory.DeclarationStatement(ParseMember());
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
    GreenNode ParseVariable(bool habit = false)
    {
        var (habitSpan, habitWord) = (CurrentSpan, Current.Text);
        if (habit)
            Skip();
        // `shared is 3` has no modifier: the keyword stands for the name.
        var modifier = CurrentKind is MutKeyword or SharedKeyword or AtomicKeyword && Peek(1) != IsKeyword ? Eat() : null;
        var errors = diagnostics.Count;
        var binding = ParseDeclaredNames();
        // The habit is the one error, whatever the name: `let base = 3`. A name Race refuses is not quoted.
        var badName = diagnostics.Count > errors;
        if (habit)
            diagnostics.RemoveRange(errors, diagnostics.Count - errors);
        errors = diagnostics.Count;
        var type = ParseTypeAnnotationIfAny();
        var head =
            badName || diagnostics.Count > errors || type is not null && LacksToken(type)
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
        var (value, newLine) = ParseValue();
        if (habit)
            Report(
                DiagnosticCatalog.InvalidDeclaration,
                habitSpan,
                MessageId.LetOrVar,
                ("word", habitWord),
                ("head", head),
                ("value", Quoted(value, errors)),
                MessageArgument.Key("mut", modifier?.Kind == MutKeyword ? "yes" : "no")
            );
        else if (equals is { } span)
            Report(
                DiagnosticCatalog.InvalidDeclaration,
                span,
                MessageId.DeclareWithEquals,
                ("head", head),
                ("value", Quoted(value, errors))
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
    (GreenNode Value, GreenToken? NewLine) ParseValue() =>
        CurrentKind == MatchKeyword ? (ParseMatch(), null) : (ParseExpression(), ExpectNewLine());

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
