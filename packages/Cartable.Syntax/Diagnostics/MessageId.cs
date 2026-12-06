namespace Cartable.Syntax;

/// <summary>
/// A message of the compiler: its key in <c>Resources/Messages.resx</c>, where each language has its text.
/// Several messages can share a diagnostic code, which says what is wrong; the message also says
/// how to fix it in that case.
/// </summary>
public enum MessageId
{
    /// <summary><c>invalid-name</c></summary>
    NonAsciiName,

    /// <summary><c>invalid-number</c>: digits of another base, or a `_` that is not between two digits.</summary>
    InvalidNumber,

    /// <summary><c>invalid-number</c></summary>
    FloatWithoutFraction,

    /// <summary><c>invalid-number</c></summary>
    NumberSuffix,

    /// <summary><c>invalid-text</c></summary>
    UnterminatedChar,

    /// <summary><c>invalid-text</c></summary>
    EmptyChar,

    /// <summary><c>invalid-text</c></summary>
    LongChar,

    /// <summary><c>invalid-text</c></summary>
    InvalidUnicodeEscape,

    /// <summary><c>invalid-text</c></summary>
    InvalidEscape,

    /// <summary><c>invalid-text</c></summary>
    MultilineTextOpening,

    /// <summary><c>invalid-text</c></summary>
    DocString,

    /// <summary><c>invalid-text</c></summary>
    UnterminatedMultilineText,

    /// <summary><c>invalid-text</c></summary>
    UnterminatedText,

    /// <summary><c>invalid-text</c></summary>
    LoneBrace,

    /// <summary><c>invalid-text</c></summary>
    MultilineTextClosing,

    /// <summary><c>invalid-text</c></summary>
    MultilineTextIndentation,

    /// <summary><c>invalid-text</c></summary>
    PythonFormatSpec,

    /// <summary><c>invalid-text</c></summary>
    InvalidFormatSpec,

    /// <summary><c>invalid-regex</c></summary>
    UnterminatedRegex,

    /// <summary><c>invalid-regex</c>: flag</summary>
    InvalidRegexFlag,

    /// <summary><c>invalid-regex</c>, the JavaScript habit <c>/x/g</c>: flag</summary>
    RegexGlobalFlag,

    /// <summary><c>invalid-text</c></summary>
    UnclosedHole,

    /// <summary><c>unexpected-character</c></summary>
    NoSemicolon,

    /// <summary><c>unexpected-character</c></summary>
    NoLineContinuation,

    /// <summary><c>unexpected-character</c></summary>
    HashComment,

    /// <summary><c>invalid-text</c></summary>
    BacktickText,

    /// <summary><c>invalid-operator</c></summary>
    RangeHabit,

    /// <summary><c>unexpected-character</c></summary>
    Attribute,

    /// <summary><c>unexpected-character</c></summary>
    UnexpectedCharacter,

    /// <summary><c>unexpected-character</c></summary>
    LoneCarriageReturn,

    /// <summary><c>text-direction</c></summary>
    TextDirectionInComment,

    /// <summary><c>text-direction</c></summary>
    TextDirectionInText,

    /// <summary><c>invalid-indentation</c></summary>
    TabIndentation,

    /// <summary><c>invalid-indentation</c></summary>
    ContinuationIndentation,

    /// <summary><c>invalid-indentation</c></summary>
    MisalignedDedent,

    /// <summary><c>unclosed-bracket</c></summary>
    UnclosedBracket,

    /// <summary><c>unclosed-bracket</c></summary>
    UnclosedBracketComment,

    /// <summary><c>invalid-inheritance</c></summary>
    Inheritance,

    /// <summary><c>invalid-import</c></summary>
    PythonImport,

    /// <summary><c>invalid-import</c></summary>
    PythonFromImport,

    /// <summary><c>invalid-import</c></summary>
    OtherImport,

    /// <summary><c>invalid-function</c></summary>
    PythonDef,

    /// <summary><c>invalid-function</c></summary>
    ParameterTypeFirst,

    /// <summary><c>invalid-function</c></summary>
    TypedFunction,

    /// <summary><c>invalid-function</c></summary>
    MethodWithoutFn,

