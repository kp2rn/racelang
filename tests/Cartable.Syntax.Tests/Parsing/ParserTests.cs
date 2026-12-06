using System.Globalization;
using Cartable.Syntax.Green;
using Xunit;
using static Cartable.Syntax.Tests.DiagnosticText;

namespace Cartable.Syntax.Tests;

public sealed class ParserTests
{
    // Every test also checks that the tree gives back its source exactly, errors or not.
    static SyntaxTree Parse(string source)
    {
        var tree = SyntaxTree.Parse(source);
        Assert.Equal(source, tree.Root.ToFullString());
        return tree;
    }

    // A tree as (Kind children...), tokens as their text, without layout tokens and the "Expression" suffix.
    static string Show(GreenElement element) =>
        element switch
        {
            GreenToken token => token.Text,
            GreenNode node => node.Kind == SyntaxKind.List
                ? string.Join(" ", Children(node).Select(Show))
                : $"({node.Kind.ToString().Replace("Expression", "")} {string.Join(" ", Children(node).Select(Show))})",
            _ => "",
        };

    static IEnumerable<GreenElement> Children(GreenNode node) =>
        Enumerable
            .Range(0, node.SlotCount)
            .Select(node.GetSlot)
            .OfType<GreenElement>()
            .Where(child => child is not GreenToken { Text: "" });

    static string Expression(string source)
    {
        var tree = Parse($"private const X is {source}\n");
        Assert.Empty(tree.Diagnostics);
        return Show(Assert.IsType<ConstDeclarationSyntax>(Assert.Single(tree.Root.Declarations)).Value.Green);
    }

    static StatementSyntax Statement(string source)
    {
        var tree = Parse($"private fn f()\n    {source.Replace("\n", "\n    ")}\n");
        Assert.Empty(tree.Diagnostics);
        var function = Assert.IsType<FunctionDeclarationSyntax>(Assert.Single(tree.Root.Declarations));
        return Assert.Single(function.Body!.Statements);
    }

    [Theory]
    [InlineData("a + b * c", "(Binary (Name a) + (Binary (Name b) * (Name c)))")]
    [InlineData("a - b - c", "(Binary (Binary (Name a) - (Name b)) - (Name c))")]
    [InlineData("-x ** 2", "(Unary - (Binary (Name x) ** (Literal 2)))")]
    [InlineData("2 ** 3 ** 2", "(Binary (Literal 2) ** (Binary (Literal 3) ** (Literal 2)))")]
    [InlineData("a or b and not c", "(Binary (Name a) or (Binary (Name b) and (Unary not (Name c))))")]
    [InlineData("x & 1 != 0", "(Binary (Binary (Name x) & (Literal 1)) != (Literal 0))")]
    [InlineData("x else y + 1", "(Binary (Name x) else (Binary (Name y) + (Literal 1)))")]
    [InlineData("a >> 8 | b", "(Binary (Binary (Name a) >> (Literal 8)) | (Name b))")]
    [InlineData("x not in xs", "(Binary (Name x) not in (Name xs))")]
    [InlineData(
        "line is some value and ok",
        "(Binary (Is (Name line) is (WrappedPattern some (NamePattern value))) and (Name ok))"
    )]
    [InlineData("a * b as float", "(Binary (Name a) * (Cast (Name b) as (PredefinedType float)))")]
    [InlineData("-x as u8", "(Cast (Unary - (Name x)) as (PredefinedType u8))")]
    [InlineData("x ** 2 as int", "(Cast (Binary (Name x) ** (Literal 2)) as (PredefinedType int))")]
    [InlineData("x as int as text", "(Cast (Cast (Name x) as (PredefinedType int)) as (PredefinedType text))")]
    [InlineData("(a + b) as u8", "(Cast (Parenthesized ( (Binary (Name a) + (Name b)) )) as (PredefinedType u8))")]
    [InlineData("n as float / 2.0", "(Binary (Cast (Name n) as (PredefinedType float)) / (Literal 2.0))")]
    [InlineData("shape as Circle", "(Cast (Name shape) as (NamedType (Path Circle)))")]
    [InlineData("'a' as int", "(Cast (Literal 'a') as (PredefinedType int))")]
    [InlineData("s as u8[]", "(Cast (Name s) as (ArrayType (PredefinedType u8) [ ]))")]
    [InlineData("a or b xor c and d", "(Binary (Name a) or (Binary (Name b) xor (Binary (Name c) and (Name d))))")]
    [InlineData("a if c else b", "(Conditional (Name a) if (Name c) else (Name b))")]
    [InlineData(
        "a if c else b if d else e",
        "(Conditional (Name a) if (Name c) else (Conditional (Name b) if (Name d) else (Name e)))"
    )]
    [InlineData(
        "a if (c else d) else b",
        "(Conditional (Name a) if (Parenthesized ( (Binary (Name c) else (Name d)) )) else (Name b))"
    )]
    [InlineData("a else d if c else b", "(Conditional (Binary (Name a) else (Name d)) if (Name c) else (Name b))")]
    [InlineData("a if c else b else d", "(Conditional (Name a) if (Name c) else (Binary (Name b) else (Name d)))")]
    [InlineData(
        "lambda x => x if x > 0 else -x",
        "(Lambda lambda (Parameter x) => (Conditional (Name x) if (Binary (Name x) > (Literal 0)) else (Unary - (Name x))))"
    )]
    [InlineData(
        "try parse(s) else 0",
        "(Try try (Binary (Call (Name parse) (ArgumentList ( (Argument (Name s)) ))) else (Literal 0)))"
    )]
    [InlineData("lambda item => item.price", "(Lambda lambda (Parameter item) => (MemberAccess (Name item) . price))")]
    [InlineData("lambda a, b => a + b", "(Lambda lambda (Parameter a) , (Parameter b) => (Binary (Name a) + (Name b)))")]
    [InlineData(
        "xs |> map(f) |> sum()",
        "(Pipe (Pipe (Name xs) |> (Call (Name map) (ArgumentList ( (Argument (Name f)) )))) |> (Call (Name sum) (ArgumentList ( ))))"
    )]
    [InlineData("x |*> [f, g]", "(Pipe (Name x) |*> (List [ (Name f) , (Name g) ]))")]
    [InlineData("xs[1:]", "(Index (Name xs) [ (Slice (Literal 1) :) ])")]
    [InlineData("{\"a\": (1, 2)}", "(Map { (MapEntry (Text \" (TextPart a) \") : (Tuple ( (Literal 1) , (Literal 2) ))) })")]
    [InlineData("float.INFINITY", "(MemberAccess (Name float) . INFINITY)")]
    [InlineData("Point(x: 1.0)", "(Call (Name Point) (ArgumentList ( (Argument x : (Literal 1.0)) )))")]
    [InlineData("\"{price:>8.2} €\"", "(Text \" (Interpolation { (Name price) (FormatClause : >8.2) }) (TextPart  €) \")")]
    public void Expressions(string source, string tree) => Assert.Equal(tree, Expression(source));

    [Fact]
    public void Shift_assignment_joins_its_tokens()
    {
        var assignment = Assert.IsType<AssignmentStatementSyntax>(Statement("crc >>= 1"));
        Assert.Equal(SyntaxKind.GreaterThanGreaterThanEqualsToken, assignment.Operator.Kind);
        Assert.Equal(">>=", assignment.Operator.Text);
    }

    [Fact]
    public void A_match_can_be_the_value_of_a_statement()
    {
        var variable = Assert.IsType<VariableStatementSyntax>(
            Statement("label is match n\n    0 => \"zero\"\n    range(1, 10) | 42 => \"small\"\n    _ => \"big\"")
        );
        var match = Assert.IsType<MatchExpressionSyntax>(variable.Value);
        Assert.Null(variable.NewLine);
        Assert.Equal(3, match.Arms.Count);
        Assert.IsType<OrPatternSyntax>(match.Arms[1].Pattern);
    }

    // Comparisons chain in one direction, left-nested, and parentheses end a chain.
    [Theory]
    [InlineData("0 <= x < 10", "(Binary (Binary (Literal 0) <= (Name x)) < (Literal 10))")]
    [InlineData("a < b <= c < d", "(Binary (Binary (Binary (Name a) < (Name b)) <= (Name c)) < (Name d))")]
    [InlineData("a > b >= c", "(Binary (Binary (Name a) > (Name b)) >= (Name c))")]
    public void Comparisons_chain_in_one_direction(string source, string tree) => Assert.Equal(tree, Expression(source));

    // `copyof`, `cloneof` and `original` bind like a sign, so the pipe and `**` stay inside.
    [Theory]
    [InlineData("cloneof a + b", "(Binary (Unary cloneof (Name a)) + (Name b))")]
    [InlineData("copyof a * b", "(Binary (Unary copyof (Name a)) * (Name b))")]
    [InlineData("cloneof x as u8", "(Cast (Unary cloneof (Name x)) as (PredefinedType u8))")]
    [InlineData(
        "cloneof xs |> map(f)",
        "(Unary cloneof (Pipe (Name xs) |> (Call (Name map) (ArgumentList ( (Argument (Name f)) )))))"
    )]
    [InlineData("cloneof x ** 2", "(Unary cloneof (Binary (Name x) ** (Literal 2)))")]
    [InlineData("cloneof copyof x", "(Unary cloneof (Unary copyof (Name x)))")]
    [InlineData("-original x", "(Unary - (Unary original (Name x)))")]
    [InlineData("original (x)", "(Unary original (Parenthesized ( (Name x) )))")]
    [InlineData("cloneof (/re/)", "(Unary cloneof (Parenthesized ( (Literal /re/) )))")]
    [InlineData("original [0]", "(Unary original (List [ (Literal 0) ]))")]
    [InlineData("cloneof ~x", "(Unary cloneof (Unary ~ (Name x)))")]
    public void Copy_words_bind_like_a_sign(string source, string tree) => Assert.Equal(tree, Expression(source));

    // They go before any value: an argument, a named argument, a return, a field's value, an element, a lambda's body,
    // a loop's collection and a text hole.
    [Theory]
    [InlineData("private fn f()\n    fill(original grid)\n", "(Argument (Unary original (Name grid)))")]
    [InlineData("private fn f()\n    keep(items: cloneof items)\n", "(Argument items : (Unary cloneof (Name items)))")]
    [InlineData("private fn f()\n    return copyof p\n", "return (Unary copyof (Name p))")]
    [InlineData("private fn f()\n    y is [cloneof a, copyof b]\n", "[ (Unary cloneof (Name a)) , (Unary copyof (Name b)) ]")]
    [InlineData("private fn f()\n    y is {cloneof k: copyof v}\n", "(Unary cloneof (Name k)) : (Unary copyof (Name v))")]
    [InlineData("private fn f()\n    g(lambda x => cloneof x)\n", "=> (Unary cloneof (Name x))")]
    [InlineData("private fn f()\n    for x in cloneof xs\n        pass\n", "in (Unary cloneof (Name xs))")]
    [InlineData("private fn f()\n    t is \"{cloneof a}\"\n", "(Unary cloneof (Name a))")]
    [InlineData("private class C\n    private x: int is cloneof y\n", "(Unary cloneof (Name y))")]
    public void Copy_words_read_before_any_value(string source, string part)
    {
        var tree = Parse(source);
        Assert.Empty(tree.Diagnostics);
        Assert.Contains(part, Show(tree.Root.Green));
    }

