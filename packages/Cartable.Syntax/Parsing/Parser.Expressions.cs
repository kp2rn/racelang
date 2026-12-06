using Cartable.Syntax.Green;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

// Expressions, lowest precedence first: grammar.ebnf, "expressions", and spec 7.1.
internal sealed partial class Parser
{
    GreenNode ParseExpression()
    {
        using var nesting = Nest();
        if (TooDeep)
            return SkipNested(GreenFactory.NameExpression(Missing(IdentifierToken)));
        if (CurrentKind == LambdaKeyword)
            return ParseLambda();
        if (AtOldLambda())
            return ParseOldLambda();
        return CurrentKind switch
        {
            FailKeyword => GreenFactory.FailExpression(Eat(), ParseExpression()),
            TryKeyword => GreenFactory.TryExpression(Eat(), ParseExpression()),
            _ => AtThrow() ? ParseThrow() : ParseConditional(),
        };
    }

    // `throw` (C#, JavaScript) or `raise` (Python) before a value, at the start of a statement or after `else` or `=>`:
    // `throw` and `raise` are names elsewhere.
    bool AtThrow() =>
        Current is { Kind: IdentifierToken, Text: "throw" or "raise" }
        && Peek(1) is IdentifierToken or StringStartToken or SelfKeyword
        && index > 0
        && TokenAt(index - 1).Kind is NewLineToken or IndentToken or DedentToken or ElseKeyword or FatArrowToken;

    // Reported once, with its C# `new` and its Python `from`, then read as `fail`.
    GreenNode ParseThrow()
    {
        var (span, word) = (CurrentSpan, Current.Text);
        Skip();
        if (Current is { Kind: IdentifierToken, Text: "new" } && Peek(1) == IdentifierToken)
            Skip();
        var errors = diagnostics.Count;
        var error = ParseExpression();
        var shown = Quoted(error, errors);
        if (Current is { Kind: IdentifierToken, Text: "from" })
            SkipCause();
        Report(DiagnosticCatalog.InvalidErrorHandling, span, MessageId.Throw, ("word", word), ("error", shown));
        return GreenFactory.FailExpression(Missing(FailKeyword), error);
    }

    // `from e`, up to the end of the line or of the bracket that holds it.
    void SkipCause()
    {
        for (var depth = 0; CurrentKind is not (NewLineToken or DedentToken or EndOfFileToken); Skip())
        {
            if (CurrentKind is OpenParenToken or OpenBracketToken or OpenBraceToken)
                depth++;
            else if (CurrentKind is CloseParenToken or CloseBracketToken or CloseBraceToken)
                depth--;
            if (depth < 0 || depth == 0 && CurrentKind == CommaToken)
                return;
        }
    }

    // `a if c else b` (spec 7.4): right-associative, so `a if c else b if d else e` chooses among three. An `if` after
    // an expression is always a conditional, since a statement `if` starts its line.
    GreenNode ParseConditional()
    {
        var errors = diagnostics.Count;
        var whenTrue = ParseOr();
        if (CurrentKind != IfKeyword)
            return whenTrue;
        var ifKeyword = Eat();
        // The first `else` after the condition is the conditional's: a fallback in the condition takes parentheses.
        var outer = elseEndsExpression;
        elseEndsExpression = true;
        var condition = ParseOr();
        elseEndsExpression = outer;
        var elseKeyword =
            CurrentKind == ElseKeyword
                ? Eat()
                : Expect(
                    ElseKeyword,
                    DiagnosticCatalog.InvalidIf,
                    MessageId.ConditionalWithoutElse,
                    ("value", Quoted(whenTrue, errors)),
                    ("condition", Quoted(condition, errors))
                );
        // Without its `else`, the conditional has no second value either: nothing more to report.
        var whenFalse = elseKeyword.Text.Length > 0 ? ParseExpression() : GreenFactory.NameExpression(Missing(IdentifierToken));
        return GreenFactory.ConditionalExpression(whenTrue, ifKeyword, condition, elseKeyword, whenFalse);
    }

