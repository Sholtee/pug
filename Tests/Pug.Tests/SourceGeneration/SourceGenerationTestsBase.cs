/********************************************************************************
* SourceGenerationTestsBase.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Linq;

using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    using Properties;

    internal abstract class SourceGenerationTestsBase
    {
        protected static Diagnostic AssertDiagnostic(IHasDiagnostics value, string id, string message)
        {
            Diagnostic diagnostic = value.Diagnostics!.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(value.IsValid, Is.False);
                    Assert.That(diagnostic.Id, Is.EqualTo(id));
                    Assert.That(diagnostic.GetMessage(Resources.Culture), Is.EqualTo(message));
                }
            );

            return diagnostic;
        }

        protected static Diagnostic AssertDiagnostic(IHasDiagnostics value, string id, string message, Location expectedLocation)
        {
            Diagnostic diagnostic = AssertDiagnostic(value, id, message);

            Assert.That(diagnostic.Location, Is.EqualTo(expectedLocation));

            return diagnostic;
        }
    }
}