    // A copy word before a value that cannot be copied is the one error of a sign there, never a keyword-as-name error
    // followed by the rest of the line. A word before `-`, `/` or `not in` is a name, read before the operator.
    [Theory]
    [InlineData("private fn f()\n    return @ try load()\n", "unexpected-token")]
    [InlineData("private fn f()\n    f(@ try load())\n", "unexpected-token")]
    [InlineData("private fn f()\n    f(@ lambda y => y)\n", "unexpected-token")]
    [InlineData("private fn f()\n    x is @ not done\n", "unexpected-token")]
    [InlineData("private fn f()\n    x is @ fail e\n", "unexpected-token")]
    [InlineData("private fn f()\n    x is @ match y\n", "unexpected-token")]
    [InlineData("private fn f()\n    x is @ not in xs\n", "invalid-name")]
    [InlineData("private fn f()\n    x is @ if a else b\n", "invalid-name")]
    [InlineData("private fn f()\n    x is @ - 1\n", "invalid-name")]
    [InlineData("private fn f()\n    x is count - @ - total\n", "invalid-name")]
    [InlineData("private fn f()\n    x is @ / 2\n", "invalid-name")]
    public void A_copy_word_without_a_value_gives_one_error(string source, string slug)
    {
        foreach (var word in (string[])["copyof", "cloneof", "original"])
        {
            var tree = Parse(source.Replace("@", word, StringComparison.Ordinal) + "private const Y is 2\n");
            Assert.Equal(slug, Assert.Single(tree.Diagnostics).Slug);
            Assert.Contains(tree.Root.Declarations, declaration => declaration is ConstDeclarationSyntax { Name.Text: "Y" });
        }
    }

    // `else return`, `else break` and `else continue` leave the function or the loop when there is no value.
    [Theory]
    [InlineData("x else return", "(Binary (Name x) else (Jump return))")]
    [InlineData("x else return 0", "(Binary (Name x) else (Jump return (Literal 0)))")]
    [InlineData("x else break", "(Binary (Name x) else (Jump break))")]
    [InlineData("x else continue", "(Binary (Name x) else (Jump continue))")]
    [InlineData(
        "f(x else return, 1)",
        "(Call (Name f) (ArgumentList ( (Argument (Binary (Name x) else (Jump return))) , (Argument (Literal 1)) )))"
    )]
    [InlineData("x else y else return 1", "(Binary (Name x) else (Binary (Name y) else (Jump return (Literal 1))))")]
    [InlineData("{1: x else return}", "(Map { (MapEntry (Literal 1) : (Binary (Name x) else (Jump return))) })")]
    public void A_fallback_can_leave(string source, string tree) => Assert.Equal(tree, Expression(source));

    // Anywhere but after a fallback `else`, these words are still errors: one for one mistake, never an exception.
    [Theory]
    [InlineData("x is return 5")]
    [InlineData("a is b if c else return")]
    [InlineData("a if c else return")]
    [InlineData("f(return)")]
    [InlineData("x else break 1")]
    public void A_jump_outside_a_fallback_is_one_error(string source)
    {
        var tree = Parse($"private fn f()\n    y is {source}\n");
        Assert.Single(tree.Diagnostics);
    }

    // A typed pattern `name: Type` is read where a pattern is tested, at any depth; inside `Type(...)`,
    // `name: pattern` is a field matched by name.
    [Theory]
    [InlineData("x is d: Dog", "(Is (Name x) is (TypedPattern d : (NamedType (Path Dog))))")]
    [InlineData("x is some d: Dog", "(Is (Name x) is (WrappedPattern some (TypedPattern d : (NamedType (Path Dog)))))")]
    [InlineData(
        "x is (d: Dog, 0)",
        "(Is (Name x) is (TuplePattern ( (TypedPattern d : (NamedType (Path Dog))) , (LiteralPattern (Literal 0)) )))"
    )]
    public void A_typed_pattern_is_read_where_a_pattern_is_tested(string source, string tree) =>
        Assert.Equal(tree, Expression(source));

    [Theory]
    [InlineData("Order(status: Paid, total: t)", 2)]
    [InlineData("Box(item: d: Dog)", 1)]
    [InlineData("Point(x, 0.0)", 2)]
    public void Fields_of_a_variant_pattern_are_field_patterns(string pattern, int count)
    {
        var tree = Parse($"private fn f()\n    match s\n        {pattern} => pass\n");
        Assert.Empty(tree.Diagnostics);
        var match = Assert.IsType<MatchExpressionSyntax>(
            Assert
                .IsType<ExpressionStatementSyntax>(
                    Assert.Single(((FunctionDeclarationSyntax)tree.Root.Declarations[0]).Body!.Statements)
                )
                .Expression
        );
        var variant = Assert.IsType<VariantPatternSyntax>(Assert.Single(match.Arms).Pattern);
        Assert.Equal(count, variant.Elements.Count);
        Assert.All(variant.Elements, element => Assert.IsType<FieldPatternSyntax>(element));
    }

    // `ok` without a pattern, `ok _`, `ok Variant(..)` and `err e` are valid where a pattern is tested; a variable or
    // a loop that is called `ok` or `err` still declares a name; a `:` after a pattern keeps its meaning in a map key,
    // a slice bound and a text hole, unless parentheses open a new level.
    [Theory]
    [InlineData("match r\n        ok => pass\n        err e => pass")]
    [InlineData("match r\n        ok _ => pass\n        err e: OutOfStock => pass")]
    [InlineData("match r\n        ok Paid(amount) => pass\n        c: Circle if c.r > 0 => pass")]
    [InlineData("ok is 3\n    err is 4\n    for ok in xs\n        pass\n    for err in xs\n        pass")]
    [InlineData("if animal is d: Dog\n        pass")]
    [InlineData("y is {x is d: 1}\n    z is xs[a is b:3]\n    t is \"{x is d:.2}\"")]
    [InlineData("y is {(x is d: Dog): 1}")]
    [InlineData("z is xs[(x is d: Dog):3]\n    w is xs[1:a is b]\n    t is \"{(x is d: Dog):.2}\"")]
    public void These_patterns_read_without_error(string body) =>
        Assert.Empty(Parse($"private fn f()\n    {body}\n").Diagnostics);

    // An `err` arm names the error: one error, whole tree.
    [Theory]
    [InlineData("err =>")]
    [InlineData("err _ =>")]
    [InlineData("err if cond =>")]
    [InlineData("err: OutOfStock =>")]
    [InlineData("err _: OutOfStock =>")]
    [InlineData("err err =>")]
    [InlineData("some err =>")]
    public void An_err_pattern_without_a_name_is_one_error(string arm)
    {
        var tree = Parse($"private fn f()\n    match r\n        {arm} pass\n");
        Assert.Equal(["invalid-pattern"], tree.Diagnostics.Select(diagnostic => diagnostic.Slug));
    }

    // The Python habit stays one error, and a typed pattern is not read where a pattern declares names.
    [Theory]
    [InlineData("if animal is d:\n        pass", "invalid-block")]
    [InlineData("for x: int in xs\n        pass", "unexpected-token")]
    [InlineData("if r is err: OutOfStock\n        pass", "invalid-pattern")]
    [InlineData("if r is err _ // note\n        pass", "invalid-pattern")]
    [InlineData("if a is d: pass", "invalid-block")]
    [InlineData("while a is d: break", "invalid-block")]
    public void A_colon_after_a_pattern_keeps_its_meaning_where_it_is_no_type(string body, string slug)
    {
        var tree = Parse($"private fn f()\n    {body}\n");
        Assert.Equal([slug], tree.Diagnostics.Select(diagnostic => diagnostic.Slug));
    }

    [Fact]
    public void Parentheses_end_a_chain() =>
        Assert.Equal("(Binary (Parenthesized ( (Binary (Name a) < (Name b)) )) < (Name c))", Expression("(a < b) < c"));

    // Only `<` with `<=`, and `>` with `>=`, chain: any other second comparison is one error, however long the chain,
    // and `in` is never read over the comparison, as Python would read `a < b and b in xs`.
    [Theory]
    [InlineData("low < x > high", "write `low < x and x > high`")]
    [InlineData("a == b == c", "write `a == b and b == c`")]
    [InlineData("a != b == c", "write `a != b and b == c`")]
    [InlineData("a < b in xs", "write `a < b and b in xs`")]
    [InlineData("a < b not in xs", "write `a < b and b not in xs`")]
    [InlineData("a in xs < b", "write `a in xs and xs < b`")]
    [InlineData("a < b > c < d", "write `a < b and b > c`")]
    [InlineData("a < b > c // why", "write `a < b and b > c`")]
    [InlineData("a < b <= c > d", "write `a < b <= c and c > d`")]
    public void Only_ordering_operators_chain(string source, string fix)
    {
        var tree = Parse($"private const X is {source}\n");
        var diagnostic = Assert.Single(tree.Diagnostics);
        Assert.Equal("invalid-operator", diagnostic.Slug);
        Assert.Contains(fix, Said(diagnostic));
    }

    // Spec 6.1: a name or a tuple of names followed by `is` declares a variable; `=` assigns; inside an expression,
    // `is` tests a pattern.
    [Theory]
    [InlineData("rate is 0.035", SyntaxKind.VariableStatement)]
    [InlineData("mut total: float is 0.0", SyntaxKind.VariableStatement)]
    [InlineData("(low, high) is bounds", SyntaxKind.VariableStatement)]
    [InlineData("mut (a, b): (int, int) is (0, 1)", SyntaxKind.VariableStatement)]
    [InlineData("shared tags: text[] is []", SyntaxKind.VariableStatement)]
    [InlineData("atomic count is 0", SyntaxKind.VariableStatement)]
    [InlineData("found is line is some value", SyntaxKind.VariableStatement)]
    [InlineData("total = 0", SyntaxKind.AssignmentStatement)]
    [InlineData("(a, b) = (b, a)", SyntaxKind.AssignmentStatement)]
    [InlineData("print(line is some value)", SyntaxKind.ExpressionStatement)]
    public void Variables_are_declared_with_is(string source, SyntaxKind kind) => Assert.Equal(kind, Statement(source).Kind);

    [Fact]
    public void A_variable_reads_into_its_parts()
    {
        var variable = Assert.IsType<VariableStatementSyntax>(Statement("mut (a, b): (int, int) is (0, 1)"));
        Assert.Equal("mut", variable.Modifier?.Text);
        Assert.Equal(2, Assert.IsType<TuplePatternSyntax>(variable.Binding).Elements.Count);
        Assert.IsType<TupleTypeSyntax>(variable.Type!.Type);
        Assert.IsType<TupleExpressionSyntax>(variable.Value);
    }

    // Each habit gives one error, which shows the declaration to write.
    [Theory]
    [InlineData("total: float = 0.0", "invalid-declaration", "write `total: float is 0.0`")]
    [InlineData("mut total = 0", "invalid-declaration", "write `mut total is 0`")]
    [InlineData("let mut count = 0", "invalid-declaration", "write `mut count is 0`")]
    [InlineData("var step = 2", "invalid-declaration", "write `step is 2`, or `mut step is 2`")]
    [InlineData("def greet(name):\n    pass", "invalid-function", "write `fn greet(...)`, with a type for each parameter")]
    [InlineData("ratio is float(done) / 2.0", "invalid-call", "write `done as float`")]
    [InlineData("low is u8(crc & 0xFF)", "invalid-call", "write `(crc & 0xFF) as u8`")]
    [InlineData("ratio is float(\n    done,\n)", "invalid-call", "write `done as float`")]
    public void Declaration_habits_of_other_languages(string source, string code, string fix)
    {
        var text = $"private fn f()\n    {source.Replace("\n", "\n    ")}\n";
        var diagnostic = Assert.Single(Parse(text).Diagnostics);
        Assert.Equal(code, diagnostic.Slug);
        Assert.Contains(fix, DiagnosticFormatter.Format(diagnostic, text, "main.race", CultureInfo.GetCultureInfo("en")));
    }