    GreenNode ParseOr() => ParseLogical(ParseXor, OrKeyword, BarToken);

    // `xor` binds between `or` and `and`, as `^` between `|` and `&`.
    GreenNode ParseXor() => ParseLeftAssociative(ParseAnd, kind => kind == XorKeyword);

    GreenNode ParseAnd() => ParseLogical(ParseNot, AndKeyword, AmpersandToken);

    // `and` and `or`. Their C spellings, `&&` and `||`, are reported and read as the words.
    GreenNode ParseLogical(Func<GreenNode> parseOperand, SyntaxKind word, SyntaxKind symbol)
    {
        var left = parseOperand();
        while (true)
        {
            GreenToken op;
            if (CurrentKind == word)
                op = Eat();
            else if (AtDoubled(symbol))
            {
                var (wordText, symbolText) = (SyntaxFacts.GetText(word), SyntaxFacts.GetText(symbol));
                Report(
                    DiagnosticCatalog.InvalidOperator,
                    new TextSpan(CurrentSpan.Start, 2),
                    MessageId.UseWordOperator,
                    // `and` and `or` are keywords: they have a text.
                    ("word", wordText!),
                    ("symbol", symbolText + symbolText)
                );
                Skip();
                Skip();
                op = Missing(word);
            }
            else
                return left;
            left = GreenFactory.BinaryExpression(left, null, op, parseOperand());
        }
    }

    GreenNode ParseNot()
    {
        if (CurrentKind == BangToken)
        {
            Report(DiagnosticCatalog.InvalidOperator, CurrentSpan, MessageId.UseWordOperator, ("word", "not"), ("symbol", "!"));
            Skip();
            return GreenFactory.UnaryExpression(Missing(NotKeyword), ParseDeeper(ParseNot));
        }
        return CurrentKind == NotKeyword ? GreenFactory.UnaryExpression(Eat(), ParseDeeper(ParseNot)) : ParseComparison();
    }

    // A comparison, a chain of them or an `is` test. `<` with `<=` and `>` with `>=` chain, left-nested;
    // any other second comparison is one error, however long the rest, and the tree stays whole.
    GreenNode ParseComparison()
    {
        var errors = diagnostics.Count;
        var left = ParseFallback();
        if (CurrentKind == IsKeyword)
            return GreenFactory.IsExpression(left, Eat(), Accept(NotKeyword), ParsePattern());
        SyntaxKind? previous = null;
        var reported = false;
        var middle = "";
        var first = CurrentSpan;
        while (CurrentKind == NotKeyword && Peek(1) == InKeyword || AtComparison())
        {
            var span = CurrentSpan;
            var not = CurrentKind == NotKeyword ? Eat() : null;
            var op = Eat();
            var right = ParseFallback();
            if (
                previous is { } before
                && !reported
                && !(Ascending(before) && Ascending(op.Kind) || Descending(before) && Descending(op.Kind))
            )
            {
                reported = true;
                // `List<int>()`, `Map<text, int>()`: a type with its arguments, which Race writes in a type only.
                if (
                    before == LessThanToken
                    && op.Kind == GreaterThanToken
                    && left is { Kind: BinaryExpression } chain
                    && chain.GetSlot(BinaryExpressionSyntax.LeftSlot) is GreenNode { Kind: NameExpression } type
                    && Text(type) is [var letter, ..]
                    && char.IsUpper(letter)
                )
                {
                    Report(DiagnosticCatalog.InvalidCall, first, MessageId.TypeArguments);
                    previous = op.Kind;
                    left = GreenFactory.BinaryExpression(left, not, op, right);
                    continue;
                }
                Report(
                    DiagnosticCatalog.InvalidOperator,
                    span,
                    MessageId.ComparisonChainDirection,
                    ("chain", Quoted(left, errors, whole: true)),
                    ("middle", middle),
                    ("next", not is null ? op.Text : $"not {op.Text}"),
                    ("right", Quoted(right, errors, whole: true))
                );
            }
            previous = op.Kind;
            middle = Quoted(right, errors, whole: true);
            left = GreenFactory.BinaryExpression(left, not, op, right);
        }
        return left;
    }

