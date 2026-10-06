/********************************************************************************
* HashSetExtensionsTests.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Moq;
using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class HashSetExtensionsTests
    {
        [Test]
        public static void Create_EqualKeysShouldRetainFirstSyntaxInstance()
        {
            HashSet<NameSyntax> set = HashSet<NameSyntax>.Create(static name => name.ToFullString(), StringComparer.Ordinal);
            NameSyntax first = SyntaxFactory.ParseName("System.Text");
            set.Add(first);

            bool added = set.Add(SyntaxFactory.ParseName("System.Text"));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(added, Is.False);
                    Assert.That(set.Single(), Is.SameAs(first));
                }
            );
        }

        [TestCase(false, 2)]
        [TestCase(true, 1)]
        public static void Create_ShouldUseSuppliedKeyComparer(bool keysEqual, int expectedCount)
        {
            Mock<IEqualityComparer<string>> keyComparer = new(MockBehavior.Strict);
            // Force a collision so both outcomes exercise the supplied equality comparison.
            keyComparer.Setup(comparer => comparer.GetHashCode("System.Text")).Returns(0);
            keyComparer.Setup(comparer => comparer.GetHashCode("system.text")).Returns(0);
            keyComparer.Setup(comparer => comparer.Equals("System.Text", "system.text")).Returns(keysEqual);

            HashSet<NameSyntax> set = HashSet<NameSyntax>.Create(static name => name.ToFullString(), keyComparer.Object);
            set.Add(SyntaxFactory.ParseName("System.Text"));
            set.Add(SyntaxFactory.ParseName("system.text"));

            Assert.That(set, Has.Count.EqualTo(expectedCount));
            keyComparer.Verify(comparer => comparer.GetHashCode("System.Text"), Times.Once);
            keyComparer.Verify(comparer => comparer.GetHashCode("system.text"), Times.Once);
            keyComparer.Verify(comparer => comparer.Equals("System.Text", "system.text"), Times.Once);
        }

        [Test]
        public static void Create_RemoveShouldMatchProjectedKey()
        {
            HashSet<NameSyntax> set = HashSet<NameSyntax>.Create(static name => name.ToFullString(), StringComparer.Ordinal);
            set.Add(SyntaxFactory.ParseName("System.Text"));
            set.Add(SyntaxFactory.ParseName("System.IO"));

            bool removed = set.Remove(SyntaxFactory.ParseName("System.Text"));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(removed, Is.True);
                    Assert.That(set.Select(static name => name.ToFullString()), Is.EqualTo((string[]) ["System.IO"]));
                }
            );
        }
    }
}
