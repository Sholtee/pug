/********************************************************************************
* TextMode.cs                                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Parser
{
    /// <summary>
    /// Identifies the lexer text mode consumed by an output sequence.
    /// </summary>
    internal enum TextMode
    {
        Inline,
        InterpolatedTag,
        Pipeless
    }
}
