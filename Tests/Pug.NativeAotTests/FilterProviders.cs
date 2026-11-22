/********************************************************************************
* FilterProviders.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;

namespace Pug.NativeAotTests
{
    // Leave construction to reflection so the Native AOT test exercises constructor preservation.
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "Filter provider activation requires public provider types.")]
    public sealed class RegisteredFilterProvider : IFilterProvider
    {
        public IReadOnlyDictionary<string, AsyncFilterDelegate> Filters { get; } = new Dictionary<string, AsyncFilterDelegate>
        {
            ["heading"] = static request => new ValueTask<string>
            (
                $"<h2>{request.Content.Trim()}</h2>"
            )
        };
    }
}
