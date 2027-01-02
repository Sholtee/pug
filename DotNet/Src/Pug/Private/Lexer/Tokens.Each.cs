/********************************************************************************
* Tokens.Each.cs                                                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Represents an <c>each</c> token for iterating over a C# expression with <c>in</c>.
    /// </summary>
    /// <example><code><![CDATA[each (T item, int index) in items]]></code></example>
    internal sealed record EachToken : ExpressionToken
    {
        #region Private
        private const char
            c_openParen = '(',
            c_closeParent = ')';

        private const string
            c_keyword = "each",
            c_in = "in";

        private readonly record struct Declarations(CSharpSyntax<ParameterSyntax> Value, CSharpSyntax<ParameterSyntax>? Key, int TokenEnd);

        private static bool TryReadDeclarations(LexerState state, int start, out Declarations result)
        {
            result = default;
            SourceReader source = state.Source;

            if (source.Peek(start) is not c_openParen)
            {
                state.Diagnostics.AddLexerError
                (
                    DiagnosticCode.InvalidEachVariableDeclarations,
                    Resources.EachToken_InvalidVariableDeclarations,
                    source.GetLocation(start),
                    source.Document
                );
                return false;
            }

            ParameterListSyntax declarations = SyntaxFactory.ParseParameterList
            (
                // Read to the line boundary so Roslyn can find the matching close parenthesis when parameter types contain nested parentheses.
                source.ReadUntil(start, c_lineBreakCharacters).ToString(),
                offset: 0,
                options: state.ParseOptions,
                consumeFullText: false
            );

            bool valid = true;
            SyntaxToken close = declarations.CloseParenToken;
            foreach (RoslynDiagnostic diagnostic in declarations.GetDiagnostics())
            {
                int offset = diagnostic.Location.SourceSpan.Start;
                if
                (
                    diagnostic.Severity is not RoslynDiagnosticSeverity.Error ||
                    offset > close.Span.End ||
                    (offset == close.Span.End && !close.IsMissing)
                )
                    continue;

                state.Diagnostics.AddLexerError
                (
                    diagnostic,
                    source.GetLocation(start + offset),
                    source.Document
                );
                valid = false;
            }

            if (!valid)
                return false;

            SeparatedSyntaxList<ParameterSyntax> parameters = declarations.Parameters;
            if
            (
                parameters.Count is not (1 or 2) || parameters.Any
                (
                    static parameter => parameter is
                        // ([Attribute] int item)
                        { AttributeLists.Count: > 0 } or
                        // (ref int item)
                        { Modifiers.Count: > 0 } or
                        // (var item)
                        { Type: null or IdentifierNameSyntax { Identifier.Text: "var" } } or
                        // (int item = 0)
                        { Default: not null }
                )
            )
            {
                state.Diagnostics.AddLexerError
                (
                    DiagnosticCode.InvalidEachVariableDeclarations,
                    Resources.EachToken_InvalidVariableDeclarations,
                    source.GetLocation(start + declarations.OpenParenToken.SpanStart),
                    source.Document
                );
                return false;
            }

            result = new Declarations
            (
                new CSharpSyntax<ParameterSyntax>(source, start, parameters[0]),
                parameters.Count is 2 ? new CSharpSyntax<ParameterSyntax>(source, start, parameters[1]) : null,
                start + close.Span.End
            );
            return true;
        }
        #endregion

        /// <summary>
        /// Gets the explicitly typed value declaration.
        /// </summary>
        public required CSharpSyntax<ParameterSyntax> Value { get; init; }

        /// <summary>
        /// Gets the optional, explicitly typed key or index declaration.
        /// </summary>
        public required CSharpSyntax<ParameterSyntax>? Key { get; init; }

        public static TokenizationResult TryTokenize(LexerState state, out EachToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            int offset = 0;

            if (!TryReadNext(out ReadOnlySpan<char> keyword) || !(keyword.Equals(c_keyword, StringComparison.Ordinal) || keyword.Equals("for", StringComparison.Ordinal)))
                return TokenizationResult.NoMatch;

            SkipInlineWhitespaces();

            if (!TryReadDeclarations(state, offset, out Declarations declarations))
                return TokenizationResult.Error;

            offset = declarations.TokenEnd;
            SkipInlineWhitespaces();

            // TryReadNext() may modify the offset
            int keywordStart = offset;

            if (!TryReadNext(out keyword) || !keyword.Equals(c_in, StringComparison.Ordinal))
            {
                state.Diagnostics.AddLexerError
                (
                    DiagnosticCode.MissingEachInKeyword,
                    Resources.EachToken_MissingInKeyword,
                    source.GetLocation(keywordStart),
                    source.Document
                );
                return TokenizationResult.Error;
            }

            SkipInlineWhitespaces();

            ExpressionResult result = ReadBlockExpression(state, offset);

            token = new EachToken
            {
                Value = declarations.Value,
                Key = declarations.Key,
                Expression = result.Expression,
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(result.TokenEnd)
                ),
            };

            return TokenizationResult.Matched;

            bool TryReadNext(out ReadOnlySpan<char> value)
            {
                value = source.ReadUntil(offset, c_whitespaceCharacters);
                if (value.IsEmpty)
                    return false;

                offset += value.Length;
                return true;
            }

            void SkipInlineWhitespaces() => offset += source.Skip(offset, c_inlineWhitespaceCharacters);
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write($"{c_keyword} {c_openParen}");
            output.Write(Value.ToFullString());

            if (Key is { } key)
            {
                output.Write(", ");
                output.Write(key.ToFullString());
            }

            output.Write($"{c_closeParent} {c_in} ");
            output.Write(Expression.Syntax.ToFullString());
        }
    }
}
