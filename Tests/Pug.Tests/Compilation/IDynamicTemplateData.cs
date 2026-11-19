/********************************************************************************
* IDynamicTemplateData.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

#pragma warning disable CA1515 // Generated assemblies and Moq reference this public model contract.

namespace Pug.Compilation.Tests
{
    public interface IDynamicTemplateData
    {
        dynamic Data { get; }

        object StaticData { get; }

        IReadOnlyList<dynamic> Items { get; }
    }
}