    // A habit of another language gets the Race to write, or the rule alone when nothing in Race stands for it: never
    // code Race refuses, such as `use python` for a JavaScript module or `private set` in an interface.
    [Theory]
    [InlineData("import { readFileSync } from \"fs\"\n", "invalid-import", "a Python package comes with `use python`")]
    [InlineData("import numpy as np\n", "invalid-import", "write `use python numpy as np`")]
    [InlineData(
        "from collections import Counter, deque\n",
        "invalid-import",
        "write `use python collections.{Counter, deque}`"
    )]
    [InlineData("using System;\n", "invalid-import", "a Python package comes with `use python`")]
    [InlineData("export function f()\n    pass\n", "invalid-declaration", "write `public` in place of `export`")]
    [InlineData("pub fn f()\n    pass\n", "invalid-declaration", "write `public` in place of `pub`")]
    [InlineData("impl Point {\n}\n", "invalid-declaration", "write `extend Point`")]
    [InlineData("impl Display for Point\n    pass\n", "invalid-declaration", "write `extend Point implements Display`")]
    [InlineData("function f(x)\n    pass\n", "invalid-function", "write `fn f(...)`")]
    [InlineData("#[derive(Debug)]\n", "unexpected-character", "Race has no attributes")]
    [InlineData("public class Pet\n    public fn bump(self)\n        pass\n", "invalid-function", "remove `self`")]
    [InlineData("public class Box<T>(Base<T>)\n    pass\n", "invalid-inheritance", "write `class Box<T> extends Base<T>`")]
    [InlineData("public class A(base)\n    pass\n", "invalid-inheritance", "write `class A extends ...`")]
    [InlineData("public class A\n    print(1)\n", "code-outside-function", "move it into a method of this type")]
    [InlineData("public class A\n    public lambda: int\n", "invalid-name", "`lambda` is a keyword of Race")]
    [InlineData("private fn f()\n    x.lambda(1)\n", "invalid-name", "`lambda` is a keyword of Race")]
    [InlineData("private fn f()\n    n is int(\"4\")\n", "invalid-call", "write `int.parse(\"4\")`")]
    [InlineData("private fn f()\n    xs is List<int>()\n", "invalid-call", "Race writes type arguments in a type")]
    [InlineData("private fn f()\n    print(7 // 2)\n    y is 2\n", "unclosed-bracket", "`//` starts a comment")]
    [InlineData("private fn f()\n    print(map(lambda (a, b) => a + b))\n", "invalid-lambda", "write `lambda a, b => a + b`")]
    [InlineData("private fn f()\n    print(map(lambda => 1))\n", "invalid-lambda", "this lambda has no parameter")]
    [InlineData("private fn f()\n    print(map(lambda x, => x))\n", "invalid-lambda", "remove the `,`")]
    [InlineData("private fn f()\n    print(map(lambda x is 1 => x))\n", "invalid-lambda", "remove `is 1`")]
    [InlineData(
        "public interface Named\n    name: text\n        set(value)\n            pass\n",
        "invalid-member",
        "add a `get` block"
    )]
    public void A_habit_gets_the_Race_to_write(string source, string slug, string message)
    {
        var diagnostic = Assert.Single(Parse(source).Diagnostics);
        Assert.Equal(slug, diagnostic.Slug);
        Assert.Contains(message, Said(diagnostic));
        Assert.DoesNotContain("private set", Said(diagnostic));
        Assert.DoesNotContain("use python {", Said(diagnostic));
    }

    // The habits of a first hour in Race: one error each, which names the Race to write.
    [Theory]
    [InlineData(
        "public class Inventory\n{\n    public count: int is 0\n}\n",
        "invalid-block",
        "Race marks blocks by indentation"
    )]
    [InlineData("fn main()\n    pass\n\nmain()\n", "code-outside-function", "Race calls `main()` itself")]
    [InlineData(
        "fn main()\n    pass\n\nif __name__ == \"__main__\":\n    main()\n",
        "code-outside-function",
        "and the block under it"
    )]
    [InlineData("void f()\n    pass\n", "invalid-function", "write `fn f()`")]
    [InlineData("string name(n: int)\n    return \"a\"\n", "invalid-function", "write `fn name(...): text`")]
    [InlineData(
        "public class P\n    public static void Main(args: text[])\n        pass\n",
        "invalid-function",
        "write `public static fn Main(...)`"
    )]
    // At the top of a file, `Main` is the entry point, and `static` belongs to members only.
    [InlineData("public static void Main(args: text[])\n{\n    print(1)\n}\n", "invalid-function", "write `public fn main()`")]
    [InlineData("use std::collections::HashMap\n", "invalid-import", "write `use std.collections.HashMap`")]
    [InlineData("private fn f()\n    int count = 0\n", "invalid-declaration", "write `count: int is 0`")]
    [InlineData("private fn f()\n    string s = \"a\"\n", "invalid-declaration", "write `s: text is \"a\"`")]
    [InlineData("private fn f()\n    auto y = 3\n", "invalid-declaration", "write `y is 3`")]
    [InlineData(
        "private fn f(n: int)\n    for (int i = 0; i < n; i++)\n        print(i)\n",
        "invalid-loop",
        "write `for i in range(0, n)`"
    )]
    // The help keeps what the loop does: its step, and a loop that counts down or by an unknown step gets no `range`.
    [InlineData(
        "private fn f(n: int)\n    for (int i = 0; i < n; i += 2)\n        print(i)\n",
        "invalid-loop",
        "write `for i in range(0, n, 2)`"
    )]
    [InlineData("private fn f()\n    for (int i = 10; i > 0; i--)\n        print(i)\n", "invalid-loop", "write `for i in ...`")]
    [InlineData(
        "private fn f(items: int[])\n    for (const item of items.filter(x => x > 0))\n        print(item)\n",
        "invalid-loop",
        "write `for item in ...`"
    )]
    [InlineData(
        "private fn f(xs: int[])\n    for (const x of xs) {\n        print(x)\n    }\n",
        "invalid-loop",
        "write `for x in xs`"
    )]
    [InlineData(
        "private fn f(xs: int[])\n    foreach (var x in xs)\n        print(x)\n",
        "invalid-loop",
        "write `for x in xs`"
    )]
    [InlineData("private fn f(n: int)\n    print(n === 1)\n", "invalid-operator", "Race writes `==`, not `===`")]
    [InlineData("private fn f(n: int)\n    print(n !== 1)\n", "invalid-operator", "Race writes `!=`, not `!==`")]
    [InlineData("private fn f(n: int?)\n    print(n ?? 0)\n", "invalid-operator", "Race writes `else`, not `??`")]
    [InlineData("private fn f(n: int)\n    print($\"n is {n}\")\n", "invalid-text", "Race needs no `$` before a text")]
    [InlineData("private fn f(n: int)\n    print(`n is ${n}`)\n", "invalid-text", "not backticks")]
    [InlineData("private fn f()\n    p is new Point(1, 2)\n", "invalid-call", "remove `new`")]
    [InlineData("private fn f()\n    for i in 0..10\n        print(i)\n", "invalid-operator", "write `range(0, 10)`")]
    [InlineData("private fn f(n: int)\n    if n > 0: print(n)\n", "invalid-block", "move `print(n)` to the next line")]
    [InlineData(
        "private fn f(): int\n    \"\"\"Return one.\"\"\"\n    return 1\n",
        "invalid-text",
        "write `/// Return one.` above"
    )]
    public void A_habit_of_the_first_hour_is_one_error(string source, string slug, string message)
    {
        var diagnostic = Assert.Single(Parse(source).Diagnostics);
        Assert.Equal(slug, diagnostic.Slug);
        Assert.Contains(message, Said(diagnostic));
    }

    // Race that looks like a habit stays Race: each habit keys on what Race never accepts, so a call of a function
    // named `foreach` or `new`, a tuple after `for`, a range, `==`, a text in a hole, and a name that is a word of
    // another language are read as they are. A statement is read in a function, a member in a type, a declaration as
    // the file.
    [Theory]
    [InlineData("for (index, line) in pairs\n    print(index)")]
    [InlineData("namespace is {\n    \"a\": 1,\n}\nnamespace.merge({\n    \"b\": 2,\n})")]
    [InlineData("constructor is \"c\"\nfunction is 1\ndef is 2\nprint(constructor, function + def)")]
    [InlineData("let is 3\nvar is 4\nusing is 5\nimport is 6\nprint(let + var, using + import)")]
    [InlineData("final is 7\nnew is 8\nauto is 9\ndynamic is 10\nprint(final + new + auto + dynamic)")]
    [InlineData("print(def(1), let[0], var.x, import.y, new + 1)")]
    [InlineData("string is \"s\"\nstr is \"t\"\nnumber is 1\nMain is 1\nPASS_MARK is 10\nprint(string, str, number)")]
    [InlineData("for (let, var) in [(1, 2)]\n    print(let)")]
    [InlineData("for (string) in [(\"a\")]\n    print(string)")]
    [InlineData("for (of, x) in [(1, 2)]\n    print(of)")]
    [InlineData("namespace: Map<text, int> is {\n    \"app\": 1,\n    \"web\": 2,\n}", "type")]
    [InlineData("constructor: text is \"c\"\nfunction: int is 1\ndef: int is 2\nlet: int is 3\nvar: int is 4", "type")]
    [InlineData("using: int is 5\nimport: text is \"i\"\nfinal: int is 6\nnew: int is 7\nMain: int is 0", "type")]
    [InlineData("public fn get(namespace: text, Value: int, string: text, long: int): int\n    return Value + long", "type")]
    [InlineData("fn new(): int\n    return 1\n\nfn import(using: int, final: int, def: text): int\n    return using", "type")]
    [InlineData("private enum Color\n    Red\n    Green(level: int)\n    Blue", "file")]
    [InlineData("private fn foreach(x: bool)\n    pass\n\nprivate fn constructor(function: int): int\n    return 1", "file")]
    [InlineData("private fn def(let: int, var: int): int\n    return let + var", "file")]
    [InlineData("private const namespace is 1\nprivate const final is 2", "file")]
    [InlineData("for (index) in pairs\n    print(index)")]
    [InlineData("for i in range(0, 10)\n    print(i)")]
    [InlineData("foreach([1, 2], print)")]
    [InlineData("foreach(a in [1], print)")]
    [InlineData("g(lambda x =>\n    foreach([x], print)\n)")]
    [InlineData("y is foreach(pairs, print)")]
    [InlineData("new(1)")]
    [InlineData("p is new")]
    [InlineData("main()")]
    [InlineData("print(a == b and c != d)")]
    [InlineData("x is a else 0")]
    [InlineData("count: int is 0")]
    [InlineData("print(\"n is {n}\")")]
    [InlineData("p is Point(1, 2)")]
    [InlineData("x is a < b")]
    [InlineData("xs is [1, 2][0:1]")]
    public void Race_that_looks_like_a_habit_stays_Race(string source, string place = "function") =>
        Assert.Empty(
            Parse(
                place switch
                {
                    "file" => source + "\n",
                    "type" => $"private class C\n    {source.Replace("\n", "\n    ")}\n",
                    _ =>
                        $"private fn f(pairs: (int, text)[], a: int, b: int, c: int, d: int, n: int)\n    {source.Replace("\n", "\n    ")}\n",
                }
            ).Diagnostics
        );

    // `=` in place of `is` breaks the rule of declarations wherever a name gets its value, and the help quotes the
    // user's code only when it reads as Race: a help never shows code Race refuses.
    [Theory]
    [InlineData("private const LIMIT = 10\n", "write `private const LIMIT is 10`")]
    [InlineData("private type Id = int\n", "write `private type Id is int`")]
    [InlineData("public class A\n    public x: int = 0\n", "write `public x: int is 0`")]
    [InlineData("private fn f(port: int = 80)\n    pass\n", "write `port: int is 80`")]
    [InlineData("private fn f()\n    x: int = if a then b\n", "write `x: int is ...`")]
    [InlineData("private fn f()\n    mut x = 1 +\n", "write `mut x is ...`")]
    [InlineData("private fn f()\n    x: int = foo(\n", "write `x: int is ...`")]
    [InlineData("private fn f()\n    x: int = int(\"4\")\n", "write `x: int is ...`")]
    [InlineData("private fn f()\n    let base = 3\n", "write `... is 3`")]
    // A comment inside the value would swallow the rest of a help pasted on one line.
    [InlineData("private fn f()\n    x: int = (a + // the first part\n        b)\n", "write `x: int is ...`")]
    public void An_equals_sign_in_a_declaration_gets_a_help_Race_accepts(string source, string help)
    {
        var diagnostic = Parse(source).Diagnostics[0];
        Assert.Equal("invalid-declaration", diagnostic.Slug);
        Assert.Contains(help, Said(diagnostic));
    }

