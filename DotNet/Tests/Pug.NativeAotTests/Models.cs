/********************************************************************************
* Models.cs                                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Pug.NativeAotTests
{
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "The public generated template catalog exposes this model.")]
    public readonly record struct Inventory(IReadOnlyList<string> Items, IReadOnlyDictionary<string, int> Stock);
}
