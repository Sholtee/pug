/********************************************************************************
* Tokens.Each.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>each</c> token for iterating over a C# expression with <c>in</c>.
    /// </summary>
    /// <example><code><![CDATA[each item, index in items]]></code></example>
    internal sealed record EachToken : IterationToken<string>
    {
        /// <summary>
        /// Gets the optional key or index binding.
        /// </summary>
        public required string? Key { get; init; }

        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
