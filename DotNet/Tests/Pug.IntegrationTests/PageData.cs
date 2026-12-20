/********************************************************************************
* PageData.cs                                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Diagnostics.CodeAnalysis;

namespace Pug.IntegrationTests
{
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "The public generated template catalog exposes this model.")]
    public sealed class PageData
    {
        public string Name { get; set; } = string.Empty;
    }
}
