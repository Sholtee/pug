/********************************************************************************
* BranchKind.cs                                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

namespace Pug.Parser
{
    /// <summary>
    /// Alternatives that can continue an inline statement.
    /// </summary>
    [Flags]
    internal enum BranchKind
    {
        None = 0,
        Else = 1 << 0,
        ElseIf = 1 << 1
    }
}
