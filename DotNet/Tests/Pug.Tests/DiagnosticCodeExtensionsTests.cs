/********************************************************************************
* DiagnosticCodeExtensionsTests.cs                                              *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Linq;
using System.Reflection;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class DiagnosticCodeExtensionsTests
    {
        [TestCase(DiagnosticCode.InvalidDeclaration, "PUG901")]
        [TestCase(DiagnosticCode.MissingInput, "PUG902")]
        [TestCase(DiagnosticCode.InvalidConfiguration, "PUG903")]
        [TestCase(DiagnosticCode.DuplicateExport, "PUG904")]
        [TestCase(DiagnosticCode.ExpectedToken, "PUG001")]
        [TestCase(DiagnosticCode.MixedIndentation, "PUG002")]
        [TestCase(DiagnosticCode.InconsistentIndentation, "PUG003")]
        [TestCase(DiagnosticCode.UnsupportedAndAttributes, "PUG004")]
        [TestCase(DiagnosticCode.InvalidExpression, "PUG005")]
        [TestCase(DiagnosticCode.ExtendsMustBeTopLevel, "PUG006")]
        [TestCase(DiagnosticCode.MissingKeywordValue, "PUG007")]
        [TestCase(DiagnosticCode.InvalidMixinParameters, "PUG008")]
        [TestCase(DiagnosticCode.InvalidEachVariableDeclarations, "PUG009")]
        [TestCase(DiagnosticCode.MissingEachInKeyword, "PUG010")]
        [TestCase(DiagnosticCode.MultipleTagNamespaceSeparators, "PUG011")]
        [TestCase(DiagnosticCode.UnsupportedLineEnding, "PUG012")]
        [TestCase(DiagnosticCode.InvalidUnbufferedCode, "PUG013")]
        [TestCase(DiagnosticCode.UnexpectedToken, "PUG014")]
        [TestCase(DiagnosticCode.VoidElementContent, "PUG015")]
        [TestCase(DiagnosticCode.SourceResolutionFailed, "PUG016")]
        [TestCase(DiagnosticCode.ExtendsSourceResolutionFailed, "PUG017")]
        [TestCase(DiagnosticCode.IncludeSourceResolutionFailed, "PUG018")]
        [TestCase(DiagnosticCode.CircularTemplateReference, "PUG019")]
        [TestCase(DiagnosticCode.UnknownBlock, "PUG020")]
        [TestCase(DiagnosticCode.UnexpectedBlock, "PUG021")]
        [TestCase(DiagnosticCode.UnexpectedIncludedDoctype, "PUG022")]
        [TestCase(DiagnosticCode.InvalidExtends, "PUG023")]
        [TestCase(DiagnosticCode.EscapingJump, "PUG024")]
        [TestCase(DiagnosticCode.InvalidComment, "PUG025")]
        [TestCase(DiagnosticCode.InheritanceExpansionLimitExceeded, "PUG027")]
        [TestCase(DiagnosticCode.InvalidTagName, "PUG028")]
        [TestCase(DiagnosticCode.InvalidAttributeName, "PUG029")]
        [SetCulture("ar-SA")]
        public static void ToCode_ShouldReturnStableIdentifier(DiagnosticCode code, string expected)
        {
            Assert.That(code.ToCode(), Is.EqualTo(expected));
        }

        [Test]
        public static void DiagnosticCode_ShouldHaveUniqueNumericValues()
        {
            Assert.That
            (
                typeof(DiagnosticCode)
                    .GetFields(BindingFlags.Public | BindingFlags.Static)
                    .Select
                    (
                        member => member.GetRawConstantValue()
                    ),
                Is.Unique
            );
        }
    }
}
