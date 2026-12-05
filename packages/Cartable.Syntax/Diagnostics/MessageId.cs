namespace Cartable.Syntax;

/// <summary>
/// A message of the compiler: its key in <c>Resources/Messages.resx</c>, where each language has its text.
/// Several messages can share a diagnostic code, which says what is wrong; the message also says
/// how to fix it in that case.
/// </summary>
public enum MessageId
{
    /// <summary><c>non-ascii-name</c></summary>
    NonAsciiName,

    /// <summary><c>invalid-number</c></summary>
    InvalidHexadecimalNumber,

    /// <summary><c>invalid-number</c></summary>
    InvalidBinaryNumber,

    /// <summary><c>invalid-number</c></summary>
    InvalidOctalNumber,

    /// <summary><c>invalid-number</c></summary>
    InvalidDecimalNumber,

    /// <summary><c>float-without-fraction</c></summary>
    FloatWithoutFraction,

    /// <summary><c>number-suffix</c></summary>
    NumberSuffix,

    /// <summary><c>unterminated-char</c></summary>
    UnterminatedChar,

    /// <summary><c>invalid-char</c></summary>
    EmptyChar,

    /// <summary><c>invalid-char</c></summary>
    LongChar,

    /// <summary><c>invalid-escape</c></summary>
    InvalidUnicodeEscape,

    /// <summary><c>invalid-escape</c></summary>
    InvalidEscape,

    /// <summary><c>multiline-text-opening</c></summary>
    MultilineTextOpening,

    /// <summary><c>unterminated-text</c></summary>
    UnterminatedMultilineText,

    /// <summary><c>unterminated-text</c></summary>
    UnterminatedText,

    /// <summary><c>lone-brace</c></summary>
    LoneBrace,

    /// <summary><c>multiline-text-closing</c></summary>
    MultilineTextClosing,

    /// <summary><c>multiline-text-indentation</c></summary>
    MultilineTextIndentation,

    /// <summary><c>invalid-format-spec</c></summary>
    PythonFormatSpec,

    /// <summary><c>invalid-format-spec</c></summary>
    InvalidFormatSpec,

    /// <summary><c>unterminated-regex</c></summary>
    UnterminatedRegex,

    /// <summary><c>invalid-regex-flag</c>: flag</summary>
    InvalidRegexFlag,

    /// <summary><c>invalid-regex-flag</c>, the JavaScript habit <c>/x/g</c>: flag</summary>
    RegexGlobalFlag,

    /// <summary><c>unclosed-hole</c></summary>
    UnclosedHole,

    /// <summary><c>unexpected-character</c></summary>
    NoSemicolon,

    /// <summary><c>unexpected-character</c></summary>
    NoLineContinuation,

    /// <summary><c>unexpected-character</c></summary>
    HashComment,

    /// <summary><c>unexpected-character</c></summary>
    UnexpectedCharacter,

    /// <summary><c>unexpected-character</c></summary>
    LoneCarriageReturn,

    /// <summary><c>text-direction</c></summary>
    TextDirectionInComment,

    /// <summary><c>text-direction</c></summary>
    TextDirectionInText,

    /// <summary><c>tab-indentation</c></summary>
    TabIndentation,

    /// <summary><c>continuation-indentation</c></summary>
    ContinuationIndentation,

    /// <summary><c>misaligned-dedent</c></summary>
    MisalignedDedent,

    /// <summary><c>unclosed-bracket</c></summary>
    UnclosedBracket,

    /// <summary><c>inheritance</c></summary>
    Inheritance,

    /// <summary><c>python-import</c></summary>
    PythonImport,

    /// <summary><c>python-import</c></summary>
    PythonFromImport,

    /// <summary><c>python-def</c></summary>
    PythonDef,

    /// <summary><c>code-outside-function</c></summary>
    CodeOutsideFunction,

    /// <summary><c>expected-declaration</c></summary>
    ExpectedDeclaration,

    /// <summary><c>expected-declaration, python-def</c></summary>
    WriteInit,

    /// <summary><c>expected-type</c></summary>
    ExpectedType,

    /// <summary><c>let-and-var</c></summary>
    LetOrVarMut,

    /// <summary><c>let-and-var</c></summary>
    LetOrVar,

    /// <summary><c>else-without-if</c></summary>
    ElseWithoutIf,

    /// <summary><c>error-needs-name</c></summary>
    ErrorNeedsName,

    /// <summary><c>declare-with-is</c></summary>
    DeclareWithEquals,

    /// <summary><c>elif</c></summary>
    Elif,