    // The top of a file holds constants, type aliases, functions, types and extensions: a variable, a constructor or a
    // word that only a member takes is one error, and the rest of the file is read.
    [Theory]
    [InlineData("LIMIT: int is 10\n", "invalid-declaration", "write `const LIMIT: int is 10`")]
    [InlineData("readonly x: int = 1\n", "invalid-declaration", "write `const x: int is 1`")]
    [InlineData("count: int\n    get\n        return 1\n", "invalid-declaration", "write `const count: int is ...`")]
    [InlineData("init(x: int)\n    pass\n", "invalid-member", "this `init` is outside any type")]
    [InlineData("static init\n    pass\n", "invalid-member", "this `init` is outside any type")]
    [InlineData("static fn helper()\n    pass\n", "invalid-member", "remove `static`")]
    [InlineData("public override fn f()\n    pass\n", "invalid-member", "remove `override`")]
    public void The_top_of_a_file_holds_no_member(string source, string slug, string message)
    {
        var tree = Parse(source + "private const Y is 2\n");
        var diagnostic = Assert.Single(tree.Diagnostics);
        Assert.Equal(slug, diagnostic.Slug);
        Assert.Contains(message, Said(diagnostic));
        Assert.Contains("(ConstDeclaration", Show(tree.Root.Green));
    }

    // `static`, `abstract`, `sealed` and `partial` start a class too.
    [Theory]
    [InlineData("static class Tools\n    pass\n")]
    [InlineData("public sealed partial class A\n    pass\n")]
    [InlineData("abstract class B\n    pass\n")]
    public void A_class_takes_its_words_at_the_top_of_a_file(string source) => Assert.Empty(Parse(source).Diagnostics);

    // A value quoted over several lines shows on one: a line break and the spaces after it are one space.
    [Theory]
    [InlineData("ratio is float(\n    a +\n    b\n)", "write `(a + b) as float`")]
    [InlineData("ok is (low <\n    x > high)", "write `low < x and x > high`")]
    public void A_value_quoted_over_several_lines_shows_on_one(string source, string message)
    {
        var diagnostic = Assert.Single(Parse($"private fn f()\n    {source.Replace("\n", "\n    ")}\n").Diagnostics);
        Assert.Contains(message, Said(diagnostic));
    }

    // `throw` and `raise` are read as `fail`, which the one error shows.
    [Theory]
    [InlineData("throw NotFound(sku)", "`fail NotFound(sku)`")]
    [InlineData("throw NotFound(sku) // why", "`fail NotFound(sku)`")]
    [InlineData("throw new NotFound(sku)", "`fail NotFound(sku)`")]
    [InlineData("throw error", "`fail error`")]
    [InlineData("throw self.error", "`fail self.error`")]
    [InlineData("throw \"no file\"", "`fail \"no file\"`")]
    [InlineData("raise NotFound(sku)", "`fail NotFound(sku)`")]
    [InlineData("raise NotFound(sku) from e", "`fail NotFound(sku)`")]
    [InlineData("x is (find(sku) else raise NotFound(sku) from e)", "`fail NotFound(sku)`")]
    [InlineData("take(find(sku) else raise NotFound(sku) from cause(e), 1)", "`fail NotFound(sku)`")]
    [InlineData("raise NotFound(\n    sku,\n)", "`fail ...`")]
    [InlineData("x is find(sku) else throw NotFound(sku)", "`fail NotFound(sku)`")]
    [InlineData("x is find(sku) else raise NotFound(sku)", "`fail NotFound(sku)`")]
    [InlineData("take(sku, find(sku) else throw NotFound(sku))", "`fail NotFound(sku)`")]
    [InlineData("match x\n    0 => throw NotFound(sku)\n    _ => pass", "`fail NotFound(sku)`")]
    public void Throw_and_raise_are_read_as_fail(string source, string fix)
    {
        var tree = Parse($"private fn f()\n    {source.Replace("\n", "\n    ")}\n    after is 1\n");
        var diagnostic = Assert.Single(tree.Diagnostics);
        Assert.Equal("invalid-error-handling", diagnostic.Slug);
        Assert.Contains(fix, Said(diagnostic));
        var statements = Assert.IsType<FunctionDeclarationSyntax>(Assert.Single(tree.Root.Declarations)).Body!.Statements;
        Assert.Contains("(Fail ", Show(statements[0].Green));
        Assert.Equal(SyntaxKind.VariableStatement, statements[^1].Kind);
    }

    // A `try` block, with what follows it, gives one error; the statement after it is read.
    [Theory]
    [InlineData("try {\n    take()\n} catch (NotFound e) {\n    print(e)\n} finally {\n    close()\n}")]
    [InlineData("try {\n    take()\n}\ncatch {\n    retry()\n}")]
    [InlineData("try { take() } catch (e) { retry() }")]
    [InlineData("try\n{\n    take()\n}\ncatch (NotFound e) when (e.left == 0)\n{\n    retry()\n}\nfinally\n{\n    close()\n}")]
    [InlineData("try:\n    take()\nexcept NotFound as e:\n    print(e)")]
    [InlineData("try:\n    take()\nexcept:\n    raise\nelse:\n    print(1)\nfinally:\n    close()")]
    [InlineData("try:\n    try:\n        take()\n    except* (A, B):\n        pass\nexcept A: pass")]
    [InlineData("try\n    take()\ncatch e\n    print(e)")]
    [InlineData("try: take()")]
    [InlineData("try {\n    take()\n} catch (E e)")]
    [InlineData("try {\n    xs |> each(lambda x =>\n        print(x)\n    )\n} catch (E e) {\n    print(e)\n}")]
    [InlineData(
        "try\n{\n    xs |> each(lambda x =>\n        print(x)\n    )\n}\ncatch (E e)\n{\n    xs |> each(lambda x =>\n        print(x)\n    )\n}"
    )]
    public void A_try_block_is_one_error(string source)
    {
        var tree = Parse($"private fn f()\n    {source.Replace("\n", "\n    ")}\n    after is 1\n");
        Assert.Equal("invalid-error-handling", Assert.Single(tree.Diagnostics).Slug);
        var statements = Assert.IsType<FunctionDeclarationSyntax>(Assert.Single(tree.Root.Declarations)).Body!.Statements;
        Assert.Equal(
            [SyntaxKind.IncompleteStatement, SyntaxKind.VariableStatement],
            statements.Select(statement => statement.Kind)
        );
    }

    // The words of exceptions are names everywhere else.
    [Theory]
    [InlineData("throw is 3")]
    [InlineData("raise: int is 3")]
    [InlineData("catch += 1")]
    [InlineData("raise(amount)")]
    [InlineData("throw -1")]
    [InlineData("except.length = finally[0]")]
    [InlineData("x is salary else raise")]
    [InlineData("x is salary else throw(amount)")]
    [InlineData("catch(throw, raise)")]
    [InlineData("try catch(ball)")]
    [InlineData("try take()\nfinally(1)\ncatch is 3")]
    [InlineData("try {\"a\": f()}\ncatch(ball)")]
    [InlineData("try {\n    \"a\": f(),\n}\ncatch(\n    ball,\n)")]
    [InlineData("try {\"a\": f()}\nfinally(1)")]
    [InlineData("try {\"a\": f()}\ncatch: int is 3")]
    [InlineData("try {\"a\": f()}\nfinally: int is 3")]
    [InlineData("try {\"a\": f()} else {\"a\": 0}")]
    public void The_words_of_exceptions_stay_names(string source) =>
        Assert.Empty(Parse($"private fn f()\n    {source.Replace("\n", "\n    ")}\n").Diagnostics);

    // The result follows `:` and the parentheses are always written; each old form gives one error.
    [Theory]
    [InlineData("private fn total() -> int\n    return 3\n", "invalid-function")]
    [InlineData("private fn total() -> int ! E\n    return 3\n", "invalid-function")]
    [InlineData("private const F: fn(int) -> bool is 0\n", "invalid-function")]
    [InlineData("private fn main\n    pass\n", "invalid-function")]
    [InlineData("private fn main ! E\n    pass\n", "invalid-function")]
    [InlineData("private fn main():\n    pass\n", "invalid-block")]
    public void Old_function_forms_give_one_error_and_a_whole_tree(string source, string code)
    {
        var tree = Parse(source);
        Assert.Equal(code, Assert.Single(tree.Diagnostics).Slug);
        Assert.Equal(source, tree.Root.ToFullString());
    }

    [Fact]
    public void A_function_result_follows_a_colon()
    {
        var tree = Parse("public interface Tagged\n    fn tag(): text\n    fn on(f: fn(int, text): bool)\n");
        Assert.Empty(tree.Diagnostics);
        var members = ((TypeDeclarationSyntax)tree.Root.Declarations[0]).Body.Members;
        Assert.Equal(":", ((FunctionDeclarationSyntax)members[0]).ReturnType!.ColonToken.Text);
        Assert.Null(((FunctionDeclarationSyntax)members[1]).ReturnType);
    }

    // The parent after `extends`, then the interfaces after `implements`; the modifiers of types and
    // members; `extend`, a name but at the start of a member where a type follows.
    [Theory]
    [InlineData("public class Dog extends Animal\n    pass\n", "(ExtendsClause extends (NamedType (Path Animal)))")]
    [InlineData(
        "public interface Pet extends Named, Fed\n    age: int\n",
        "(ExtendsClause extends (NamedType (Path Named)) , (NamedType (Path Fed)))"
    )]
    [InlineData("public abstract class Shape\n    public abstract fn area(): float\n", "public abstract class Shape")]
    [InlineData("public class Dog\n    protected age: int\n", "(FieldDeclaration protected age")]
    [InlineData("public extend text\n    pass\n", "(ExtendDeclaration public extend (PredefinedType text)")]
    [InlineData("public extend int[]\n    pass\n", "extend (ArrayType (PredefinedType int) [ ])")]
    [InlineData("public extend (int, int)\n    pass\n", "extend (TupleType ( (PredefinedType int) ,")]
    [InlineData("private extend Map<text, int> implements Summed\n    pass\n", "(ImplementsClause implements")]
    [InlineData("private struct S\n    public extend: int\n", "(FieldDeclaration public extend")]
    [InlineData("public interface I\n    extend: int\n\n    fn extend()\n", "(FieldDeclaration extend")]
    [InlineData("private enum E\n    Extend(by: int)\n", "(EnumVariant Extend")]
    [InlineData("private fn f(extend: int)\n    extend.extend(extend)\n", "(Parameter extend")]
    [InlineData("private fn f()\n    extend is 3\n", "(VariableStatement (NamePattern extend) is")]
    [InlineData("private fn f()\n    abstract sealed class C\n        pass\n", "(TypeDeclaration abstract sealed class C")]
    [InlineData("private class C\n    private fn f()\n        base.f()\n", "(MemberAccess (Name base) . f)")]
    public void Inheritance_reads(string source, string part)
    {
        var tree = Parse(source);
        Assert.Empty(tree.Diagnostics);
        Assert.Contains(part, Show(tree.Root.Green));
    }

    // `init` starts a constructor only before `(` after modifiers or before a block, or as `static init`; elsewhere it
    // is a name.
    [Theory]
    [InlineData("public class D\n    public init(name: text) ! PetError\n        pass\n", "(InitDeclaration public init")]
    [InlineData("public class D\n    static init\n        pass\n", "(InitDeclaration static init")]
    [InlineData("public class D\n    public init: int\n", "(FieldDeclaration public init")]
    [InlineData("public class D\n    public fn f(init: int)\n        base.init(init)\n", "(Parameter init")]
    [InlineData("private fn f()\n    init is 3\n    g(init: 1)\n", "(VariableStatement (NamePattern init) is")]
    public void Init_reads(string source, string part)
    {
        var tree = Parse(source);
        Assert.Empty(tree.Diagnostics);
        Assert.Contains(part, Show(tree.Root.Green));
    }

