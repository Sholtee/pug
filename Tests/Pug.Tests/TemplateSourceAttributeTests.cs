/********************************************************************************
* TemplateSourceAttributeTests.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Reflection;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class TemplateSourceAttributeTests
    {
        [Test]
        public static void Constructor_ShouldExposePath()
        {
            TemplateSourceAttribute attribute = new("Views/Page.pug");

            Assert.That(attribute.Path, Is.EqualTo("Views/Page.pug"));
        }

        [Test]
        public static void Constructor_ShouldThrowForNullPath() => Assert.Throws<ArgumentNullException>
        (
            static () => _ = new TemplateSourceAttribute(null!)
        );

        [Test]
        public static void AttributeUsage_ShouldTargetSingleClass()
        {
            AttributeUsageAttribute usage = typeof(TemplateSourceAttribute).GetCustomAttribute<AttributeUsageAttribute>()!;

            Assert.Multiple(() =>
            {
                Assert.That(usage.ValidOn, Is.EqualTo(AttributeTargets.Class));
                Assert.That(usage.AllowMultiple, Is.False);
                Assert.That(usage.Inherited, Is.False);
            });
        }
    }
}
