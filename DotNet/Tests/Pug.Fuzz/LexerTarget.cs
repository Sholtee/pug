/********************************************************************************
* LexerTarget.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Fuzz
{
    using CodeAnalysis;
    using Lexer;

    /// <summary>
    /// Checks that tokenization balances indentation and ends with exactly one end-of-source token.
    /// </summary>
    internal static class LexerTarget
    {
        public static void Run(string input)
        {
            using SourceReader source = new
            (
                new StringReader(input)
            );
            Lexer lexer = new(CSharpParseOptions.Latest);
            DiagnosticBag diagnostics = [];
            int depth = 0;
            bool ended = false;

            foreach (Token token in lexer.Tokenize(source, diagnostics))
            {
                if (ended)
                    throw new InvalidOperationException("Lexer emitted a token after the end-of-source token.");

                switch (token)
                {
                    case IndentToken:
                        depth++;
                        break;
                    case OutdentToken:
                        if (depth == 0)
                            throw new InvalidOperationException("Lexer emitted an outdent at indentation depth 0.");

                        depth--;
                        break;
                    case EosToken:
                        ended = true;
                        break;
                }
            }

            if (!ended)
                throw new InvalidOperationException("Lexer emitted no end-of-source token.");

            if (depth != 0)
                throw new InvalidOperationException($"Lexer ended at indentation depth {depth} (expected 0).");
        }
    }
}
