/********************************************************************************
* IndentationContext.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Lexer
{
    /// <summary>
    /// Holds indentation state for one lexer run.
    /// </summary>
    internal sealed class IndentationContext
    {
        private readonly List<int> _indentStack = [0];

        /// <summary>
        /// Gets or sets the indentation character established for the current lexer run.
        /// </summary>
        public char? IndentCharacter { get; set; }

        /// <summary>
        /// Gets the active indentation width at the top of the indentation stack.
        /// </summary>
        public int CurrentIndent => _indentStack[^1];

        /// <summary>
        /// Gets the indentation width below the current stack top, or <c>0</c> when the root level is next.
        /// </summary>
        public int NextIndent => _indentStack.Count > 1 ? _indentStack[^2] : 0;

        /// <summary>
        /// Determines whether an indentation width belongs to an active block.
        /// </summary>
        /// <param name="indents">The indentation width to inspect.</param>
        public bool ContainsIndent(int indents) => _indentStack.Contains(indents);

        /// <summary>
        /// Gets the active indentation widths surrounding an unrecognized outdent width.
        /// </summary>
        /// <param name="indents">An unrecognized indentation width below the current width.</param>
        public (int Lower, int Upper) GetIndentBounds(int indents)
        {
            int upperIndex = ~_indentStack.BinarySearch(indents);
            return (_indentStack[upperIndex - 1], _indentStack[upperIndex]);
        }

        /// <summary>
        /// Pushes a new indentation width onto the stack.
        /// </summary>
        /// <param name="indents">The indentation width for the nested block.</param>
        public void PushIndent(int indents) => _indentStack.Add(indents);

        /// <summary>
        /// Removes the current indentation width from the stack.
        /// </summary>
        public void PopIndent() => _indentStack.RemoveAt(_indentStack.Count - 1);
    }
}
