/********************************************************************************
* Tokens.cs                                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Base type for tokens emitted by the Pug lexer.
    /// </summary>
    internal abstract record Token
    {
        /// <summary>
        /// Gets the inclusive source location where the token begins.
        /// </summary>
        public required Location Start { get; init; }

        /// <summary>
        /// Gets the exclusive source location where the token ends.
        /// </summary>
        public required Location End { get; init; }

        protected static bool TryTokenizePlaceholder(SourceReader source, out Token? token)
        {
            _ = source;

            token = null;
            return false;
        }
    }

    /// <summary>
    /// Base type for lexer tokens that carry a typed value.
    /// </summary>
    /// <typeparam name="TValue">The token value type.</typeparam>
    internal abstract record ValueToken<TValue> : Token
    {
        /// <summary>
        /// Gets the value captured by the token.
        /// </summary>
        public required TValue Value { get; init; }
    }

    /// <summary>
    /// Base type for value tokens that may write their value to the rendered output.
    /// </summary>
    /// <typeparam name="TValue">The rendered value type.</typeparam>
    internal abstract record RenderedValueToken<TValue> : ValueToken<TValue>
    {
        /// <summary>
        /// Gets a value indicating whether the token writes content to the rendered output.
        /// </summary>
        public required bool IsRendered { get; init; }
    }

    /// <summary>
    /// Base type for renderable value tokens whose value has escaping semantics.
    /// </summary>
    /// <typeparam name="TValue">The rendered value type.</typeparam>
    internal abstract record RenderedValueTokenEx<TValue> : RenderedValueToken<TValue>
    {
        /// <summary>
        /// Gets a value indicating whether the rendered value must be HTML-escaped.
        /// </summary>
        public required bool MustEscape { get; init; }
    }

    /// <summary>
    /// Base type for value tokens that can declare or pass C# arguments.
    /// </summary>
    /// <typeparam name="TValue">The token value type.</typeparam>
    internal abstract record ArgumentsToken<TValue> : ValueToken<TValue>
    {
        /// <summary>
        /// Gets the comma-separated C# arguments, or <see langword="null" /> when none were provided.
        /// </summary>
        public required string? Arguments { get; init; }
    }

    /// <summary>
    /// Base type for iteration tokens that bind a variable and evaluate a C# expression.
    /// </summary>
    /// <typeparam name="TValue">The iteration binding value type.</typeparam>
    internal abstract record IterationToken<TValue> : ValueToken<TValue>
    {
        /// <summary>
        /// Gets the C# expression that produces the values being iterated.
        /// </summary>
        public required string Expression { get; init; }
    }
}
