/********************************************************************************
* AttributeTests.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Runtime.Tests
{
    [TestFixture]
    internal static partial class AttributeTests
    {
        [Test]
        public static void Item_ShouldCreateValuelessAttribute()
        {
            AttributeItem item = Attribute.Item("disabled");

            Assert.That(item, Is.EqualTo(new AttributeItem("disabled", null, AttributeItemFlags.None)));
        }

        [TestCase("Save & close")]
        [TestCase(null)]
        public static void Item_ShouldEscapeExplicitValuesByDefault(string? value)
        {
            AttributeItem item = Attribute.Item("title", value);

            AttributeItem expected = new("title", value, AttributeItemFlags.HasValue | AttributeItemFlags.MustEscape);
            Assert.That(item, Is.EqualTo(expected));
        }

        [Test]
        public static void Item_ShouldHonorUnescapedValues()
        {
            AttributeItem item = Attribute.Item("title", "Save & close", mustEscape: false);

            Assert.That(item, Is.EqualTo(new AttributeItem("title", "Save & close", AttributeItemFlags.HasValue)));
        }
    }
}