    /// <summary><c>expected-arrow</c></summary>
    ExpectedArrow,

    /// <summary><c>expected-arrow</c></summary>
    PatternNameFirst,

    /// <summary><c>python-lambda</c></summary>
    PythonLambda,

    /// <summary><c>lambda-keyword</c></summary>
    LambdaKeyword,

    /// <summary><c>throw</c></summary>
    Throw,

    /// <summary><c>try-catch</c></summary>
    TryCatch,

    /// <summary><c>comma-in-lambda-block</c></summary>
    CommaInLambdaBlock,

    /// <summary><c>property-arrow</c></summary>
    PropertyArrow,

    /// <summary><c>conditional-without-else</c></summary>
    ConditionalWithoutElse,

    /// <summary><c>convert-with-as</c>: value, type</summary>
    ConvertWithAs,

    /// <summary><c>result-arrow</c></summary>
    ResultArrow,

    /// <summary><c>function-parentheses</c></summary>
    FunctionParentheses,

    /// <summary><c>import-colon</c></summary>
    ImportColon,

    /// <summary><c>use-and, use-or</c></summary>
    UseWordOperator,

    /// <summary><c>use-not</c></summary>
    UseNot,

    /// <summary><c>comparison-chain-direction</c></summary>
    ComparisonChainDirection,

    /// <summary><c>nesting-too-deep</c></summary>
    NestingTooDeep,

    /// <summary><c>named-argument-equals</c></summary>
    NamedArgumentEquals,

    /// <summary><c>f-string</c></summary>
    FString,

    /// <summary><c>expected-expression</c></summary>
    ExpectedExpression,

    /// <summary><c>unexpected-token</c></summary>
    HoleShouldEnd,

    /// <summary><c>expected-pattern</c></summary>
    ExpectedPattern,

    /// <summary><c>expected-pattern</c></summary>
    PatternCase,

    /// <summary><c>missing-comma</c></summary>
    MissingComma,

    /// <summary><c>header-colon</c></summary>
    HeaderColon,

    /// <summary><c>braces-block</c></summary>
    BracesBlock,

    /// <summary><c>equals-in-condition</c></summary>
    EqualsInCondition,

    /// <summary><c>expected-block</c></summary>
    ExpectedBlock,

    /// <summary><c>unexpected-indentation</c></summary>
    UnexpectedIndentation,

    /// <summary><c>expected-token</c></summary>
    ExpectedToken,

    /// <summary><c>reserved-word</c></summary>
    ReservedWord,

    /// <summary><c>reserved-word</c></summary>
    KeywordName,

    /// <summary><c>unexpected-token</c></summary>
    LineShouldEnd,

    /// <summary><c>unexpected-token</c></summary>
    ExtendsFirst,

    /// <summary><c>unexpected-token</c></summary>
    StaticInitParentheses,

    /// <summary><c>unexpected-token</c></summary>
    InitResult,

    /// <summary><c>unexpected-token</c></summary>
    ExpectedAccessor,

    /// <summary><c>unexpected-token</c></summary>
    SetParameter,

    /// <summary><c>unexpected-token</c></summary>
    SetWithoutValue,

    /// <summary><c>unexpected-token</c></summary>
    GetParentheses,

    /// <summary><c>unexpected-token</c></summary>
    AccessorArrow,

    /// <summary><c>expected-block</c></summary>
    GetWithoutBlock,

    /// <summary><c>set-without-get</c></summary>
    SetWithoutGet,

    /// <summary>A phrase inserted in other messages: “the end of the line”.</summary>
    PhraseEndOfLine,

    /// <summary>A phrase inserted in other messages: “an indented block”.</summary>
    PhraseIndentedBlock,

    /// <summary>A phrase inserted in other messages: “the end of the block”.</summary>
    PhraseEndOfBlock,

    /// <summary>A phrase inserted in other messages: “the end of the file”.</summary>
    PhraseEndOfFile,

    /// <summary>A phrase inserted in other messages: “a name”.</summary>
    PhraseName,

    /// <summary>A phrase inserted in other messages: “text”.</summary>
    PhraseText,

    /// <summary>A phrase inserted in other messages: “the end of the text”.</summary>
    PhraseEndOfText,

    /// <summary>A phrase inserted in other messages: “a number”.</summary>
    PhraseNumber,

    /// <summary>The label of an error, with its slug: <c>error[declare-with-is]</c>.</summary>
    ErrorLabel,

    /// <summary>The first line of a diagnostic, its label then its message: <c>error[declare-with-is]: message</c>.</summary>
    DiagnosticHeader,
}