    static bool Ascending(SyntaxKind kind) => kind is LessThanToken or LessThanEqualsToken;

    static bool Descending(SyntaxKind kind) => kind is GreaterThanToken or GreaterThanEqualsToken;

    bool AtComparison() =>
        CurrentKind
            is EqualsEqualsToken
                or BangEqualsToken
                or LessThanToken
                or LessThanEqualsToken
                or GreaterThanEqualsToken
                or InKeyword
        || CurrentKind == GreaterThanToken && !AtJoined(GreaterThanEqualsToken);

    // `x else y`, `x else fail e` and `x else return`, `break` or `continue`, right-associative.
    GreenNode ParseFallback()
    {
        var left = ParseLeftAssociative(ParseBitXor, kind => kind == BarToken && !AtDoubled(BarToken));
        // `??` of C# and JavaScript, which the lexer reports, reads as `else`.
        var coalesce = AtDoubled(QuestionToken) && !elseEndsExpression;
        if (CurrentKind != ElseKeyword && !coalesce || elseEndsExpression)
            return left;
        GreenToken elseKeyword;
        if (coalesce)
        {
            Skip();
            Skip();
            elseKeyword = Missing(ElseKeyword);
        }
        else
            elseKeyword = Eat();
        var right = CurrentKind switch
        {
            FailKeyword => GreenFactory.FailExpression(Eat(), ParseExpression()),
            ReturnKeyword => GreenFactory.JumpExpression(Eat(), AtJumpEnd() ? null : ParseExpression()),
            BreakKeyword or ContinueKeyword => GreenFactory.JumpExpression(Eat(), null),
            _ => AtThrow() ? ParseThrow() : ParseDeeper(ParseFallback),
        };
        return GreenFactory.BinaryExpression(left, null, elseKeyword, right);
    }

    // `return` carries a value unless the expression ends right after it.
    bool AtJumpEnd() =>
        CurrentKind
            is NewLineToken
                or DedentToken
                or EndOfFileToken
                or CommaToken
                or CloseParenToken
                or CloseBracketToken
                or CloseBraceToken;

    GreenNode ParseBitXor() => ParseLeftAssociative(ParseBitAnd, kind => kind == CaretToken);

    GreenNode ParseBitAnd() => ParseLeftAssociative(ParseShift, kind => kind == AmpersandToken && !AtDoubled(AmpersandToken));

    GreenNode ParseShift()
    {
        var left = ParseAdditive();
        while (true)
        {
            GreenToken shift;
            if (CurrentKind == LessThanLessThanToken)
                shift = Eat();
            else if (AtJoined(GreaterThanToken))
                shift = EatJoined(GreaterThanGreaterThanToken);
            else
                return left;
            left = GreenFactory.BinaryExpression(left, null, shift, ParseAdditive());
        }
    }

    GreenNode ParseAdditive() => ParseLeftAssociative(ParseMultiplicative, kind => kind is PlusToken or MinusToken);

    GreenNode ParseMultiplicative() => ParseLeftAssociative(ParseCast, kind => kind is StarToken or SlashToken or PercentToken);

    // `n as float`, left-associative: tighter than arithmetic, looser than a sign, `**` and postfix, so
    // `a * b as float` is `a * (b as float)` and `-x as u8` is `(-x) as u8`, as in Rust.
    GreenNode ParseCast()
    {
        var value = ParseUnary();
        while (CurrentKind == AsKeyword)
            value = GreenFactory.CastExpression(value, Eat(), ParseType());
        return value;
    }

