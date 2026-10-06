/********************************************************************************
* CompositionResultTests.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Runtime.CompilerServices;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Exceptions;

    [TestFixture]
    internal sealed class CompositionResultTests
    {
        #region Private
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowCompositionError() => throw new SourceException("Composition failed", new SourceLocation(2, 3), new SourceDocument("Entry.pug"));

        private static SourceException CaptureCompositionError() => Assert.Throws<SourceException>(ThrowCompositionError)!;
        #endregion

        [Test]
        public static void Constructor_SuccessShouldExposeTemplateAndDependencies()
        {
            ComposedTemplate template = new([], []);
            TemplateReference[] dependencies = [new(new SourceDocument("Entry.pug", "Entry.pug"))];

            CompositionResult result = new(template, null, dependencies);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.True);
                    Assert.That(result.Exception, Is.Null);
                    Assert.That(result.Template.Tokens, Is.SameAs(template.Tokens));
                    Assert.That(result.Template.Usings, Is.SameAs(template.Usings));
                    Assert.That(result.Dependencies, Is.SameAs(dependencies));
                }
            );
        }

        [Test]
        public static void Constructor_FailureShouldRetainExceptionAndDependencies()
        {
            SourceException exception = CaptureCompositionError();
            TemplateReference[] dependencies = [new(new SourceDocument("Missing.pug", "Missing.pug"))];

            CompositionResult result = new(null, exception, dependencies);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Exception, Is.SameAs(exception));
                    Assert.That(result.Dependencies, Is.SameAs(dependencies));
                }
            );
        }

        [Test]
        public static void Template_FailureShouldRethrowOriginalExceptionAndPreserveThrowSite()
        {
            SourceException exception = CaptureCompositionError();
            CompositionResult result = new(null, exception, []);

            SourceException thrown = Assert.Throws<SourceException>(() => _ = result.Template)!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(thrown, Is.SameAs(exception));
                    Assert.That(thrown.StackTrace, Does.Contain(nameof(ThrowCompositionError)));
                }
            );
        }
    }
}