    // Spec 4.2: a declaration without a visibility is private, an item, a member, a constructor or a field named `init`.
    [Theory]
    [InlineData("fn main()\n    pass\n", "(FunctionDeclaration fn main")]
    [InlineData("const LIMIT is 10\n", "(ConstDeclaration const LIMIT")]
    [InlineData("struct Point\n    x: float\n", "(FieldDeclaration x")]
    [InlineData("extend text\n    pass\n", "(ExtendDeclaration extend")]
    [InlineData("extend int[]\n    pass\n", "(ExtendDeclaration extend")]
    [InlineData("public class D\n    init(x: int)\n        pass\n", "(InitDeclaration init")]
    [InlineData("public class D\n    init: int\n", "(FieldDeclaration init")]
    [InlineData("public class D\n    readonly init: int\n", "(FieldDeclaration readonly init")]
    [InlineData("public class D\n    abstract fn area(): float\n", "(FunctionDeclaration abstract fn area")]
    public void A_declaration_without_visibility_reads(string source, string part)
    {
        var tree = Parse(source);
        Assert.Empty(tree.Diagnostics);
        Assert.Contains(part, Show(tree.Root.Green));
    }

    // `static init:` is one header colon, not a field.
    [Theory]
    [InlineData("public class D\n    static init:\n        pass\n", "invalid-block")]
    [InlineData("public class D\n    public static init:\n        pass\n", "invalid-block")]
    [InlineData("public class D\n    static init(size: int)\n        pass\n", "invalid-member")]
    public void A_mistaken_static_init_gives_one_error(string source, string slug)
    {
        var tree = Parse(source);
        Assert.Contains("InitDeclaration", Show(tree.Root.Green));
        Assert.Equal(slug, Assert.Single(tree.Diagnostics).Descriptor.Slug);
    }

    [Fact]
    public void A_bare_init_line_without_a_block_is_not_a_constructor()
    {
        var tree = Parse("public enum E\n    A\n    init(x: int)\n");
        Assert.DoesNotContain("InitDeclaration", Show(tree.Root.Green));
        Assert.Equal("code-outside-function", Assert.Single(tree.Diagnostics).Descriptor.Slug);
    }

    // One error, which names the type and its parent as the user wrote them; a colon alone is still the Python habit.
    [Theory]
    [InlineData("private class Dog(Animal)\n    pass\n", "invalid-inheritance", "write `class Dog extends Animal`")]
    [InlineData("private class Dog : zoo.Animal\n    pass\n", "invalid-inheritance", "`class Dog extends zoo.Animal`")]
    [InlineData("private interface Pet : Named, Fed\n    pass\n", "invalid-inheritance", "`interface Pet extends Named`")]
    [InlineData("private struct Point: Shape\n    pass\n", "invalid-inheritance", "`struct Point implements Shape`")]
    [InlineData("private record Point(Shape)\n    pass\n", "invalid-inheritance", "`record Point implements Shape`")]
    [InlineData("private enum Color : Shape\n    Red\n", "invalid-inheritance", "`enum Color implements Shape`")]
    [InlineData("private class Dog : Animal implements Pet\n    pass\n", "invalid-inheritance", "`class Dog extends Animal`")]
    [InlineData("private class Dog:\n    pass\n", "invalid-block", "")]
    [InlineData("private class Dog: pass\n", "invalid-block", "move `pass` to the next line")]
    [InlineData("private class Dog implements Pet extends Animal\n    pass\n", "invalid-inheritance", "")]
    [InlineData("private class Dog extends\n    pass\n", "unexpected-token", "")]
    [InlineData("private class extends Animal\n    pass\n", "unexpected-token", "")]
    [InlineData("private class implements Pet\n    pass\n", "unexpected-token", "")]
    [InlineData("extend(xs)\n", "code-outside-function", "")]
    [InlineData("public extend fn f()\n    pass\n", "unexpected-token", "found `extend`")]
    [InlineData("private fn f()\n    protected x: int\n", "unexpected-token", "")]
    [InlineData("private fn f()\n    readonly x is 3\n", "unexpected-token", "")]
    [InlineData("private fn f()\n    y is x is self.z\n", "invalid-pattern", "")]
    [InlineData("private fn f()\n    y is g(override x)\n", "unexpected-token", "")]
    [InlineData("extend is 3\n", "code-outside-function", "")]
    [InlineData("base.speak()\n", "code-outside-function", "")]
    [InlineData("private class C\n    public: virtual fn f()\n        pass\n", "unexpected-token", "")]
    [InlineData("private class C\n    private fn area(): float\n", "invalid-block", "")]
    [InlineData("private class C\n    private x: int is f(1\n    protected fn g()\n        pass\n", "unclosed-bracket", "")]
    public void Inheritance_mistakes_are_one_error(string source, string slug, string message)
    {
        var tree = Parse(source + "private const Y is 2\n");
        var diagnostic = Assert.Single(tree.Diagnostics);
        Assert.Equal(slug, diagnostic.Slug);
        Assert.Contains(message, Said(diagnostic));
        Assert.Contains(tree.Root.Declarations, declaration => declaration is ConstDeclarationSyntax { Name.Text: "Y" });
    }

    // Words that inheritance and copies made keywords. Every word goes where the lexer or the parser chooses by the word
    // itself: the start of a statement, a type, a field, a pattern, and before `/`. Every other place where a name goes
    // takes the next word in turn, as ExpectName reads the words alike there. `base` is also an expression and takes no
    // place of a value. Then older keywords at the start of a statement.
    public static TheoryData<string, string> KeywordNames()
    {
        string[] words =
        [
            "extends",
            "abstract",
            "virtual",
            "override",
            "sealed",
            "protected",
            "partial",
            "base",
            "copyof",
            "cloneof",
            "original",
        ];
        string[] choosing =
        [
            "private fn f()\n    @ is 3\n",
            "private fn f()\n    @: int is 3\n",
            "private fn f()\n    z is [x is some @]\n",
            "private fn f()\n    x: u8[@] is y\n",
            "public extend @\n    pass\n",
            "public interface I\n    @: int\n",
        ];
        string[] choosingValues = ["private fn f()\n    @ = 3\n", "private fn f()\n    ratio is @ / total\n"];
        string[] places =
        [
            "private fn f()\n    mut @ is 3\n",
            "private fn f()\n    (@, b) is 3\n",
            "private fn f()\n    for @ in xs\n        pass\n",
            "private fn f()\n    match x\n        @ => pass\n",
            "private fn f()\n    match x\n        some @ => pass\n",
            "private fn f()\n    match x\n        (@, b) if a => pass\n",
            "private fn f()\n    match x\n        @: Dog => pass\n",
            "private fn f()\n    match x\n        err @: Oops => pass\n",
            "private fn f()\n    match x\n        d: @ => pass\n",
            "private fn f()\n    match x\n        Point(@: b) => pass\n",
            "private fn f()\n    match x\n        Point(@: b, y: c) => pass\n",
            "private fn f()\n    match x\n        Box(item: @: Dog) => pass\n",
            "private fn f()\n    if x is some @ and y\n        pass\n",
            "private fn f()\n    while x is some @ or z\n        pass\n",
            "private fn f()\n    z is a if x is some @ else 0\n",
            "private fn f()\n    z is {x is some @: 1}\n",
            "private fn f()\n    z is \"{x is some @}\"\n",
            "private fn f()\n    x: @ is 3\n",
            "private fn f()\n    x: Map<text, @> is y\n",
            "private fn f()\n    x is y as @\n",
            "private fn f(x: @)\n    pass\n",
            "private fn f(x: @[], y: int): int\n    pass\n",
            "private fn f(): @ ! E\n    pass\n",
            "private struct S\n    public x: @\n",
            "private fn f()\n    xs.@(ys)\n",
            "private fn f()\n    y is xs |> @(ys)\n",
            "private fn f()\n    g( @: 3, b: 4)\n",
            "private fn f()\n    g(lambda @ => 3)\n",
            "private fn f()\n    x: std.@ is 3\n",
            "private fn f(@: int, b: int)\n    pass\n",
            "private fn @(b: int)\n    pass\n",
            "private class @\n    pass\n",
            "private class Box<@>\n    pass\n",
            "private struct S\n    public @: int\n    public b: int\n",
            "use std.@\n",
            "use std.@.fs\n",
            "use std.{@, fs}\n",
            "use python @\n",
            "use python pandas as @\n",
            "private const @ is 3\n",
            "private type @ is int\n",
        ];
        string[] values =
        [
            "private fn f()\n    print( @ , 1)\n",
            "private fn f()\n    x is @ + 1\n",
            "private fn f()\n    return @\n",
            "private fn f()\n    @.push(1)\n",
            "private fn f()\n    f(@, 1)\n",
            "private fn f()\n    x is @\n",
            "private fn f()\n    @.name\n",
            "private fn f()\n    x is (@ / 2) + y\n",
        ];
        var data = new TheoryData<string, string>();
        string[] valueWords = [.. words.Where(word => word != "base")];
        foreach (var (place, word) in choosing.SelectMany(place => words.Select(word => (place, word))))
            data.Add(place.Replace("@", word, StringComparison.Ordinal), word);
        foreach (var (place, word) in choosingValues.SelectMany(place => valueWords.Select(word => (place, word))))
            data.Add(place.Replace("@", word, StringComparison.Ordinal), word);
        foreach (var (place, word) in places.Select((place, i) => (place, words[i % words.Length])))
            data.Add(place.Replace("@", word, StringComparison.Ordinal), word);
        foreach (var (place, word) in values.Select((place, i) => (place, valueWords[i % valueWords.Length])))
            data.Add(place.Replace("@", word, StringComparison.Ordinal), word);
        foreach (var word in "class fn for match public static readonly shared mut use self int".Split(' '))
            data.Add($"private fn f()\n    {word} is 3\n", word);
        return data;
    }

    // One error, which says that the word is a keyword; the rest of the line is still read.
    [Theory]
    [MemberData(nameof(KeywordNames))]
    public void A_keyword_is_no_name(string source, string word)
    {
        var tree = Parse(source + "private const Y is 2\n");
        var diagnostic = Assert.Single(tree.Diagnostics);
        Assert.Equal("invalid-name", diagnostic.Slug);
        Assert.Equal($"`{word}` is a keyword of Race, not a name", diagnostic.GetMessage(CultureInfo.GetCultureInfo("en")));
        Assert.Contains(tree.Root.Declarations, declaration => declaration is ConstDeclarationSyntax { Name.Text: "Y" });
    }

    // The habit of another language is the error, whatever the name; the keyword waits for the next reading.
    [Theory]
    [InlineData("invalid-declaration", "private fn f()\n    let @ = 3\n")]
    [InlineData("invalid-declaration", "private fn f()\n    var @ = 3\n")]
    [InlineData("invalid-declaration", "private fn f()\n    let @: int = 3\n")]
    [InlineData("invalid-declaration", "private fn f()\n    let mut @ = 3\n")]
    [InlineData("invalid-function", "def @(x):\n    pass\n\n")]
    [InlineData("invalid-function", "private fn f()\n    def @(x):\n        pass\n")]
    [InlineData("invalid-import", "from models import @\n")]
    [InlineData("invalid-lambda", "private fn f()\n    g(lambda @: x.y)\n")]
    [InlineData("invalid-lambda", "private fn f()\n    g(@ => 3)\n")]
    public void A_habit_stays_one_error_with_a_keyword_for_a_name(string slug, string source)
    {
        foreach (
            var word in (string[])
                [
                    "extends",
                    "abstract",
                    "virtual",
                    "override",
                    "sealed",
                    "protected",
                    "partial",
                    "base",
                    "copyof",
                    "cloneof",
                    "original",
                ]
        )
        {
            var tree = Parse(source.Replace("@", word, StringComparison.Ordinal) + "private const Y is 2\n");
            Assert.Equal([slug], tree.Diagnostics.Select(diagnostic => diagnostic.Slug));
            Assert.Contains(tree.Root.Declarations, declaration => declaration is ConstDeclarationSyntax { Name.Text: "Y" });
        }
    }

