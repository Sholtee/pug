/********************************************************************************
* KeyedListTests.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class KeyedListTests
    {
        [Test]
        public static void IndexOfKey_ShouldUseProjectedKeyAndPreserveInsertionOrder()
        {
            KeyedList<string, (string Key, int Value)> list = new(static item => item.Key)
            {
                ("Second", 2),
                ("First", 1)
            };

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(list.IndexOfKey("First"), Is.EqualTo(1));
                    Assert.That(list["First"], Is.EqualTo(("First", 1)));
                    Assert.That(list[0], Is.EqualTo(("Second", 2)));
                }
            );
        }

        [Test]
        public static void IndexOfKey_ShouldUseSuppliedComparer()
        {
            KeyedList<string, string> list = new(static item => item, StringComparer.OrdinalIgnoreCase) { "Page.pug" };

            Assert.That(list.IndexOfKey("PAGE.PUG"), Is.Zero);
        }

        [Test]
        public static void RemoveAt_ShouldReleaseKeyForLaterReference()
        {
            KeyedList<string, string> list = new(static item => item) { "Entry.pug", "Child.pug", "Leaf.pug" };
            list.RemoveAt(2);
            list.RemoveAt(1);

            list.Add("Leaf.pug");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(list.Contains("Child.pug"), Is.False);
                    Assert.That(list.IndexOfKey("Leaf.pug"), Is.EqualTo(1));
                    Assert.That(list, Is.EqualTo((string[]) ["Entry.pug", "Leaf.pug"]));
                }
            );
        }
    }
}
