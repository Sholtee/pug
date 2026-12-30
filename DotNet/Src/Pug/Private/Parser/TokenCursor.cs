/********************************************************************************
* TokenCursor.cs                                                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;

namespace Pug.Parser
{
    using Lexer;
    using Properties;

    /// <summary>
    /// Provides single-token lookahead over a composed template token stream.
    /// </summary>
    internal sealed class TokenCursor(IEnumerable<Token> source, CancellationToken cancellationToken = default) : IDisposable
    {
        private readonly IEnumerator<Token> _tokens = source.GetEnumerator();

        /// <summary>Gets the current token index for recovery checkpoints.</summary>
        public int Position { get; private set; } = -1;

        /// <summary>Gets the structural depth before the current token.</summary>
        public int Depth { get; private set; }

        /// <summary>Gets whether the previous token established a statement boundary.</summary>
        public bool AtStatementStart => Previous is null or NewlineToken or IndentToken or OutdentToken;

        /// <summary>
        /// Gets the token at the current position, or <see langword="null"/> when the cursor is not positioned on a token.
        /// </summary>
        public Token? Current { get; private set; }

        /// <summary>
        /// Gets a value indicating whether the cursor is positioned on a token.
        /// </summary>
        [MemberNotNullWhen(true, nameof(Current))]
        public bool HasCurrent => Current is not null;

        /// <summary>
        /// Gets the previously consumed token, if any.
        /// </summary>
        public Token? Previous { get; private set; }

        /// <summary>
        /// Returns the current token and advances to the next one.
        /// </summary>
        /// <exception cref="InvalidOperationException">The cursor is not positioned on a token.</exception>
        public Token Consume() => Consume<Token>();

        /// <summary>
        /// Returns the current token as the requested type and advances to the next one.
        /// </summary>
        /// <exception cref="InvalidOperationException">The cursor is not positioned on a token of the requested type.</exception>
        public TToken Consume<TToken>() where TToken : Token
        {
            if (!TryConsume(out TToken? result))
                throw new InvalidOperationException(Resources.TokenCursor_CannotConsumeCurrentToken);

            return result;
        }

        /// <summary>
        /// Advances to the next token.
        /// </summary>
        public bool MoveNext()
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (Current is not null)
            {
                Previous = Current;
                if (Current is IndentToken)
                    Depth++;
                else if (Current is OutdentToken)
                    Depth--;
            }

            if (!_tokens.MoveNext())
            {
                Current = null;
                return false;
            }

            Current = _tokens.Current;
            Position++;
            return true;
        }

        /// <summary>
        /// Consumes the current token when it has the requested type.
        /// </summary>
        public bool TryConsume<TToken>([NotNullWhen(true)] out TToken? token) where TToken : Token
        {
            if (Current is not TToken current)
            {
                token = null;
                return false;
            }

            token = current;
            MoveNext();
            return true;
        }

        /// <inheritdoc/>
        public void Dispose() => _tokens.Dispose();
    }
}