    // `copyof`, `cloneof` and `original` bind like a sign: `cloneof xs |> map(f)` is `cloneof (xs |> map(f))`.
    // Where no value follows, the word stands for a name and ExpectName says it is a keyword: `print(original)`.
    GreenNode ParseUnary()
    {
        if (CurrentKind is MinusToken or TildeToken)
            return GreenFactory.UnaryExpression(Eat(), ParseDeeper(ParseUnary));
        if (CurrentKind is not (CopyofKeyword or CloneofKeyword or OriginalKeyword))
            return ParsePower();
        if (StartsOperand())
            return GreenFactory.UnaryExpression(Eat(), ParseDeeper(ParseUnary));
        // A word that starts a larger expression, `cloneof try f()`: one error, and the rest of the line is still read.
        if (
            Peek(1) is TryKeyword or LambdaKeyword or FailKeyword or MatchKeyword
            || Peek(1) == NotKeyword && Peek(2) != InKeyword
        )
        {
            var word = Eat();
            Report(DiagnosticCatalog.UnexpectedToken, CurrentSpan, MessageId.ExpectedExpression, Describe("found", Current));
            return GreenFactory.UnaryExpression(word, ParseExpression());
        }
        return ParsePower();
    }

    // What a copy word may stand before: a value. Not `-`, which is the binary sign after the word as a name, and not a
    // regex, since `/` divides after the word: write `cloneof (/re/)`.
    bool StartsOperand() =>
        Peek(1)
            is IdentifierToken
                or IntLiteralToken
                or FloatLiteralToken
                or CharLiteralToken
                or StringStartToken
                or TrueKeyword
                or FalseKeyword
                or NoneKeyword
                or SelfKeyword
                or BaseKeyword
                or OpenParenToken
                or OpenBracketToken
                or OpenBraceToken
                or TildeToken
                or CopyofKeyword
                or CloneofKeyword
                or OriginalKeyword
                or AsyncKeyword
                or AwaitKeyword
                or SpawnKeyword
                or UnsafeKeyword
        || Peek(1) == NotKeyword && Peek(2) != InKeyword
        || SyntaxFacts.IsPredefinedType(Peek(1));

    // `**` is right-associative and binds tighter than a sign on its left: -x ** 2 is -(x ** 2).
    GreenNode ParsePower()
    {
        var left = ParsePostfix();
        return CurrentKind == StarStarToken ? GreenFactory.BinaryExpression(left, null, Eat(), ParseDeeper(ParseUnary)) : left;
    }

    GreenNode ParseLeftAssociative(Func<GreenNode> parseOperand, Func<SyntaxKind, bool> isOperator)
    {
        var left = parseOperand();
        while (isOperator(CurrentKind))
            left = GreenFactory.BinaryExpression(left, null, Eat(), parseOperand());
        return left;
    }

    GreenNode ParsePostfix()
    {
        var start = CurrentSpan.Start;
        var expression = ParsePrimary();
        while (true)
        {
            switch (CurrentKind)
            {
                case OpenParenToken:
                    var errors = diagnostics.Count;
                    var arguments = ParseArgumentList();
                    ReportConversionCall(expression, arguments, start, errors);
                    expression = GreenFactory.CallExpression(expression, arguments);
                    break;
                case OpenBracketToken:
                    expression = GreenFactory.IndexExpression(
                        expression,
                        Eat(),
                        InBrackets(ParseIndex),
                        Expect(CloseBracketToken)
                    );
                    break;
                case DotToken:
                    expression = GreenFactory.MemberAccessExpression(expression, Eat(), ExpectName());
                    break;
                case PipeToken or ParallelPipeToken:
                    expression = GreenFactory.PipeExpression(expression, Eat(), ParseStage());
                    break;
                case FanOutToken:
                    var fanOut = Eat();
                    var functions =
                        CurrentKind == OpenBracketToken
                            ? ParseList()
                            : GreenFactory.ListExpression(Expect(OpenBracketToken), null, Missing(CloseBracketToken));
                    expression = GreenFactory.PipeExpression(expression, fanOut, functions);
                    break;
                default:
                    return expression;
            }
        }
    }