    /// <summary><c>invalid-function</c></summary>
    SelfParameter,

    /// <summary><c>code-outside-function</c></summary>
    CodeOutsideFunction,

    /// <summary><c>code-outside-function</c></summary>
    EntryCall,

    /// <summary><c>invalid-loop</c></summary>
    LoopForm,

    /// <summary><c>invalid-loop</c></summary>
    CountingLoop,

    /// <summary><c>unexpected-token</c></summary>
    ExpectedDeclaration,

    /// <summary><c>invalid-member</c></summary>
    WriteInit,

    /// <summary><c>invalid-member</c></summary>
    InitOutsideType,

    /// <summary><c>invalid-member</c></summary>
    MemberWordAtTop,

    /// <summary><c>unexpected-token</c></summary>
    ExpectedType,

    /// <summary><c>invalid-declaration</c></summary>
    LetOrVar,

    /// <summary><c>invalid-if</c></summary>
    ElseWithoutIf,

    /// <summary><c>invalid-pattern</c></summary>
    ErrorNeedsName,

    /// <summary><c>invalid-declaration</c></summary>
    DeclareWithEquals,

    /// <summary><c>invalid-declaration</c></summary>
    Namespace,

    /// <summary><c>invalid-declaration</c></summary>
    TypeFirst,

    /// <summary><c>invalid-declaration</c></summary>
    ShareWord,

    /// <summary><c>invalid-declaration</c></summary>
    ImplBlock,

    /// <summary><c>invalid-declaration</c></summary>
    FieldWord,

    /// <summary><c>invalid-declaration</c></summary>
    FileVariable,

    /// <summary><c>invalid-if</c></summary>
    Elif,

    /// <summary><c>invalid-pattern</c></summary>
    ExpectedArrow,

    /// <summary><c>invalid-pattern</c></summary>
    PatternNameFirst,

    /// <summary><c>invalid-lambda</c></summary>
    PythonLambda,

    /// <summary><c>invalid-lambda</c></summary>
    LambdaKeyword,

    /// <summary><c>invalid-lambda</c></summary>
    LambdaParentheses,

    /// <summary><c>invalid-lambda</c></summary>
    LambdaWithoutParameter,

    /// <summary><c>invalid-lambda</c></summary>
    LambdaTrailingComma,

    /// <summary><c>invalid-lambda</c></summary>
    LambdaDefault,

    /// <summary><c>invalid-error-handling</c></summary>
    Throw,

    /// <summary><c>invalid-error-handling</c></summary>
    TryCatch,

    /// <summary><c>invalid-lambda</c></summary>
    CommaInLambdaBlock,

    /// <summary><c>invalid-declaration</c></summary>
    PropertyArrow,

    /// <summary><c>invalid-if</c></summary>
    ConditionalWithoutElse,

    /// <summary><c>invalid-call</c>: value, type</summary>
    ConvertWithAs,

    /// <summary><c>invalid-call</c></summary>
    BraceConstruction,

    /// <summary><c>invalid-call</c></summary>
    NewHabit,

    /// <summary><c>invalid-call</c></summary>
    ParseText,

    /// <summary><c>invalid-call</c></summary>
    TypeArguments,

    /// <summary><c>invalid-function</c></summary>
    ResultArrow,

    /// <summary><c>invalid-function</c></summary>
    FunctionParentheses,

    /// <summary><c>invalid-import</c></summary>
    ImportColon,

    /// <summary><c>invalid-operator</c></summary>
    UseWordOperator,

    /// <summary><c>invalid-operator</c></summary>
    ComparisonChainDirection,

    /// <summary><c>nesting-too-deep</c></summary>
    NestingTooDeep,

    /// <summary><c>invalid-call</c></summary>
    NamedArgumentEquals,

    /// <summary><c>invalid-text</c>: a prefix before a text, such as <c>f</c>.</summary>
    TextPrefix,

    /// <summary><c>unexpected-token</c></summary>
    ExpectedExpression,

    /// <summary><c>invalid-text</c></summary>
    HoleShouldEnd,

    /// <summary><c>invalid-pattern</c></summary>
    ExpectedPattern,

