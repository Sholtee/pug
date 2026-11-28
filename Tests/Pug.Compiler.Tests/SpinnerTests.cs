/********************************************************************************
* SpinnerTests.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Compiler.Tests
{
    [TestFixture]
    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "NUnit constructs the fixture.")]
    internal sealed class SpinnerTests
    {
        [TestCase(true, Spinner.SuccessMarker)]
        [TestCase(false, Spinner.FailureMarker)]
        public async Task DisposeAsync_ShouldReplaceProgressWithTheFinalStatus(bool success, char marker)
        {
            using StringWriter output = new(CultureInfo.InvariantCulture);
            Spinner spinner = new("Working", output, animate: true) { Success = success };

            await spinner.DisposeAsync().ConfigureAwait(false);

            Assert.That(output.ToString(), Does.Contain(" Working\r").And.EndWith($"\r{marker} Working{output.NewLine}"));
        }

        [TestCase(true, Spinner.SuccessMarker)]
        [TestCase(false, Spinner.FailureMarker)]
        public async Task DisposeAsync_ShouldWriteOneStatusLineWhenAnimationIsDisabled(bool success, char marker)
        {
            using StringWriter output = new(CultureInfo.InvariantCulture);
            Spinner spinner = new("Working", output, animate: false) { Success = success };

            await spinner.DisposeAsync().ConfigureAwait(false);

            Assert.That(output.ToString(), Is.EqualTo($"{marker} Working{output.NewLine}"));
        }
    }
}
