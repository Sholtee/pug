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

        protected static TokenizationResult TryTokenizePlaceholder(SourceReader source)
        {
            _ = source;

            return TokenizationFailure.Instance;
        }
    }

    /// <summary>
    /// Base type for lexer tokens that carry a typed value.
    /// </summary>
    internal abstract record ValueToken : Token
    {
        protected const string
            SignificantNameCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_",
            InsignificantNameCharacters = "0123456789-",
            WordCharacters = SignificantNameCharacters + "0123456789",
            NameCharacters = SignificantNameCharacters + InsignificantNameCharacters;

        /// <summary>
        /// Gets the value captured by the token.
        /// </summary>
        public required string Value { get; init; }
    }

    /// <summary>
    /// Base type for value tokens that may write their value to the rendered output.
    /// </summary>
    internal abstract record RenderedValueToken : ValueToken
    {
        /// <summary>
        /// Gets a value indicating whether the token writes content to the rendered output.
        /// </summary>
        public bool IsRendered { get; init; }

        /// <summary>
        /// Gets a value indicating whether the rendered value must be HTML-escaped.
        /// </summary>
        public bool MustEscape { get; init; }
    }

    /// <summary>
    /// Base type for value tokens that can declare or pass C# arguments.
    /// </summary>
    internal abstract record ArgumentsToken : ValueToken
    {
        /// <summary>
        /// Gets the comma-separated C# arguments, or <see langword="null" /> when none were provided.
        /// </summary>
        public required string? Arguments { get; init; }
    }
}