    // A pipeline stage is a function, by name or path, called with its other arguments: `map(f)`, `stats.mean()`.
    GreenNode ParseStage()
    {
        var function = GreenFactory.NameExpression(ExpectName());
        while (CurrentKind == DotToken)
            function = GreenFactory.MemberAccessExpression(function, Eat(), ExpectName());
        var arguments =
            CurrentKind == OpenParenToken
                ? ParseArgumentList()
                : GreenFactory.ArgumentList(Expect(OpenParenToken), null, Missing(CloseParenToken));
        return GreenFactory.CallExpression(function, arguments);
    }

    GreenNode ParseIndex()
    {
        var start = CurrentKind == ColonToken ? null : ParseBeforeColon();
        // Not a slice: the index was read, since only a `:` leaves it null.
        if (CurrentKind != ColonToken)
            return start!;
        var colon = Eat();
        var end = CurrentKind == CloseBracketToken ? null : ParseBeforeColon();
        return GreenFactory.SliceExpression(start, colon, end);
    }

    // A Python habit: `float(n)`. Race converts with `as`: `n as float`. A trailing comma, as `cartable fmt`
    // writes over several lines, changes nothing.
    void ReportConversionCall(GreenNode callee, GreenNode arguments, int start, int errors)
    {
        if (
            callee.Kind != NameExpression
            || callee.GetSlot(NameExpressionSyntax.NameSlot) is not GreenToken type
            || !SyntaxFacts.IsPredefinedType(type.Kind)
            || arguments.GetSlot(ArgumentListSyntax.ArgumentsSlot) is not GreenNode { SlotCount: 1 or 2 } list
            || list.GetSlot(0) is not GreenNode argument
            || argument.GetSlot(ArgumentSyntax.NameSlot) is not null
            || argument.GetSlot(ArgumentSyntax.ValueSlot) is not GreenNode value
        )
            return;
        var quoted = Quoted(value, errors, whole: true);
        // `int("4")`: text is read, not converted, and reading can fail.
        if (value.Kind == TextExpression && type.Kind is IntKeyword or FloatKeyword or DecimalKeyword)
        {
            Report(
                DiagnosticCatalog.InvalidCall,
                new TextSpan(start, PreviousEnd() - start),
                MessageId.ParseText,
                ("type", type.Text),
                ("value", quoted)
            );
            return;
        }
        var shown =
            quoted == "..."
            || value.Kind
                is NameExpression
                    or LiteralExpression
                    or CallExpression
                    or MemberAccessExpression
                    or IndexExpression
                    or ParenthesizedExpression
                ? quoted
                : $"({quoted})";
        Report(
            DiagnosticCatalog.InvalidCall,
            new TextSpan(start, PreviousEnd() - start),
            MessageId.ConvertWithAs,
            ("value", shown),
            ("type", type.Text)
        );
    }

    GreenNode ParseArgumentList() =>
        GreenFactory.ArgumentList(
            Eat(),
            InBrackets(() => ParseSeparated(ParseArgument, CloseParenToken)),
            Expect(CloseParenToken)
        );

    GreenNode ParseArgument()
    {
        if (!AtName() || Peek(1) is not (ColonToken or EqualsToken))
            return GreenFactory.Argument(null, null, ParseExpression());
        var name = ExpectName();
        if (CurrentKind == ColonToken)
            return GreenFactory.Argument(name, Eat(), ParseExpression());
        // A Python habit: `height=3.0`, reported with its value once it is read.
        var equals = CurrentSpan;
        Skip();
        var errors = diagnostics.Count;
        var value = ParseExpression();
        Report(
            DiagnosticCatalog.InvalidCall,
            equals,
            MessageId.NamedArgumentEquals,
            ("name", name.Text),
            ("value", Quoted(value, errors))
        );
        return GreenFactory.Argument(name, Missing(ColonToken), value);
    }

