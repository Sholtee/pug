/********************************************************************************
* CompilationOptionsTests.cs                                                    *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Reflection;

using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    [TestFixture]
    internal static class CompilationOptionsTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public static void References_ShouldDefaultToAnEmptyCollection(bool sharedDefault)
        {
            CompilationOptions options = sharedDefault ? CompilationOptions.Default : new CompilationOptions();

            Assert.That(options.References, Is.Empty);
        }

        [Test]
        public static void References_ShouldRejectNullDuringInitialization()
        {
            Assert.Throws<ArgumentNullException>
            (
                () => new CompilationOptions
                {
                    References = null!
                }
            );
        }

        [Test]
        public static void References_ShouldSnapshotAssignedCollection()
        {
            Assembly
                first = typeof(string).Assembly,
                second = typeof(CompilationOptionsTests).Assembly;
            List<Assembly> references = [first, second, first];
            CompilationOptions options = new() { References = references };

            references.Clear();

            Assert.Multiple(() =>
            {
                Assert.That(options.References.Count, Is.EqualTo(3));
                Assert.That(options.References, Is.EqualTo(new[] { first, second, first }));
            });
        }

        [Test]
        public static void References_ShouldExposeAnImmutableCollection()
        {
            CompilationOptions options = new() { References = [typeof(string).Assembly] };
            if (options.References is ICollection<Assembly> collection)
                Assert.That(() => collection.Clear(), Throws.TypeOf<NotSupportedException>());
            if (options.References is IList<Assembly> list)
                Assert.That(() => list[0] = typeof(CompilationOptionsTests).Assembly, Throws.TypeOf<NotSupportedException>());

            Assert.That(options.References, Is.EqualTo(new[] { typeof(string).Assembly }));
        }

        [Test]
        public static void References_RecordCopyShouldSnapshotReplacementWithoutChangingOriginal()
        {
            Assembly
                originalReference = typeof(string).Assembly,
                replacementReference = typeof(CompilationOptionsTests).Assembly;
            Assembly[] replacements = [replacementReference];
            CompilationOptions
                original = new() { References = [originalReference] },
                copy = original with { References = replacements };

            replacements[0] = originalReference;

            Assert.Multiple(() =>
            {
                Assert.That(original.References, Is.EqualTo(new[] { originalReference }));
                Assert.That(copy.References, Is.EqualTo(new[] { replacementReference }));
            });
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void LanguageVersion_DefaultShouldSelectLatest(bool sharedDefault)
        {
            CompilationOptions options = sharedDefault ? CompilationOptions.Default : new CompilationOptions();

            Assert.Multiple(() =>
            {
                Assert.That(options.LanguageVersion, Is.EqualTo("latest"));
                Assert.That(options.ParsedLanguageVersion, Is.EqualTo(new CSharpParseOptions(LanguageVersion.Latest).LanguageVersion));
            });
        }

        [TestCase("8", LanguageVersion.CSharp8)]
        [TestCase("8.0", LanguageVersion.CSharp8)]
        [TestCase("9", LanguageVersion.CSharp9)]
        [TestCase("9.0", LanguageVersion.CSharp9)]
        [TestCase("default", LanguageVersion.Default)]
        [TestCase("DeFaUlT", LanguageVersion.Default)]
        [TestCase("latest", LanguageVersion.Latest)]
        [TestCase("LaTeSt", LanguageVersion.Latest)]
        [TestCase("latestmajor", LanguageVersion.LatestMajor)]
        [TestCase("LaTeStMaJoR", LanguageVersion.LatestMajor)]
        [TestCase("preview", LanguageVersion.Preview)]
        [TestCase("PrEvIeW", LanguageVersion.Preview)]
        public static void LanguageVersion_RecognizedValueShouldSelectExpectedVersion(string value, LanguageVersion expected)
        {
            CompilationOptions options = new() { LanguageVersion = value };

            Assert.Multiple(() =>
            {
                Assert.That(options.LanguageVersion, Is.EqualTo(value));
                Assert.That(options.ParsedLanguageVersion, Is.EqualTo(new CSharpParseOptions(expected).LanguageVersion));
            });
        }

        [Test]
        public static void LanguageVersion_NullShouldThrowDuringInitialization()
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>
            (
                () => new CompilationOptions
                {
                    LanguageVersion = null!
                }
            )!;

            Assert.That(exception.ParamName, Is.EqualTo("value"));
        }

        [TestCase("")]
        [TestCase(" ")]
        [TestCase("\t")]
        [TestCase("unknown")]
        [TestCase("9.x")]
        [TestCase("999.0")]
        [TestCase("1")]
        [TestCase("ISO-1")]
        [TestCase("ISO-2")]
        [TestCase("7")]
        [TestCase("7.0")]
        [TestCase("7.3")]
        public static void LanguageVersion_InvalidValueShouldThrowDuringInitialization(string value)
        {
            ArgumentException exception = Assert.Throws<ArgumentException>
            (
                () => new CompilationOptions
                {
                    LanguageVersion = value
                }
            )!;

            Assert.That(exception.ParamName, Is.EqualTo("value"));
        }

        [Test]
        public static void LanguageVersion_RecordCopyShouldUpdateOnlyTheCopy()
        {
            CompilationOptions
                original = new() { LanguageVersion = "9.0" },
                copy = original with { LanguageVersion = "8.0" };

            Assert.Multiple(() =>
            {
                Assert.That(copy.LanguageVersion, Is.EqualTo("8.0"));
                Assert.That(copy.ParsedLanguageVersion, Is.EqualTo(LanguageVersion.CSharp8));
                Assert.That(original.LanguageVersion, Is.EqualTo("9.0"));
                Assert.That(original.ParsedLanguageVersion, Is.EqualTo(LanguageVersion.CSharp9));
            });
        }

        [Test]
        public static void LanguageVersion_CopyingAnotherOptionShouldPreserveSelection()
        {
            CompilationOptions
                original = new() { LanguageVersion = "9.0" },
                copy = original with { References = [typeof(CompilationOptionsTests).Assembly] };

            Assert.Multiple(() =>
            {
                Assert.That(copy.LanguageVersion, Is.EqualTo("9.0"));
                Assert.That(copy.ParsedLanguageVersion, Is.EqualTo(LanguageVersion.CSharp9));
            });
        }

        [TestCase(null, typeof(ArgumentNullException))]
        [TestCase("unknown", typeof(ArgumentException))]
        [TestCase("7.3", typeof(ArgumentException))]
        public static void LanguageVersion_InvalidRecordCopyShouldThrowAndPreserveOriginal(string? value, Type exceptionType)
        {
            CompilationOptions original = new() { LanguageVersion = "9.0" };

            Assert.Throws
            (
                exceptionType,
                () => _ = original with
                {
                    LanguageVersion = value!
                }
            );

            Assert.Multiple(() =>
            {
                Assert.That(original.LanguageVersion, Is.EqualTo("9.0"));
                Assert.That(original.ParsedLanguageVersion, Is.EqualTo(LanguageVersion.CSharp9));
            });
        }
    }
}