    /// <summary><c>invalid-pattern</c></summary>
    PatternCase,

    /// <summary><c>missing-comma</c></summary>
    MissingComma,

    /// <summary><c>invalid-block</c></summary>
    HeaderColon,

    /// <summary><c>invalid-block</c></summary>
    InlineBlock,

    /// <summary><c>invalid-block</c></summary>
    BracesBlock,

    /// <summary><c>invalid-operator</c></summary>
    EqualsInCondition,

    /// <summary><c>invalid-block</c></summary>
    ExpectedBlock,

    /// <summary><c>invalid-block</c></summary>
    UnexpectedIndentation,

    /// <summary><c>unexpected-token</c></summary>
    ExpectedToken,

    /// <summary><c>invalid-name</c></summary>
    ReservedWord,

    /// <summary><c>invalid-name</c></summary>
    KeywordName,

    /// <summary><c>unexpected-token</c></summary>
    LineShouldEnd,

    /// <summary><c>unexpected-token</c></summary>
    LineEndComma,

    /// <summary><c>invalid-inheritance</c></summary>
    ExtendsFirst,

    /// <summary><c>invalid-member</c></summary>
    StaticInitParentheses,

    /// <summary><c>invalid-member</c></summary>
    InitResult,

    /// <summary><c>invalid-member</c></summary>
    ExpectedAccessor,

    /// <summary><c>invalid-member</c></summary>
    SetParameter,

    /// <summary><c>invalid-member</c></summary>
    SetWithoutValue,

    /// <summary><c>invalid-member</c></summary>
    GetParentheses,

    /// <summary><c>invalid-member</c></summary>
    AccessorArrow,

    /// <summary><c>invalid-member</c></summary>
    AccessorType,

    /// <summary><c>invalid-member</c></summary>
    GetWithoutBlock,

    /// <summary><c>invalid-member</c></summary>
    SetWithoutGet,

    /// <summary><c>invalid-editorconfig</c>: a line that is no section, no pair and no comment.</summary>
    EditorConfigLine,

    /// <summary><c>invalid-editorconfig</c>: a value of a key that has one value for a Race file, such as <c>end_of_line</c>.</summary>
    EditorConfigFixed,

    /// <summary><c>invalid-editorconfig</c>: an <c>indent_size</c> that is not a number of spaces Cartable writes.</summary>
    EditorConfigIndentSize,

    /// <summary><c>invalid-editorconfig</c>: a limit that is neither a whole number from 1 nor <c>off</c>.</summary>
    EditorConfigLimit,

    /// <summary><c>invalid-editorconfig</c>: a limit with too many digits for a number.</summary>
    EditorConfigTooLarge,

    /// <summary><c>invalid-editorconfig</c>: a key with the prefix <c>cartable_</c> that Cartable does not read.</summary>
    EditorConfigUnknownKey,

    /// <summary><c>line-too-long</c></summary>
    LineTooLong,

    /// <summary><c>too-many-parameters</c></summary>
    TooManyParameters,

    /// <summary><c>too-many-nested-blocks</c></summary>
    TooManyNestedBlocks,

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

    /// <summary>
    /// The label of a diagnostic, its severity and its slug: <c>error[invalid-declaration]</c>, <c>warning[...]</c>.
    /// </summary>
    DiagnosticLabel,

    /// <summary>The first line of a diagnostic, its label then its message: <c>error[invalid-declaration]: message</c>.</summary>
    DiagnosticHeader,

    /// <summary>A line under the source that says what to write: <c>help: write `total is 0`</c>.</summary>
    DiagnosticHelp,

    /// <summary>A line under the source that says why, or where the same error comes back: <c>note: ...</c>.</summary>
    DiagnosticNote,

    /// <summary>The note of a message that comes back in the file with the same values: the other lines.</summary>
    RepeatedOnLines,

    /// <summary>One more number in the list of lines of <see cref="RepeatedOnLines"/>: <c>2, 3</c>.</summary>
    LineListNext,

    /// <summary>The end of a list of lines that goes on: <c>2, 3, ...</c>.</summary>
    LineListMore,
}
