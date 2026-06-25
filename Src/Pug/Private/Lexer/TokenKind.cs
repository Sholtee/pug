/********************************************************************************
* TokenKind.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Identifies lexer token categories without requiring runtime token type inspection.
    /// </summary>
    internal enum TokenKind
    {
        AndAttributes,
        Attribute,
        Block,
        BlockCode,
        Call,
        Case,
        Class,
        Code,
        CodeStatement,
        Colon,
        Comment,
        Default,
        Doctype,
        Dot,
        Each,
        EachOf,
        Else,
        ElseIf,
        EndAttributes,
        EndPipelessText,
        EndPugInterpolation,
        Eos,
        Extends,
        Filter,
        Id,
        If,
        Include,
        Indent,
        InterpolatedCode,
        Interpolation,
        Mixin,
        MixinBlock,
        Newline,
        Outdent,
        Path,
        Slash,
        StartAttributes,
        StartPipelessText,
        StartPugInterpolation,
        Tag,
        Text,
        TextHtml,
        When,
        While,
        Yield
    }
}
