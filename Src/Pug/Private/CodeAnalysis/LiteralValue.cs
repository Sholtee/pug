/********************************************************************************
* LiteralValue.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.CodeAnalysis
{
    /// <summary>
    /// Represents a constant supported by the shared C# literal construction helpers.
    /// </summary>
    /// <remarks>
    /// The default value represents null. Standard implicit conversions apply before a value enters
    /// its selected case, so narrower numeric values use the corresponding supported numeric type.
    /// </remarks>
    internal readonly union LiteralValue(int, double, bool, string?, Enum);
}
