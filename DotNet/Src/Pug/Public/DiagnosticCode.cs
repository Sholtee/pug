/********************************************************************************
* DiagnosticCode.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Globalization;

namespace Pug
{
    /// <summary>
    /// Identifiers for diagnostics owned by Pug.
    /// </summary>
    /// <remarks>
    /// Values 1–99 identify template diagnostics and values 900–999 identify source-generator diagnostics.
    /// Codes are assigned consecutively within each range, starting at 1 and 901 respectively.
    /// Use <c>DiagnosticCode.InvalidExpression.ToCode()</c> to obtain the identifier
    /// <c>PUG005</c> for comparison with <see cref="Diagnostic.Code"/>.
    /// </remarks>
    public enum DiagnosticCode : uint
    {
        /// <summary>
        /// A required template token is missing or cannot be read.
        /// </summary>
        /// <example><c>?</c> appears at the start of a template line.</example>
        ExpectedToken = 1,

        /// <summary>
        /// Indentation mixes spaces and tabs.
        /// </summary>
        /// <example>A line's indentation contains a space followed by a tab.</example>
        MixedIndentation = 2,

        /// <summary>
        /// An outdent does not match an earlier indentation level.
        /// </summary>
        /// <example>A line outdents from four spaces to two without an enclosing two-space level.</example>
        InconsistentIndentation = 3,

        /// <summary>
        /// The unsupported <c>&amp;attributes</c> syntax is used.
        /// </summary>
        /// <example><c>div&amp;attributes(attrs)</c>.</example>
        UnsupportedAndAttributes = 4,

        /// <summary>
        /// An embedded expression is missing its Pug delimiter or has an invalid template boundary.
        /// </summary>
        /// <example><c>p #{value</c> is missing its closing brace.</example>
        InvalidExpression = 5,

        /// <summary>
        /// An extends declaration is indented beneath another construct.
        /// </summary>
        /// <example><c>extends Base.pug</c> is indented beneath <c>div</c>.</example>
        ExtendsMustBeTopLevel = 6,

        /// <summary>
        /// A keyword is missing its required value.
        /// </summary>
        /// <example><c>if</c> appears without a condition.</example>
        MissingKeywordValue = 7,

        /// <summary>
        /// Mixin parameters contain unsupported declarations.
        /// </summary>
        /// <example><c>mixin list(ref string item)</c>.</example>
        InvalidMixinParameters = 8,

        /// <summary>
        /// An each loop has invalid variable declarations.
        /// </summary>
        /// <example><c>each () in items</c>.</example>
        InvalidEachVariableDeclarations = 9,

        /// <summary>
        /// An each loop is missing the in keyword after its variable declarations.
        /// </summary>
        /// <example><c>each (Item item) of items</c>.</example>
        MissingEachInKeyword = 10,

        /// <summary>
        /// A tag name contains more than one namespace separator.
        /// </summary>
        /// <example><c>svg:path:extra</c>.</example>
        MultipleTagNamespaceSeparators = 11,

        /// <summary>
        /// Text contains a lone carriage return.
        /// </summary>
        /// <example>A text line ends with <c>\r</c> instead of <c>\n</c> or <c>\r\n</c>.</example>
        UnsupportedLineEnding = 12,

        /// <summary>
        /// Unbuffered code does not contain any C# statements.
        /// </summary>
        /// <example><c>- // comment only</c>.</example>
        InvalidUnbufferedCode = 13,

        /// <summary>
        /// A token is not valid at its position in the template.
        /// </summary>
        /// <example><c>div#first#second</c> declares two element IDs.</example>
        UnexpectedToken = 14,

        /// <summary>
        /// A void element declares content.
        /// </summary>
        /// <example><c>br Text</c>.</example>
        VoidElementContent = 15,

        /// <summary>
        /// The requested entry template cannot be resolved.
        /// </summary>
        /// <example><c>Missing.pug</c> is requested as the entry template but is unavailable.</example>
        SourceResolutionFailed = 16,

        /// <summary>
        /// The parent template named by extends cannot be resolved.
        /// </summary>
        /// <example><c>extends Missing.pug</c> references an unavailable parent.</example>
        ExtendsSourceResolutionFailed = 17,

        /// <summary>
        /// An included source cannot be resolved.
        /// </summary>
        /// <example><c>include Missing.pug</c> references an unavailable source.</example>
        IncludeSourceResolutionFailed = 18,

        /// <summary>
        /// Template includes or inheritance form a reference cycle.
        /// </summary>
        /// <example><c>A.pug</c> includes <c>B.pug</c>, which includes <c>A.pug</c>.</example>
        CircularTemplateReference = 19,

        /// <summary>
        /// An inherited block declaration names a block absent from the parent.
        /// </summary>
        /// <example><c>block sidebar</c> targets a name the parent template does not declare.</example>
        UnknownBlock = 20,

        /// <summary>
        /// A block declaration appears where template inheritance is not available.
        /// </summary>
        /// <example>A standalone template declares <c>block content</c> without <c>extends</c>.</example>
        UnexpectedBlock = 21,

        /// <summary>
        /// An included template declares a doctype.
        /// </summary>
        /// <example>An included template contains <c>doctype html</c>.</example>
        UnexpectedIncludedDoctype = 22,

        /// <summary>
        /// An extends declaration is repeated or appears outside the template preamble.
        /// </summary>
        /// <example><c>extends Base.pug</c> appears after <c>p Hello</c>.</example>
        InvalidExtends = 23,

        /// <summary>
        /// An unbuffered statement uses <c>goto</c>, or a <c>break</c>, <c>continue</c> or <c>return</c>
        /// would transfer control outside the embedded C# code.
        /// </summary>
        /// <example><c>- break</c> inside a Pug <c>while</c> loop.</example>
        EscapingJump = 24,

        /// <summary>
        /// A rendered comment contains text that the document mode cannot represent.
        /// </summary>
        /// <example><c>// menu -- desktop</c> in a template with <c>doctype xml</c>.</example>
        InvalidComment = 25,

        /// <summary>
        /// A property exposed to the template has a ref-like type or returns by reference.
        /// </summary>
        /// <example>The <c>Span</c> property of <c>ReadOnlyMemory&lt;char&gt;</c> returns <c>ReadOnlySpan&lt;char&gt;</c>.</example>
        UnsupportedModelProperty = 26,

        /// <summary>
        /// A block operation would exceed the token limit for the inheritance chain.
        /// </summary>
        /// <example>Repeated <c>append content</c> operations each introduce another <c>block content</c>.</example>
        InheritanceExpansionLimitExceeded = 27,

        /// <summary>
        /// A static tag name is invalid. In <c>name</c> or <c>prefix:name</c>, each part must start
        /// with an ASCII letter or underscore. Only ASCII letters, digits, underscores, and hyphens may follow.
        /// </summary>
        /// <example>The local name in <c>svg:1path</c> starts with a digit. <c>svg:path1</c> is valid.</example>
        InvalidTagName = 28,

        /// <summary>
        /// A static attribute name contains a character that HTML forbids in attribute names.
        /// </summary>
        /// <example>The attribute name in <c>p("data key"="x")</c> contains a space.</example>
        InvalidAttributeName = 29,

        /// <summary>
        /// A source-generator declaration or its resolved template path is invalid.
        /// </summary>
        /// <example>An export name of <c>class</c> is a C# keyword.</example>
        InvalidDeclaration = 901,

        /// <summary>
        /// The source generator cannot read an entry template from AdditionalFiles.
        /// </summary>
        /// <example><c>Page.pug</c> is declared as an export but omitted from <c>AdditionalFiles</c>.</example>
        MissingInput = 902,

        /// <summary>
        /// Source-generator configuration is invalid.
        /// </summary>
        /// <example><c>MSBuildProjectDirectory</c> is missing or is not an absolute path.</example>
        InvalidConfiguration = 903,

        /// <summary>
        /// An export name conflicts with another export or its getter.
        /// </summary>
        /// <example>Two template declarations both export <c>Page</c>.</example>
        DuplicateExport = 904
    }

    /// <summary>
    /// Provides <see cref="DiagnosticCode"/> extensions for presenting diagnostics to template authors.
    /// </summary>
    public static class DiagnosticCodeExtensions
    {
        extension(DiagnosticCode self)
        {
            /// <summary>
            /// Returns the culture-independent identifier, such as <c>PUG005</c> or <c>PUG901</c>.
            /// </summary>
            public string ToCode() => string.Concat
            (
                "PUG",
                ((uint) self).ToString("D3", CultureInfo.InvariantCulture)
            );
        }
    }
}
