/********************************************************************************
* PugTemplateAttributeTests.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class PugTemplateAttributeTests
    {
        [Test]
        public static void Constructor_ShouldExposePathAndDataType()
        {
            PugTemplateAttribute attribute = new("Views/Page.pug")
            {
                DataType = typeof(string)
            };

            Assert.Multiple(() =>
            {
                Assert.That(attribute.Path, Is.EqualTo("Views/Page.pug"));
                Assert.That(attribute.DataType, Is.SameAs(typeof(string)));
            });
        }

        [Test]
        public static void Constructor_ShouldThrowForNullPath() => Assert.Throws<ArgumentNullException>
        (
            static () => _ = new PugTemplateAttribute(null!)
        );
    }
}
