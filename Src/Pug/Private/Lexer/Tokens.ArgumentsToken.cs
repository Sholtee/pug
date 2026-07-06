/********************************************************************************
* Tokens.ArgumentsToken.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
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