    GreenNode ParsePrimary()
    {
        // `Reading { city: c }` of Rust and C#: a value built with braces, reported once; its fields are read as a map.
        if (
            Current is { Kind: IdentifierToken, Text: var type }
            && char.IsUpper(type[0])
            && Peek(1) == OpenBraceToken
            && Peek(2) == IdentifierToken
            && Peek(3) == ColonToken
            && ClosingBracket(index + 1) is { } close
        )
            Report(
                DiagnosticCatalog.InvalidCall,
                CurrentSpan,
                MessageId.BraceConstruction,
                (
                    "call",
                    QuotedExpression($"{type}({Source(index + 2, close)})") is var call and not "..." ? call : $"{type}(...)"
                )
            );
        // `new Point(1, 2)` of C#, Java and JavaScript: reported once, and the call read without it.
        if (Current is { Kind: IdentifierToken, Text: "new" } && Peek(1) == IdentifierToken)
        {
            Report(DiagnosticCatalog.InvalidCall, CurrentSpan, MessageId.NewHabit);
            Skip();
        }
        // A Python habit: f-strings.
        if (Current is { Kind: IdentifierToken, Text: "f" } && Peek(1) == StringStartToken && AtAdjacent())
        {
            Report(DiagnosticCatalog.InvalidText, CurrentSpan, MessageId.TextPrefix, ("prefix", "f"));
            Skip();
            return ParseText();
        }
        if (SyntaxFacts.IsPredefinedType(CurrentKind) || CurrentKind is IdentifierToken or SelfKeyword or BaseKeyword)
            return GreenFactory.NameExpression(Eat());
        switch (CurrentKind)
        {
            case IntLiteralToken
            or FloatLiteralToken
            or CharLiteralToken
            or RegexLiteralToken
            or TrueKeyword
            or FalseKeyword
            or NoneKeyword:
                return GreenFactory.LiteralExpression(Eat());
            case StringStartToken:
                return ParseText();
            case OpenParenToken:
                return ParseParenthesized();
            case OpenBracketToken:
                return ParseList();
            case OpenBraceToken:
                return GreenFactory.MapExpression(
                    Eat(),
                    InBrackets(() => ParseSeparated(ParseMapEntry, CloseBraceToken)),
                    Expect(CloseBraceToken)
                );
            case AsyncKeyword or AwaitKeyword or SpawnKeyword or UnsafeKeyword:
            // A modifier before a name is no value: `protected x: int` in a function.
            case var kind when SyntaxFacts.IsFormerName(kind) && Peek(1) != IdentifierToken:
                return GreenFactory.NameExpression(ExpectName());
            default:
                Report(
                    DiagnosticCatalog.UnexpectedToken,
                    CurrentSpan,
                    MessageId.ExpectedExpression,
                    Describe("found", Current)
                );
                return GreenFactory.NameExpression(Missing(IdentifierToken));
        }
    }

    GreenNode ParseParenthesized()
    {
        var open = Eat();
        return InBrackets(() =>
        {
            var first = ParseExpression();
            if (CurrentKind != CommaToken)
                return GreenFactory.ParenthesizedExpression(open, first, Expect(CloseParenToken));
            var elements = new List<GreenElement> { first };
            while (CurrentKind == CommaToken)
            {
                elements.Add(Eat());
                // `(1,)` is no tuple: its second element is missing. `(,)` and a bracket never closed are reported already.
                if (CurrentKind == CloseParenToken && (elements.Count > 2 || first.FullWidth == 0 || Current.Text.Length == 0))
                    break;
                elements.Add(ParseExpression());
            }
            return GreenFactory.TupleExpression(open, List(elements), Expect(CloseParenToken));
        });
    }

    GreenNode ParseList() =>
        GreenFactory.ListExpression(
            Eat(),
            InBrackets(() => ParseSeparated(ParseExpression, CloseBracketToken)),
            Expect(CloseBracketToken)
        );

    GreenNode ParseMapEntry() => GreenFactory.MapEntry(ParseBeforeColon(), Expect(ColonToken), ParseExpression());

    GreenNode ParseText()
    {
        var start = Eat();
        var contents = new List<GreenElement>();
        while (CurrentKind is StringTextToken or OpenBraceToken)
            contents.Add(CurrentKind == StringTextToken ? GreenFactory.TextPart(Eat()) : ParseInterpolation());
        return GreenFactory.TextExpression(start, List(contents), Expect(StringEndToken));
    }

