/********************************************************************************
* CompilationOptionsTests.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    [TestFixture]
    internal static class CompilationOptionsTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public static void LanguageVersion_DefaultShouldSelectLatest(bool sharedDefault)
        {
            CompilationOptions options = sharedDefault ? CompilationOptions.Default : new();

            Assert.Multiple(() =>
            {
                Assert.That(options.LanguageVersion, Is.EqualTo("latest"));
                Assert.That(options.ParsedLanguageVersion, Is.EqualTo(LanguageVersion.Latest));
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
                Assert.That(options.ParsedLanguageVersion, Is.EqualTo(expected));
            });
        }

        [TestCase(null)]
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
        public static void LanguageVersion_InvalidValueShouldThrowDuringInitialization(string? value)
        {
            ArgumentException exception = Assert.Throws<ArgumentException>(() => new CompilationOptions { LanguageVersion = value! })!;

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

        [TestCase(null)]
        [TestCase("unknown")]
        [TestCase("7.3")]
        public static void LanguageVersion_InvalidRecordCopyShouldThrowAndPreserveOriginal(string? value)
        {
            CompilationOptions original = new() { LanguageVersion = "9.0" };

            Assert.Throws<ArgumentException>(() => _ = original with { LanguageVersion = value! });

            Assert.Multiple(() =>
            {
                Assert.That(original.LanguageVersion, Is.EqualTo("9.0"));
                Assert.That(original.ParsedLanguageVersion, Is.EqualTo(LanguageVersion.CSharp9));
            });
        }
    }
}
