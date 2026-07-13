/********************************************************************************
* LexerState.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Holds mutable state for one lexer run.
    /// </summary>
    internal sealed class LexerState(SourceReader source)
    {
        /// <summary>
        /// Gets the source being tokenized.
        /// </summary>
        public SourceReader Source { get; } = source;

        /// <summary>
        /// Gets indentation-specific state for the current lexer run.
        /// </summary>
        public IndentationContext Indentation { get; } = new();

        /// <summary>
        /// Gets or sets state owned by the active lexer mode.
        /// </summary>
        public object? ModeState { get; set; }
    }
}
