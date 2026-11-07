/********************************************************************************
* PugTemplateAttributeTests.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Reflection;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class PugTemplateAttributeTests
    {
        [Test]
        public static void Constructor_ShouldExposeValues()
        {
            PugTemplateAttribute attribute = new("Views/Page.pug", typeof(string), "Page");

            Assert.Multiple(() =>
            {
                Assert.That(attribute.Path, Is.EqualTo("Views/Page.pug"));
                Assert.That(attribute.ModelType, Is.SameAs(typeof(string)));
                Assert.That(attribute.MemberName, Is.EqualTo("Page"));
            });
        }

        [Test]
        public static void Constructor_ShouldDefaultToEmptyModel()
        {
            PugTemplateAttribute attribute = new("Views/Page.pug", "Page");

            Assert.That(attribute.ModelType, Is.SameAs(typeof(EmptyModel)));
        }

        [Test]
        public static void Constructor_ShouldThrowForNullPath() => Assert.Throws<ArgumentNullException>
        (
            static () => _ = new PugTemplateAttribute(null!, typeof(string), "Page")
        );

        [Test]
        public static void Constructor_ShouldThrowForNullDataType() => Assert.Throws<ArgumentNullException>
        (
            static () => _ = new PugTemplateAttribute("Views/Page.pug", null!, "Page")
        );

        [Test]
        public static void Constructor_ShouldThrowForNullMemberName() => Assert.Throws<ArgumentNullException>
        (
            static () => _ = new PugTemplateAttribute("Views/Page.pug", typeof(string), null!)
        );

        [Test]
        public static void Constructor_ShouldThrowForInvalidMemberName() => Assert.Throws<ArgumentException>
        (
            static () => _ = new PugTemplateAttribute("Views/Page.pug", typeof(string), "1")
        );

        [Test]
        public static void AttributeUsage_ShouldAllowMultipleAssemblyAttributes()
        {
            AttributeUsageAttribute usage = typeof(PugTemplateAttribute).GetCustomAttribute<AttributeUsageAttribute>()!;

            Assert.Multiple(() =>
            {
                Assert.That(usage.ValidOn, Is.EqualTo(AttributeTargets.Assembly));
                Assert.That(usage.AllowMultiple, Is.True);
                Assert.That(usage.Inherited, Is.False);
            });
        }
    }
}