    GreenNode ParseInterpolation()
    {
        var open = Eat();
        var expression = InBrackets(ParseBeforeColon);
        if (CurrentKind is not (ColonToken or CloseBraceToken))
        {
            Report(DiagnosticCatalog.InvalidText, CurrentSpan, MessageId.HoleShouldEnd, Describe("found", Current));
            while (CurrentKind is not (ColonToken or CloseBraceToken or StringEndToken or EndOfFileToken))
                Skip();
        }
        var format = CurrentKind == ColonToken ? GreenFactory.FormatClause(Eat(), Accept(FormatSpecToken)) : null;
        return GreenFactory.Interpolation(open, expression, format, Expect(CloseBraceToken));
    }

    // `lambda a, b: Type => body` (spec 7.9): the parameters end at `=>`.
    GreenNode ParseLambda()
    {
        var keyword = Eat();
        // A Python habit: `lambda w: w.length`, a value after `:` and no `=>` on the line.
        if (AtName() && Peek(1) == ColonToken && !FatArrowFollows())
        {
            var (reported, name) = (
                ReportFirst(DiagnosticCatalog.InvalidLambda, CurrentSpan, MessageId.PythonLambda),
                Current.Text
            );
            var parameter = GreenFactory.Parameter(ExpectName(), null, null);
            Skip();
            var errors = diagnostics.Count;
            var body = ParseExpression();
            Fill(reported, ("parameter", name), ("body", Quoted(body, errors)));
            return GreenFactory.LambdaExpression(keyword, List([parameter])!, Missing(FatArrowToken), body, null);
        }
        // `lambda (a, b) => e`: the parentheses are reported once, with the lambda as Race writes it, then skipped.
        var parenthesized =
            CurrentKind == OpenParenToken && ClosingBracket(index) is { } close && TokenAt(close + 1).Kind == FatArrowToken;
        var parentheses = parenthesized
            ? ReportFirst(DiagnosticCatalog.InvalidLambda, CurrentSpan, MessageId.LambdaParentheses)
            : -1;
        var before = diagnostics.Count;
        var parameters = ParseLambdaParameters(parenthesized);
        var lambda = ParseLambdaBody(keyword, parameters);
        Fill(
            parentheses,
            ("parameters", Quoted(parameters, before)),
            ("body", lambda.GetSlot(LambdaExpressionSyntax.BodySlot) is GreenNode value ? Quoted(value, before) : "...")
        );
        return lambda;
    }

    // `x => e` and `(a, b) => e`, the lambdas of earlier Race: read as `lambda x => e`, then reported once, with it.
    GreenNode ParseOldLambda()
    {
        var parenthesized = CurrentKind == OpenParenToken;
        var reported = ReportFirst(DiagnosticCatalog.InvalidLambda, CurrentSpan, MessageId.LambdaKeyword);
        var errors = diagnostics.Count;
        var parameters = ParseLambdaParameters(parenthesized);
        var lambda = ParseLambdaBody(Missing(LambdaKeyword), parameters);
        Fill(
            reported,
            ("parameters", Quoted(parameters, errors)),
            ("body", lambda.GetSlot(LambdaExpressionSyntax.BodySlot) is GreenNode body ? Quoted(body, errors) : "...")
        );
        return lambda;
    }

