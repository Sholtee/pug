/********************************************************************************
* InputPathComparerTests.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Tooling.Common.Tests
{
    [TestFixture]
    internal sealed class InputPathComparerTests
    {
        private DirectoryInfo _root = null!;

        private static void AssertEqualityInBothDirections(string first, string second, bool expected) => Assert.Multiple
        (
            () =>
            {
                Assert.That(InputPathComparer.Instance.Equals(first, second), Is.EqualTo(expected));
                Assert.That(InputPathComparer.Instance.Equals(second, first), Is.EqualTo(expected));
            }
        );

        [SetUp]
        public void SetUp() => _root = Directory.CreateDirectory
        (
            Path.Combine
            (
                TestContext.CurrentContext.WorkDirectory,
                Guid.NewGuid().ToString("N")
            )
        );

        [TearDown]
        public void TearDown() => _root.Delete(recursive: true);

        [TestCase(null, null, true)]
        [TestCase(null, "page.pug", false)]
        [TestCase("page.pug", null, false)]
        [TestCase("page.pug", "page.pug", true)]
        [TestCase("page.pug", "PAGE.pug", false)]
        public void Equals_ShouldRequireAnExactMatchForMissingPaths(string? first, string? second, bool expected)
        {
            string?
                x = first is null ? null : Path.Combine(_root.FullName, first),
                y = second is null ? null : Path.Combine(_root.FullName, second);

            Assert.That(InputPathComparer.Instance.Equals(x, y), Is.EqualTo(expected));
        }

        [Test]
        public void Equals_ShouldMatchAnAlternateSpellingOnlyIfItResolves()
        {
            string
                path = Path.Combine(_root.FullName, "page.pug"),
                alternate = Path.Combine(_root.FullName, "PAGE.pug");
            File.WriteAllText(path, string.Empty);

            AssertEqualityInBothDirections
            (
                path,
                alternate,
                File.Exists(alternate)
            );
        }

        [TestCase("views", "PAGE.pug")]
        [TestCase("Views", "page.pug")]
        [TestCase("views", "other.pug")]
        public void Equals_ShouldDistinguishSeparateFileSystemEntries(string directory, string fileName)
        {
            string
                firstDirectory = Path.Combine(_root.FullName, "views"),
                secondDirectory = Path.Combine(_root.FullName, directory),
                first = Path.Combine(firstDirectory, "page.pug"),
                second = Path.Combine(secondDirectory, fileName);

            Directory.CreateDirectory(firstDirectory);
            File.WriteAllText(first, string.Empty);
            // Probe before creating the second entry so the expectation follows this directory's case rules.
            bool isAlias = File.Exists(second);
            Directory.CreateDirectory(secondDirectory);
            File.WriteAllText(second, string.Empty);

            AssertEqualityInBothDirections(first, second, isAlias);
        }

        [Test]
        public void GetHashCode_ShouldGiveCaseVariantsTheSameHash()
        {
            InputPathComparer comparer = InputPathComparer.Instance;
            Assert.That(comparer.GetHashCode("page.pug"), Is.EqualTo(comparer.GetHashCode("PAGE.pug")));
        }
    }
}
