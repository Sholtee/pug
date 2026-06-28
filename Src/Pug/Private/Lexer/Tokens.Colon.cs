/********************************************************************************
* Tokens.Colon.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>:</c> token used by inline tag nesting.
    /// </summary>
    /// <example><code><![CDATA[p: strong Name]]></code></example>
    internal sealed record ColonToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token)
        {
            token = null;

            if (source.Peek(0) != ':')
                return false;

            int spaces = source.Skip(1, " ");

            if (spaces is 0)
                return false;

            token = new ColonToken
            {
                Start = source.Location,
                End = source.Commit(1 + spaces)
            };

            return true;
        }
    }
}