    // One expression, or the block that follows a `=>` at the end of its line, inside brackets. When
    // the next line is no deeper, the block is missing: reported once, the line is left to the bracket.
    GreenNode ParseLambdaBody(GreenToken keyword, GreenNode parameters)
    {
        var arrow = Expect(FatArrowToken);
        // A JavaScript habit, `x => { return x }`: no map starts with a statement.
        if (
            CurrentKind == OpenBraceToken
            && Peek(1) is ReturnKeyword or ConstKeyword or IfKeyword or ForKeyword or WhileKeyword
        )
        {
            Report(DiagnosticCatalog.InvalidBlock, CurrentSpan, MessageId.BracesBlock);
            for (var close = ClosingBracket(index) ?? index; index <= close; )
                Skip();
        }
        else if (!inBrackets || arrow.TrailingTrivia is not [.., { Kind: EndOfLineTrivia }])
            return GreenFactory.LambdaExpression(keyword, parameters, arrow, ParseExpression(), null);
        else if (CurrentKind == NewLineToken)
            return GreenFactory.LambdaExpression(keyword, parameters, arrow, null, InBrackets(ParseBlock, inside: false));
        else
            Report(DiagnosticCatalog.InvalidBlock, new TextSpan(PreviousEnd(), 0), MessageId.ExpectedBlock);
        var missing = GreenFactory.Block(Missing(NewLineToken), Missing(IndentToken), null, Missing(DedentToken));
        return GreenFactory.LambdaExpression(keyword, parameters, arrow, null, missing);
    }

    // One or more `name` or `name: Type`, no default and no trailing comma: a missing name is reported once.
    GreenNode ParseLambdaParameters(bool parenthesized)
    {
        if (parenthesized)
            Skip();
        var parameters = new List<GreenElement>();
        if (CurrentKind == FatArrowToken)
        {
            Report(DiagnosticCatalog.InvalidLambda, CurrentSpan, MessageId.LambdaWithoutParameter);
            parameters.Add(GreenFactory.Parameter(Missing(IdentifierToken), null, null));
        }
        else
            do
            {
                parameters.Add(GreenFactory.Parameter(ExpectName(), ParseTypeAnnotationIfAny(), null));
                if (CurrentKind != CommaToken)
                    break;
                // A comma after the last parameter is reported, then skipped.
                if (Peek(1) is FatArrowToken or CloseParenToken)
                {
                    Report(DiagnosticCatalog.InvalidLambda, CurrentSpan, MessageId.LambdaTrailingComma);
                    Skip();
                    break;
                }
                parameters.Add(Eat());
            } while (true);
        // `lambda x is 1 => x`: what stands before the `=>` is reported once and skipped.
        if (CurrentKind is not (FatArrowToken or CloseParenToken) && FatArrowFollows())
        {
            if (CurrentKind == IsKeyword)
                Report(DiagnosticCatalog.InvalidLambda, CurrentSpan, MessageId.LambdaDefault, ("default", Default()));
            else
                Report(
                    DiagnosticCatalog.UnexpectedToken,
                    CurrentSpan,
                    MessageId.ExpectedToken,
                    Describe("expected", FatArrowToken),
                    Describe("found", Current)
                );
            while (CurrentKind != FatArrowToken)
                Skip();
        }
        if (parenthesized && CurrentKind == CloseParenToken)
            Skip();
        return List(parameters)!;
    }

    // `is 1`, from the current token to the `=>` of the lambda.
    string Default()
    {
        var end = index;
        while (TokenAt(end).Kind is not (FatArrowToken or NewLineToken or EndOfFileToken))
            end++;
        return Source(index, end);
    }

    // A `=>` before the end of the line or of the bracket that holds the lambda: tells `lambda w: w.length` from a typed
    // parameter, `lambda item: Item => item.sku`.
    bool FatArrowFollows()
    {
        var depth = 0;
        for (var i = index; i < tokens.Length; i++)
        {
            switch (tokens[i].Kind)
            {
                case FatArrowToken when depth == 0:
                    return true;
                case OpenParenToken or OpenBracketToken or OpenBraceToken:
                    depth++;
                    break;
                case CloseParenToken or CloseBracketToken or CloseBraceToken when --depth < 0:
                    return false;
                case NewLineToken or EndOfFileToken:
                    return false;
            }
        }
        return false;
    }

    // Earlier Race: `x =>` and `(...) =>` started a lambda.
    bool AtOldLambda() =>
        AtName()
            ? Peek(1) == FatArrowToken
            : CurrentKind == OpenParenToken && ClosingBracket(index) is { } close && TokenAt(close + 1).Kind == FatArrowToken;
}
