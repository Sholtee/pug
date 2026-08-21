/********************************************************************************
* TokenCursor.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Provides single-token lookahead over a composed template token stream.
    /// </summary>
    internal sealed class TokenCursor(IEnumerator<Token> source)
    {
        private readonly IEnumerator<Token> _source = source;
        private Token? _current;

        /// <summary>
        /// Gets the token at the current position.
        /// </summary>
        public Token Current => _current!;

        /// <summary>
        /// Gets a value indicating whether the cursor is positioned on a token.
        /// </summary>
        public bool HasCurrent => _current is not null;

        /// <summary>
        /// Gets the previously consumed token, if any.
        /// </summary>
        public Token? Previous { get; private set; }

        /// <summary>
        /// Returns the current token and advances to the next one.
        /// </summary>
        public Token Consume()
        {
            Token result = Current;

            MoveNext();

            return result;
        }

        /// <summary>
        /// Returns the current token as the requested type and advances to the next one.
        /// </summary>
        public TToken Consume<TToken>() where TToken : Token => (TToken) Consume();

        /// <summary>
        /// Advances to the next token.
        /// </summary>
        public bool MoveNext()
        {
            if (_current is not null)
                Previous = _current;

            if (!_source.MoveNext())
            {
                _current = null;
                return false;
            }

            _current = _source.Current;
            return true;
        }

        /// <summary>
        /// Consumes the current token when it has the requested type.
        /// </summary>
        public bool TryConsume<TToken>(out TToken token) where TToken : Token
        {
            if (_current is not TToken current)
            {
                token = null!;
                return false;
            }

            token = current;
            MoveNext();
            return true;
        }
    }
}