    [Fact]
    public void A_lambda_takes_an_expression_or_inside_brackets_a_block()
    {
        var call = Assert.IsType<CallExpressionSyntax>(
            Assert
                .IsType<ExpressionStatementSyntax>(Statement("f(lambda a => a, lambda b =>\n    c is b\n    return c\n)"))
                .Expression
        );
        var (one, block) = (
            (LambdaExpressionSyntax)call.Arguments.Arguments[0].Value,
            (LambdaExpressionSyntax)call.Arguments.Arguments[1].Value
        );
        Assert.NotNull(one.Body);
        Assert.Null(one.Block);
        Assert.Null(block.Body);
        Assert.Equal(2, block.Block!.Statements.Count);
        // Outside brackets, a `=>` at the end of its line still waits for an expression; that error explains the
        // indented line below it.
        Assert.Equal(
            ["unexpected-token"],
            Parse("private fn f()\n    g is lambda x =>\n        return x\n").Diagnostics.Select(d => d.Slug)
        );
    }

    [Fact]
    public void Match_arms_take_a_statement_or_a_block()
    {
        var match = Assert.IsType<MatchExpressionSyntax>(
            Assert
                .IsType<ExpressionStatementSyntax>(
                    Statement("match command\n    Done(id) if id > 0 => total += 1\n    _\n        return")
                )
                .Expression
        );
        Assert.IsType<AssignmentStatementSyntax>(match.Arms[0].Body);
        Assert.NotNull(match.Arms[0].Guard);
        Assert.IsType<ReturnStatementSyntax>(Assert.Single(match.Arms[1].Block!.Statements));
    }

    [Fact]
    public void If_with_its_else_clauses()
    {
        var statement = Assert.IsType<IfStatementSyntax>(Statement("if a\n    pass\nelse if b\n    pass\nelse\n    pass"));
        Assert.Equal(2, statement.ElseClauses.Count);
        Assert.NotNull(statement.ElseClauses[0].Condition);
        Assert.Null(statement.ElseClauses[1].IfKeyword);
    }

    [Fact]
    public void Declarations()
    {
        var tree = Parse(
            """
            module Shop.Inventory

            use std.time.{now, Instant}
            use python pandas as pd

            /// A product.
            public record Product implements Display
                public name: text
                public price: decimal is 0
                public label: text is "{name}"

            public enum Stock
                Counted(left: int)
                Unknown

            public interface Shelf<T: Display + Clone>
                fn take(name: text): T ! StockError

            private fn main()
                pass

            """
        );
        Assert.Empty(tree.Diagnostics);
        Assert.Equal(
            [
                SyntaxKind.ModuleDeclaration,
                SyntaxKind.UseDeclaration,
                SyntaxKind.UseDeclaration,
                SyntaxKind.TypeDeclaration,
                SyntaxKind.TypeDeclaration,
                SyntaxKind.TypeDeclaration,
                SyntaxKind.FunctionDeclaration,
            ],
            tree.Root.Declarations.Select(declaration => declaration.Kind)
        );
        var product = (TypeDeclarationSyntax)tree.Root.Declarations[3];
        Assert.Equal(
            [SyntaxKind.FieldDeclaration, SyntaxKind.FieldDeclaration, SyntaxKind.FieldDeclaration],
            product.Body.Members.Select(member => member.Kind)
        );
        Assert.Equal("public", Assert.Single(product.Modifiers).Text);
        var take = (FunctionDeclarationSyntax)((TypeDeclarationSyntax)tree.Root.Declarations[5]).Body.Members[0];
        Assert.Null(take.Body);
        Assert.Equal("StockError", take.ErrorType!.Type.ToString().Trim());
    }

    [Fact]
    public void Types()
    {
        var tree = Parse("private const X: Map<text, (int, u8[256])?>[] ! fn(int): text is 0\n");
        Assert.Empty(tree.Diagnostics);
        var type = ((ConstDeclarationSyntax)tree.Root.Declarations[0]).Type!.Type;
        Assert.Equal(
            "(ResultType (ArrayType (NamedType (Path Map) (TypeArgumentList < (PredefinedType text) , "
                + "(OptionalType (TupleType ( (PredefinedType int) , (ArrayType (PredefinedType u8) [ (LiteralType 256) ]) )) ?) >)) [ ]) ! "
                + "(FunctionType fn ( (PredefinedType int) ) (ReturnClause : (PredefinedType text))))",
            Show(type.Green)
        );
    }

    // One error per line across the phases: the lexer explains a bad character, so the parser adds nothing on its line.
    [Fact]
    public void A_bad_character_gives_one_error()
    {
        var diagnostic = Assert.Single(SyntaxTree.Parse("private fn main()\n    $ x is 1\n").Diagnostics);
        Assert.Equal("unexpected-character", diagnostic.Slug);
    }

    // Three mistakes on one line give the first error; the next one shows once it is fixed.
    [Theory]
    [InlineData("ok is a && !b;", "&&")]
    [InlineData("ok is a and !b;", "!")]
    [InlineData("ok is a and not b;", ";")]
    public void A_line_gives_its_first_error(string line, string mistake)
    {
        var diagnostic = Assert.Single(SyntaxTree.Parse($"private fn main()\n    {line}\n").Diagnostics);
        Assert.Equal("private fn main()\n    ".Length + line.IndexOf(mistake, StringComparison.Ordinal), diagnostic.Span.Start);
    }

    // The line where a bracket left open is closed gives no other error: what the parser finds there follows from it.
    [Theory]
    [InlineData("+ 1")]
    [InlineData("else 2")]
    [InlineData(".sum()")]
    public void The_line_that_closes_a_bracket_gives_no_other_error(string line) =>
        Assert.Equal(
            ["unclosed-bracket"],
            Parse($"private fn f()\n    r is g(lambda x =>\n        return x\n    {line}\n").Diagnostics.Select(d => d.Slug)
        );

    // A constructor of another language, or a line that starts with a modifier and declares nothing: one error, which
    // gives the Race form when it is known, and the next member is still read.
    [Theory]
    [InlineData("public Dog(name: text)\n        self.name = name\n", "invalid-member", "`public init(name: text)`")]
    [InlineData("Dog(name: text)\n        let a = 1\n", "invalid-member", "`public init(name: text)`")]
    [InlineData("public Dog\n        pass\n", "invalid-member", "`public init(...)`")]
    [InlineData("public Dog(name: text) : base(name)\n        pass\n", "invalid-member", "`public init(...)`")]
    [InlineData("def __init__(self, name):\n        self.name = name\n", "invalid-member", "`public init(...)`")]
    [InlineData("def __init__(self, name: text):\n        self.name = name\n", "invalid-member", "`public init(name: text)`")]
    [InlineData("public def __init__(self):\n        pass\n", "invalid-member", "`public init()`")]
    [InlineData("def speak(self):\n        pass\n", "invalid-function", "`fn speak()`")]
    [InlineData("def area(self) -> float:\n        return 1.0\n", "invalid-function", "`fn area(): float`")]
    [InlineData("def scale(self, k: float, by) -> float:\n        pass\n", "invalid-function", "`fn scale(...)`")]
    [InlineData("constructor(title: text) {\n        pass\n    }\n", "invalid-member", "`public init(title: text)`")]
    [InlineData("init\n        pass\n", "invalid-member", "`public init(...)`")]
    [InlineData("public init\n        pass\n", "invalid-member", "`public init(...)`")]
    [InlineData("public override speak(): text\n        return name\n", "invalid-function", "write `fn` before `speak`")]
    [InlineData("public var y: int is 3\n", "invalid-declaration", "Race declares a field without `var`")]
    [InlineData("public get x: int\n        return 1\n", "unexpected-token", "found `get`")]
    public void Constructor_and_member_habits_are_one_error(string member, string slug, string message)
    {
        foreach (var keyword in (string[])["class", "struct", "record"])
        {
            var tree = Parse($"public {keyword} Dog\n    {member}    public y: int\n");
            var diagnostic = Assert.Single(tree.Diagnostics);
            Assert.Equal(slug, diagnostic.Slug);
            Assert.Contains(message, Said(diagnostic));
            Assert.Contains("(FieldDeclaration public y", Show(tree.Root.Green));
        }
    }

    // An enum has variants, and what is indented under one is the mistake; a variant of a nested enum too.
    [Theory]
    [InlineData("public enum Color\n    Red(x: int)\n        Blue\n    Green\n")]
    [InlineData("public class Box\n    public enum Color\n        Red\n            Blue\n        Green\n")]
    public void A_line_under_a_variant_of_an_enum_is_an_unexpected_indentation(string source)
    {
        var tree = Parse(source);
        Assert.Equal(["invalid-block"], tree.Diagnostics.Select(diagnostic => diagnostic.Slug));
        Assert.Contains("(EnumVariant Blue", Show(tree.Root.Green));
        Assert.Contains("(EnumVariant Green", Show(tree.Root.Green));
    }

    // A pattern that goes on before its `=>` is one error, and the next arm is read.
    [Theory]
    [InlineData("Circle c => print(c)", "invalid-pattern", "`c: Circle =>`")]
    [InlineData("Circle c if c.x > 1 => print(c)", "invalid-pattern", "`c: Circle =>`")]
    [InlineData("error e => print(e)", "invalid-pattern", "no `=>` after its pattern")]
    [InlineData("err OutOfStock e => print(e)", "invalid-pattern", "write `err e: OutOfStock =>`")]
    [InlineData("err e is X => print(e)", "invalid-pattern", "no `=>` after its pattern")]
    [InlineData("err as e => print(e)", "invalid-pattern", "")]
    [InlineData("d: Dog else return => print(d)", "invalid-pattern", "no `=>` after its pattern")]
    [InlineData("d: Dog ! E => print(d)", "invalid-pattern", "no `=>` after its pattern")]
    [InlineData("self.y => 1", "invalid-pattern", "missing before `self`")]
    [InlineData("virtual(a) => 1", "invalid-pattern", "missing before `virtual`")]
    [InlineData("lambda a => 1", "invalid-pattern", "missing before `lambda`")]
    [InlineData("0 \"zero\"", "invalid-pattern", "no `=>` after its pattern")]
    [InlineData("case Circle(r):\n            let a = 1", "invalid-pattern", "without `case`")]
    [InlineData("case 0 | 1 if x: return 1", "invalid-pattern", "without `case`")]
    [InlineData("case _ => 1", "invalid-pattern", "without `case`")]
    [InlineData("case => 1", "", "")]
    [InlineData("case if x => 1", "", "")]
    public void A_bad_arm_is_one_error(string arm, string slugs, string message)
    {
        var tree = Parse($"private fn f()\n    match x\n        {arm}\n        other => g(other)\n    y is 2\n");
        Assert.Equal(slugs, string.Join(' ', tree.Diagnostics.Select(diagnostic => diagnostic.Slug)));
        if (message.Length > 0)
            Assert.Contains(message, Said(tree.Diagnostics[0]));
        Assert.Contains("(MatchArm (NamePattern other) =>", Show(tree.Root.Green));
        Assert.Contains("(VariableStatement (NamePattern y)", Show(tree.Root.Green));
    }

    // A tuple has two elements or more, in an expression, a pattern and a type; its last comma is free.
    [Theory]
    [InlineData("x is (1,)", "unexpected-token")]
    [InlineData("x is (\n        1,\n    )", "unexpected-token")]
    [InlineData("x is (1, 2,)", "")]
    [InlineData("x is (1)", "")]
    [InlineData("x is (1,", "unclosed-bracket")]
    [InlineData("(a,) is x", "invalid-pattern")]
    [InlineData("(a, b,) is x", "")]
    [InlineData("for (a,) in xs\n        pass", "invalid-pattern")]
    [InlineData("x is y is (a,)", "invalid-pattern")]
    [InlineData("x is y is (a, (b, _),)", "")]
    [InlineData("x: (int,) is y", "unexpected-token")]
    [InlineData("x: (int, text,) is y", "")]
    [InlineData("x is y as (int,", "unclosed-bracket")]
    [InlineData("x is (,)", "unexpected-token")]
    [InlineData("x is y is (,)", "invalid-pattern")]
    public void A_tuple_has_two_elements(string statement, string slug)
    {
        var tree = Parse($"private fn f()\n    {statement}\nprivate const Y is 2\n");
        Assert.Equal(slug, string.Join(' ', tree.Diagnostics.Select(diagnostic => diagnostic.Slug)));
        Assert.Contains(tree.Root.Declarations, declaration => declaration is ConstDeclarationSyntax { Name.Text: "Y" });
    }

