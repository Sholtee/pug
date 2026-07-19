/********************************************************************************
* Tokens.ExpressionToken.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Base type for value tokens that read C# expressions.
    /// </summary>
    internal abstract record ExpressionToken : ValueToken
    {
        #region Private
        /// <summary>
        /// Recognizes a non-empty C# identifier or dot-separated member-access prefix, together with its surrounding horizontal whitespace.
        /// </summary>
        private static bool TryReadSimpleExpression(ReadOnlySpan<char> input, out int expressionStart, out int expressionEnd, out int fullEnd)
        {
            const string c_spaces = " \t";

            expressionStart = expressionEnd = fullEnd = input.Length - input.TrimStart(c_spaces).Length;

            if (expressionStart == input.Length)
                return false;

            while (expressionEnd < input.Length)
            {
                if (!SyntaxFacts.IsIdentifierStartCharacter(input[expressionEnd]))
                    return false;

                expressionEnd++;
                while (expressionEnd < input.Length && SyntaxFacts.IsIdentifierPartCharacter(input[expressionEnd]))
                    expressionEnd++;

                if (expressionEnd >= input.Length || input[expressionEnd] is not '.')
                    break;

                expressionEnd++;
                if (expressionEnd >= input.Length)
                    return false;
            }

            ReadOnlySpan<char> remaining = input[expressionEnd..];
            fullEnd = input.Length - remaining.TrimStart(c_spaces).Length;

            return true;
        }

        private static ExpressionSyntax ParseExpression(SourceReader source, int start, string input, bool consumeFullText, int? fallbackErrorOffset = null)
        {
            ExpressionSyntax node = SyntaxFactory.ParseExpression(
                input,
                offset: 0,
                options: CSharpParseOptions.Default,
                consumeFullText);

            Diagnostic? diagnostic = node.GetDiagnostics().FirstOrDefault(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

            if (node.IsMissing || diagnostic is not null)
            {
                // Roslyn reports positions relative to input. A missing expression has no useful
                // diagnostic span, so point at its first non-whitespace position. Some diagnostics
                // start at zero even when the simple scanner found a valid prefix; in that case,
                // fallbackErrorOffset points just after that prefix. Adding start below converts the
                // selected input-relative offset to an offset in the SourceReader.
                int errorOffset = node.IsMissing
                    ? input.Length - input.AsSpan().TrimStart(" \t").Length
                    : diagnostic!.Location.SourceSpan.Start;

                if (errorOffset is 0 && fallbackErrorOffset is int fallback)
                    errorOffset = fallback;

                throw new LexerException
                (
                    Resources.ValueToken_InvalidExpression,
                    source.GetLocation(start + errorOffset)
                );
            }

            return node;
        }
        #endregion

        /// <summary>
        /// Reads a C# expression from the current line.
        /// </summary>
        /// <param name="source">The source reader to inspect.</param>
        /// <param name="start">The offset where the expression starts.</param>
        /// <param name="tokenEnd">The source-relative offset immediately after the parsed expression.</param>
        /// <param name="consumeFullText">Whether all text before the line boundary must belong to the expression.</param>
        /// <returns>The parsed expression text.</returns>
        /// <remarks>Expressions cannot contain line breaks.</remarks>
#if DEBUG
        internal
#endif
        protected static string ReadExpression(SourceReader source, int start, out int tokenEnd, bool consumeFullText = false)
        {
            ReadOnlySpan<char> input = source.ReadUntil(start, "\r\n");

            // Input                                  Current path
            // ---------------------------------------------------------
            // attr=model.IsAdmin)                    Fast
            // attr=model.IsAdmin, next=x             Fast
            // attr=model.IsAdmin next=x              Roslyn fallback
            // attr=controller.getIsAdmin()           Roslyn fallback
            // attr=await task                        Roslyn fallback
            // Whole-line if model.IsAdmin            Fast
            bool hasSimpleExpression = TryReadSimpleExpression(input, out int expressionStart, out int expressionEnd, out int fullEnd);

            if (hasSimpleExpression &&
                (consumeFullText
                    ? fullEnd == input.Length
                    : fullEnd == input.Length || input[fullEnd] is ',' or ')'))
            {
                if (consumeFullText)
                {
                    tokenEnd = start + input.Length;
                    return input.ToString();
                }

                tokenEnd = start + expressionEnd;

                return input[expressionStart..expressionEnd].ToString();
            }

            string parsedInput = input.ToString();
            ExpressionSyntax node = ParseExpression
            (
                source,
                start,
                parsedInput,
                consumeFullText,
                hasSimpleExpression ? fullEnd : null
            );

            int parsedExpressionStart = consumeFullText ? node.FullSpan.Start : node.Span.Start;

            ReadOnlySpan<char> expression = input[parsedExpressionStart..node.FullSpan.End];

            if (!consumeFullText)
                expression = expression.TrimEnd(" \t");

            tokenEnd = start + parsedExpressionStart + expression.Length;

            return parsedExpressionStart is 0 && expression.Length == parsedInput.Length
                ? parsedInput
                : expression.ToString();
        }

        /// <summary>
        /// Reads a C# expression followed by the expected terminator from the current line.
        /// </summary>
        /// <param name="source">The source reader to inspect.</param>
        /// <param name="start">The offset where the expression starts.</param>
        /// <param name="terminator">The character that must immediately follow the expression and its trivia.</param>
        /// <param name="tokenEnd">The source-relative offset immediately after the terminator.</param>
        /// <returns>The parsed expression text, including its leading and trailing trivia.</returns>
#if DEBUG
        internal
#endif
        protected static string ReadExpression(SourceReader source, int start, char terminator, out int tokenEnd)
        {
            ReadOnlySpan<char> input = source.ReadUntil(start, "\r\n");

            // Input                                  Current path
            // ---------------------------------------------------------
            // #{model.IsAdmin}                       Fast
            // #{controller.getIsAdmin()}             Roslyn fallback
            // #{await task}                          Roslyn fallback
            bool hasSimpleExpression = TryReadSimpleExpression(input, out _, out _, out int fullEnd);

            if (hasSimpleExpression && fullEnd < input.Length && input[fullEnd] == terminator)
            {
                tokenEnd = start + fullEnd + 1;
                return input[..fullEnd].ToString();
            }

            string parsedInput = input.ToString();
            ExpressionSyntax node = ParseExpression
            (
                source,
                start,
                parsedInput,
                consumeFullText: false,
                hasSimpleExpression ? fullEnd : null
            );

            int expressionEnd = node.FullSpan.End;
            if (source.Peek(start + expressionEnd) != terminator)
                throw new LexerException(Resources.ValueToken_InvalidExpression, source.GetLocation(start + expressionEnd));

            tokenEnd = start + expressionEnd + 1;

            return parsedInput[..expressionEnd];
        }
    }
}
