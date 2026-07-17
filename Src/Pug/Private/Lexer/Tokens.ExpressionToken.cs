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
        /// <summary>
        /// Recognizes a non-empty C# identifier or dot-separated member-access prefix, together with its surrounding horizontal whitespace.
        /// </summary>
        private static bool TryReadSimpleExpression(ReadOnlySpan<char> input, out int expressionStart, out int expressionEnd, out int fullEnd)
        {
            const string spaces = " \t";

            expressionStart = expressionEnd = fullEnd = input.Length - input.TrimStart(spaces).Length;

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
            fullEnd = input.Length - remaining.TrimStart(spaces).Length;

            return true;
        }

        private static ExpressionSyntax ParseExpression(string input, bool consumeFullText)
        {
            ExpressionSyntax node = SyntaxFactory.ParseExpression(
                input,
                offset: 0,
                options: CSharpParseOptions.Default,
                consumeFullText);

            if (node.IsMissing || node.GetDiagnostics().Any(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
                throw new InvalidOperationException(Resources.ValueToken_InvalidExpression);

            return node;
        }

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
            // controller.getIsAdmin()                Roslyn fallback
            // attr=await task                        Roslyn fallback
            // Whole-line if model.IsAdmin            Fast
            if (TryReadSimpleExpression(input, out int expressionStart, out int expressionEnd, out int fullEnd) &&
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
            ExpressionSyntax node = ParseExpression(parsedInput, consumeFullText);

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
            if (TryReadSimpleExpression(input, out _, out _, out int fullEnd) &&
                fullEnd < input.Length &&
                input[fullEnd] == terminator)
            {
                tokenEnd = start + fullEnd + 1;
                return input[..fullEnd].ToString();
            }

            string parsedInput = input.ToString();
            ExpressionSyntax node = ParseExpression(parsedInput, consumeFullText: false);

            int expressionEnd = node.FullSpan.End;
            if (source.Peek(start + expressionEnd) != terminator)
                throw new InvalidOperationException(Resources.ValueToken_InvalidExpression);

            tokenEnd = start + expressionEnd + 1;

            return parsedInput[..expressionEnd];
        }
    }
}