    // Mistakes that once gave an error for each line they reach.
    [Theory]
    [InlineData("g(a cloneof b)", "missing-comma")]
    [InlineData("g([a copyof b], 1)", "missing-comma")]
    [InlineData("g(a original b)", "missing-comma")]
    [InlineData("g(a not b)", "missing-comma")]
    [InlineData("g(lambda x => {\n        return x\n    })", "invalid-block")]
    [InlineData("g(lambda x => {\n        const Y is {\"a\": x}\n        return Y\n    }, 1)", "invalid-block")]
    [InlineData("g(lambda x => { return x })", "invalid-block")]
    [InlineData("z is lambda x => { return x }", "invalid-block")]
    [InlineData("g(lambda x => {\"a\": x})", "")]
    [InlineData("g(lambda x => {x: 1})", "")]
    [InlineData("x else return match y\n        1 => 2\n        _ => 3", "unexpected-token")]
    [InlineData("z is x else return match y\n        1 => 2\n        _\n            pass", "unexpected-token")]
    [InlineData("z is x else match y\n        1 => 2", "unexpected-token")]
    [InlineData("while match y\n        pass", "unexpected-token")]
    [InlineData("if x else match y\n        pass", "unexpected-token")]
    public void One_mistake_is_one_error(string statement, string slug)
    {
        var tree = Parse($"private fn f()\n    {statement}\n    last is 2\nprivate const Y is 2\n");
        Assert.Equal(slug, string.Join(' ', tree.Diagnostics.Select(diagnostic => diagnostic.Slug)));
        Assert.Contains("(VariableStatement (NamePattern last)", Show(tree.Root.Green));
        Assert.Contains(tree.Root.Declarations, declaration => declaration is ConstDeclarationSyntax { Name.Text: "Y" });
    }

    // A broken file still gives a whole tree, and the declarations after the error are read.
    [Theory]
    [InlineData("private const X is 1 +\nprivate const Y is 2\n", "unexpected-token")]
    [InlineData("private const X is 1 2\nprivate const Y is 2\n", "unexpected-token")]
    [InlineData("print(1)\nprivate const Y is 2\n", "code-outside-function")]
    [InlineData("1 + 2\nprivate const Y is 2\n", "unexpected-token")]
    [InlineData("private fn f()\nprivate const Y is 2\n", "invalid-block")]
    [InlineData("private const X is f(1\nprivate const Y is 2\n", "unclosed-bracket")]
    [InlineData("private const X is f(lambda x =>\n    return x\nprivate const Y is 2\n", "unclosed-bracket")]
    [InlineData("private const X is f(\n    lambda x =>\n        return x\n    1\n)\nprivate const Y is 2\n", "missing-comma")]
    [InlineData("private const X is f(lambda x =>\n    return x,\n1)\nprivate const Y is 2\n", "invalid-lambda")]
    [InlineData("private const X is f(lambda x => x lambda y => y)\nprivate const Y is 2\n", "missing-comma")]
    [InlineData("private const X is f(lambda x =>\n    , 1)\nprivate const Y is 2\n", "invalid-block")]
    [InlineData("private const X is f(lambda x =>\nreturn x\n)\nprivate const Y is 2\n", "invalid-block")]
    [InlineData("private const X is f(lambda x =>\n)\nprivate const Y is 2\n", "invalid-block")]
    [InlineData("private const X is f(\n    lambda x =>\n    x,\n    1,\n)\nprivate const Y is 2\n", "invalid-block")]
    [InlineData("private const X is 1 2 + f(lambda x =>\n    return x\n)\nprivate const Y is 2\n", "unexpected-token")]
    [InlineData("private const spawn is 1\nprivate const Y is 2\n", "invalid-name")]
    [InlineData("private const X = 1\nprivate const Y is 2\n", "invalid-declaration")]
    [InlineData("private fn f(n: int = 1)\n    pass\nprivate const Y is 2\n", "invalid-declaration")]
    [InlineData("private const X is 2 if big\nprivate const Y is 2\n", "invalid-if")]
    public void Errors_leave_the_rest_of_the_file_readable(string source, string code)
    {
        var tree = Parse(source);
        Assert.Equal([code], tree.Diagnostics.Select(diagnostic => diagnostic.Slug));
        Assert.Contains(tree.Root.Declarations, declaration => declaration is ConstDeclarationSyntax { Name.Text: "Y" });
    }

    [Fact]
    public void Unexpected_indentation_keeps_the_indented_lines()
    {
        var tree = Parse("private fn f()\n    pass\n        pass\n    pass\n");
        Assert.Equal(["invalid-block"], tree.Diagnostics.Select(diagnostic => diagnostic.Slug));
        var function = (FunctionDeclarationSyntax)tree.Root.Declarations[0];
        Assert.Equal(3, function.Body!.Statements.Count);
    }

    // `get` and `set` are accessors only in the block under a field line; elsewhere they are names.
    [Theory]
    [InlineData("public class C\n    public x: int\n        get\n            return 1\n", true)]
    [InlineData(
        "public class C\n    public x: int\n        get\n            return 1\n        set(v)\n            pass\n",
        true
    )]
    [InlineData("public class C\n    public x: int is 1\n        private set\n", true)]
    [InlineData("public interface C\n    x: int\n        set\n", true)]
    [InlineData("public interface C\n    x: int\n        get\n            return 1\n", true)]
    [InlineData("public class C\n    public get: int\n    public set: int is 3\n", false)]
    [InlineData("public class C\n    public fn get(set: int)\n        pass\n", false)]
    [InlineData("private fn f()\n    set is Set()\n    m.get(set)\n    g(get: 1, set: 2)\n", false)]
    public void Accessors_read_only_under_a_field(string source, bool accessors)
    {
        var tree = Parse(source);
        Assert.Empty(tree.Diagnostics);
        Assert.Equal(accessors, Show(tree.Root.Green).Contains("AccessorDeclaration"));
    }

