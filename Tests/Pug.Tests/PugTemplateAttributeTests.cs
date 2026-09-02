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
        public static void Constructor_ShouldExposePathAndDataType()
        {
            PugTemplateAttribute attribute = new("Views/Page.pug", typeof(string));

            Assert.Multiple(() =>
            {
                Assert.That(attribute.Path, Is.EqualTo("Views/Page.pug"));
                Assert.That(attribute.DataType, Is.SameAs(typeof(string)));
            });
        }

        [Test]
        public static void Constructor_ShouldThrowForNullPath() => Assert.Throws<ArgumentNullException>
        (
            static () => _ = new PugTemplateAttribute(null!, typeof(string))
        );

        [Test]
        public static void Constructor_ShouldThrowForNullDataType() => Assert.Throws<ArgumentNullException>
        (
            static () => _ = new PugTemplateAttribute("Views/Page.pug", null!)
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