    // One error each, a whole tree with the accessor in it, and the member after the mistake still read.
    [Theory]
    [InlineData("set\n    pass\n", "invalid-member")]
    [InlineData("get\n", "invalid-member")]
    [InlineData("get()\n    return 1\n", "invalid-member")]
    [InlineData("get:\n    return 1\n", "invalid-block")]
    [InlineData("get => 1\n", "invalid-member")]
    [InlineData("get { return 1 }\n", "invalid-block")]
    [InlineData("get\n    return 1\nset(value):\n    pass\n", "invalid-block")]
    [InlineData("get\n    return 1\nset(value: int)\n    pass\n", "invalid-member")]
    [InlineData("get\n    return 1\nset(a, b)\n    pass\n", "invalid-member")]
    [InlineData("set(value)\n    pass\n", "invalid-member")]
    [InlineData("get\nset(value)\n    pass\n", "invalid-member")]
    [InlineData("get(): int\n    return 1\n", "invalid-member")]
    [InlineData("get -> int\n    return 1\n", "invalid-member")]
    [InlineData("get ! E\n    return 1\n", "unexpected-token")]
    [InlineData("get => match y\n    1 => 2\n    _ => 3\n", "invalid-member")]
    [InlineData("get =>\n    return 1\n", "invalid-member")]
    [InlineData("get: return 1\n", "unexpected-token")]
    [InlineData("get\n    return 1\nset value\n    pass\n", "unexpected-token")]
    [InlineData("get, set\n", "unexpected-token")]
    [InlineData("get: int\n    return 1\n", "invalid-member")]
    [InlineData("set: int\n    pass\n", "invalid-member")]
    [InlineData("set(value)\n    pass\nget: int\n    return 1\n", "invalid-member")]
    [InlineData("get\n    return 1\nset => 1\n", "invalid-member")]
    [InlineData("get\n    return 1\npass\n    pass\n", "invalid-member")]
    [InlineData("get\n    return 1\nset(\n    value\n)\n    pass\n", "")]
    [InlineData("get\n    return 1\nset(value,)\n    pass\n", "")]
    public void Accessor_mistakes_give_one_error(string accessors, string code)
    {
        var lines = accessors.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => "        " + line + "\n");
        var tree = Parse("public class C\n    public x: int\n" + string.Concat(lines) + "    public y: int\n");
        Assert.Equal(code.Length == 0 ? [] : [code], tree.Diagnostics.Select(diagnostic => diagnostic.Slug));
        Assert.Contains("AccessorDeclaration", Show(tree.Root.Green));
        Assert.Contains("(FieldDeclaration public y", Show(tree.Root.Green));
    }

    // A field line under a field is no accessor, even when it is named `get` or `set`: the error of any stray indentation.
    [Theory]
    [InlineData("public z: int")]
    [InlineData("public get: int")]
    [InlineData("public set: int")]
    [InlineData("get: int")]
    [InlineData("set: int")]
    public void A_field_line_under_a_field_is_no_accessor(string line)
    {
        var tree = Parse("public class C\n    public x: int\n        " + line + "\n    public y: int\n");
        Assert.Equal(["invalid-block"], tree.Diagnostics.Select(diagnostic => diagnostic.Slug));
        Assert.DoesNotContain("AccessorDeclaration", Show(tree.Root.Green));
        Assert.Contains("(FieldDeclaration public y", Show(tree.Root.Green));
    }

    // An error in a body does not hide the missing `get`; one in an accessor line does.
    [Fact]
    public void An_error_in_a_set_body_does_not_hide_set_without_get()
    {
        var tree = Parse("public class C\n    public x: int\n        set(value)\n            let a = 1\n");
        Assert.Equal(["invalid-declaration", "invalid-member"], tree.Diagnostics.Select(diagnostic => diagnostic.Slug).Order());
    }

    [Theory]
    [InlineData("public x: int")]
    [InlineData("public x: int is 1")]
    public void A_set_block_without_get_is_reported_on_the_set(string field)
    {
        var tree = Parse($"public class C\n    {field}\n        set(value)\n            pass\n");
        var diagnostic = Assert.Single(tree.Diagnostics);
        Assert.Equal("invalid-member", diagnostic.Slug);
        Assert.Equal(3, diagnostic.Span.Length);
    }

    [Theory]
    [InlineData("public interface C", "x: int")]
    [InlineData("public abstract class C", "public x: int")]
    public void A_get_without_a_block_is_an_error_in_an_interface_and_an_abstract_class_too(string head, string field)
    {
        var tree = Parse(head + "\n    " + field + "\n        get\n    " + field.Replace("x", "y") + "\n");
        Assert.Equal(["invalid-member"], tree.Diagnostics.Select(diagnostic => diagnostic.Slug));
        Assert.Contains("y", Show(tree.Root.Green).Split("(FieldDeclaration").Last());
    }

    [Fact]
    public void An_indented_block_that_is_no_accessor_keeps_its_error()
    {
        var tree = Parse("public class C\n    public x: int\n        pass\n");
        Assert.Equal(["invalid-block"], tree.Diagnostics.Select(diagnostic => diagnostic.Slug));
    }

    [Theory]
    [InlineData("private fn f(\n")]
    [InlineData("private fn\n    )\n")]
    [InlineData("match\n")]
    [InlineData("private const X is \"{\n")]
    [InlineData("private struct S\n    x:\n")]
    [InlineData("private fn f()\n    (a, is 1\n")]
    [InlineData("    \n  x\n")]
    [InlineData("| ||> |*> => -> ! ?\n")]
    public void Broken_sources_still_give_back_their_text(string source) => Parse(source);

    // Spec 1: 128 levels, a block one and an expression one more than what holds it. A constant holds 127 parentheses
    // one inside another; a statement in a function, inside its block, 126.
    [Theory]
    [InlineData("private const X is {0}\n", 127)]
    [InlineData("private fn f()\n    x is {0}\n", 126)]
    public void Parentheses_nest_up_to_128_levels(string shape, int most)
    {
        string Nested(int count) =>
            string.Format(CultureInfo.InvariantCulture, shape, new string('(', count) + "1" + new string(')', count));
        Assert.Empty(Parse(Nested(most)).Diagnostics);
        Assert.Equal(["nesting-too-deep"], Parse(Nested(most + 1)).Diagnostics.Select(diagnostic => diagnostic.Slug));
    }

    // `{0}` is the opening of a construct, written n times, and `{1}` its closing: 100 deep reads, and 10,000 deep is one
    // error, the rest of the file read on, where a recursion would overflow the stack.
    [Theory]
    [InlineData("private const X is {0}1{1}\n", "(", ")")]
    [InlineData("private const X is {0}1{1}\n", "[", "]")]
    [InlineData("private const X is {0}1{1}\n", "f(", ")")]
    [InlineData("private const X is {0}1{1}\n", "{1: ", "}")]
    [InlineData("private const X is {0}1{1}\n", "\"{", "}\"")]
    [InlineData("private const X is {0}1{1}\n", "-", "")]
    [InlineData("private const X is {0}true{1}\n", "not ", "")]
    [InlineData("private const X is {0}2{1}\n", "2 ** ", "")]
    [InlineData("private const X is {0}b{1}\n", "a else ", "")]
    [InlineData("private const X is {0}b{1}\n", "a if c else ", "")]
    [InlineData("private const X is {0}x{1}\n", "lambda x => ", "")]
    [InlineData("private const X is {0}f(){1}\n", "try ", "")]
    [InlineData("private const X: {0}int{1} is 0\n", "Map<text, ", ">")]
    [InlineData("private fn f()\n    match x\n        {0}y{1} => 1\n", "some ", "")]
    public void Nesting_deeper_than_128_is_one_error(string shape, string open, string close)
    {
        string Nested(int count) =>
            string.Format(
                CultureInfo.InvariantCulture,
                shape + "private const Y is 2\n",
                string.Concat(Enumerable.Repeat(open, count)),
                string.Concat(Enumerable.Repeat(close, count))
            );
        Assert.Empty(Parse(Nested(100)).Diagnostics);
        var tree = Parse(Nested(10_000));
        Assert.Equal(["nesting-too-deep"], tree.Diagnostics.Select(diagnostic => diagnostic.Slug));
        Assert.Equal("Y", Assert.IsType<ConstDeclarationSyntax>(tree.Root.Declarations[^1]).Name.Text);
    }

    // On a thread with a small stack, the stack runs short before 128 levels: the reader stops there with the same
    // error, where a recursion would end the process.
    [Fact]
    public void A_small_stack_ends_the_nesting_with_an_error()
    {
        var source = $"private const X is {new string('(', 127)}1{new string(')', 127)}\n";
        string[] slugs = [];
        var thread = new Thread(() => slugs = [.. SyntaxTree.Parse(source).Diagnostics.Select(d => d.Slug)], 256 * 1024);
        thread.Start();
        thread.Join();
        Assert.Equal(["nesting-too-deep"], slugs);
    }

    // The block of a function and 127 blocks of `if` are 128 levels; the condition of a 128th `if` is one too many.
    [Fact]
    public void Blocks_count_in_the_nesting()
    {
        static string Nested(int count) =>
            "private fn f()\n"
            + string.Concat(Enumerable.Range(1, count).Select(level => new string(' ', level) + "if true\n"))
            + new string(' ', count + 1)
            + "pass\n";
        Assert.Empty(Parse(Nested(127)).Diagnostics);
        Assert.Equal(["nesting-too-deep"], Parse(Nested(128)).Diagnostics.Select(diagnostic => diagnostic.Slug));
    }

    // The layout closes them at the end of the line, with one error at the first that names every closer: it explains
    // the nesting too, which the parser finds later on the same line, at the 129th.
    [Fact]
    public void Ten_thousand_parentheses_left_open_are_read()
    {
        var diagnostic = Assert.Single(Parse($"private const X is {new string('(', 10_000)}\n").Diagnostics);
        Assert.Equal((19, "unclosed-bracket"), (diagnostic.Span.Start, diagnostic.Slug));
        Assert.Equal(new string(')', 8) + "...", diagnostic.Arguments[1].Text);
    }

    // A line of another language, at the top of a file, in a type or in a function, gets one error that writes it in
    // Race, never a generic one nor a help that leads to code Race refuses.
    [Theory]
    [InlineData("PASS_MARK = 10\n", "invalid-declaration", "write `const PASS_MARK is 10`")]
    [InlineData("PASS_MARK is 10\n", "invalid-declaration", "write `const PASS_MARK is 10`")]
    [InlineData("Console.WriteLine(\"Hello\");\n", "code-outside-function", "move it into `fn main()`")]
    [InlineData(
        "public class P\n    public Point Origin()\n        return Point()\n",
        "invalid-function",
        "write `public fn Origin(): Point`"
    )]
    [InlineData("public class P\n    public string Name;\n", "invalid-declaration", "write `public Name: text`")]
    [InlineData("public class P\n    public int Stock = 0;\n", "invalid-declaration", "write `public Stock: int is 0`")]
    [InlineData("class Todo\n    constructor(title)\n        pass\n", "invalid-member", "write `public init(...)`")]
    [InlineData(
        "class Todo\n    init(title: text) {\n        pass\n    }\n",
        "invalid-block",
        "Race marks blocks by indentation"
    )]
    [InlineData(
        "class P\n    public init(string name, double price)\n        pass\n",
        "invalid-function",
        "write `name: text, price: float`"
    )]
    [InlineData("fn f(name: text, double price)\n    pass\n", "invalid-function", "write `price: float`")]
    [InlineData("fn f(int x = 1, int y)\n    pass\n", "invalid-function", "write `x: int`")]
    // A type of another language is written as Race names it, whatever its shape, and a word it infers is dropped.
    [InlineData("fn f(int[] xs)\n    pass\n", "invalid-function", "write `xs: int[]`")]
    [InlineData("fn f(List<int> xs, string? s)\n    pass\n", "invalid-function", "write `xs: List<int>, s: text?`")]
    [InlineData("fn f(final int x, var y, auto z)\n    pass\n", "invalid-function", "write `x: int, y, z`")]
    [InlineData("fn f()\n    string s\n", "invalid-declaration", "write `s: text is ...`")]
    [InlineData("fn f()\n    int n;\n", "invalid-declaration", "write `n: int is ...`")]
    [InlineData("List<int> numbers()\n    return []\n", "invalid-function", "write `fn numbers(): List<int>`")]
    [InlineData("def greet(name: str) -> str:\n    return name\n", "invalid-function", "write `fn greet(name: text): text`")]
    [InlineData("def show(n: number) -> None:\n    pass\n", "invalid-function", "write `fn show(n: float)`")]
    [InlineData(
        "class Todo\n    constructor(title: string, done: boolean)\n        pass\n",
        "invalid-member",
        "write `public init(title: text, done: bool)`"
    )]
    // A loop of C whose `;` are gone is still a loop of C.
    [InlineData("fn main()\n    for (int i = 0 i < 3 i++)\n        print(i)\n", "invalid-loop", "write `for i in ...`")]
    [InlineData("namespace Shop;\n", "invalid-declaration", "write `module Shop` on the first line")]
    [InlineData("class P\n    x: int,\n    y: int\n", "unexpected-token", "Race does not end a line with `,`")]
    [InlineData(
        "fn f(n: int): int\n    return match n\n        0 => 1,\n        _ => 2\n",
        "unexpected-token",
        "remove the `,`"
    )]
    [InlineData("fn f()\n    print(Some(Reading { city: c }))\n", "invalid-call", "write `Reading(city: c)`")]
    [InlineData("fn f(n: int)\n    print(`Done: ${n}`)\n", "invalid-text", "write `\"Done: {n}\"`")]
    [InlineData("fn f()\n    int total = 0;\n", "invalid-declaration", "write `total: int is 0`")]
    [InlineData("fn f()\n    let total = 0;\n", "invalid-declaration", "write `total is 0`")]
    // The rest of a line that Race cannot read hides the value: `a ? b : c` is not `a`.
    [InlineData("fn f()\n    string label = n > 1 ? \"many\" : \"one\"\n", "invalid-declaration", "write `label: text is ...`")]
    [InlineData("fn f()\n    let label = n > 1 ? \"many\" : \"one\";\n", "invalid-declaration", "write `label is ...`")]
    [InlineData(
        "fn f(line: text)\n    const parts = line.split(\",\")\n",
        "invalid-declaration",
        "write `parts is line.split(\",\")`"
    )]
    // A header whose line has an error, from the lexer or the parser, gets no second error for its block.
    [InlineData("fn main()\n    for i in 0..3 {\n        print(i)\n    }\n", "invalid-operator", "write `range(0, 3)`")]
    [InlineData("fn main()\n    if x = 1\n    {\n        print(1)\n    }\n", "invalid-operator", "write `==`")]
    // A text left open at the end of the file closes the brackets of its line without a second error.
    [InlineData("fn main()\n    print(\"Hello)\n", "invalid-text", "")]
    // An indented line under a line with an error, at the top of a file, needs no error of its own.
    [InlineData("const X is 1 +\n    const Y is 2\n", "unexpected-token", "")]
    public void A_line_of_another_language_gets_the_Race_to_write(string source, string slug, string message)
    {
        var diagnostic = Assert.Single(Parse(source).Diagnostics);
        Assert.Equal(slug, diagnostic.Slug);
        Assert.Contains(message, Said(diagnostic));
    }

    // Statements at the top of a file get one error, which counts them and marks the last.
    [Fact]
    public void A_run_of_statements_at_the_top_of_a_file_is_one_error()
    {
        const string source = "print(1)\nx is 2\nprint(x)\n\nfn main()\n    pass\n";
        var diagnostic = Assert.Single(Parse(source).Diagnostics);
        Assert.Equal(("code-outside-function", "3"), (diagnostic.Slug, diagnostic.Arguments[1].Text));
        Assert.Equal(new TextSpan(source.IndexOf("print(x)", StringComparison.Ordinal), 5), diagnostic.Related);
        Assert.Contains("move them into `fn main()`", Said(diagnostic));
    }

    // What a `namespace` holds is read as the declarations of the file, its `{` on its line or alone under it: a mistake
    // in it is still reported.
    [Theory]
    [InlineData("namespace Shop {\n    fn main()\n        print(1 2)\n}\n")]
    [InlineData("namespace Shop.Data\n{\n    fn main()\n        print(1 2)\n}\n")]
    public void A_namespace_is_read_through(string source)
    {
        var tree = Parse(source);
        Assert.Equal(["invalid-declaration", "missing-comma"], tree.Diagnostics.Select(d => d.Slug));
        Assert.Contains("(FunctionDeclaration", Show(tree.Root.Green));
    }

    // A run of parameters written type first is reported and read once: thousands cost no more than one each, and the
    // help stays short.
    [Fact]
    public void A_long_run_of_parameters_written_type_first_is_one_error()
    {
        var parameters = string.Join(", ", Enumerable.Range(0, 20_000).Select(i => $"int a{i}"));
        var diagnostic = Assert.Single(Parse($"fn f({parameters})\n    pass\n").Diagnostics);
        Assert.Contains("write `a0: int, ...`", Said(diagnostic));
    }

    // Each closer and each opening `"""` costs the same however many came before on its line: these took seconds per
    // thousand when each scanned the brackets left open, or its whole line.
    [Fact]
    public void Long_lines_of_closers_and_quotes_are_read_at_once()
    {
        var closers = Parse($"private fn f()\n    x is {new string('(', 50_000)}{new string(']', 50_000)}\n");
        Assert.Equal("unclosed-bracket", closers.Diagnostics[0].Slug);
        var quotes = Parse($"private const X is {string.Concat(Enumerable.Repeat("\"\"\"a\"\"\"", 20_000))}\n");
        Assert.NotEmpty(quotes.Diagnostics);
    }
}
