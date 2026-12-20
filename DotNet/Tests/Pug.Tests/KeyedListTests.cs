/********************************************************************************
* KeyedListTests.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class KeyedListTests
    {
        [Test]
        public static void KeyedLookup_ShouldUseProjectedKeyAndPreserveInsertionOrder()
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
                    Assert.That(list[1], Is.EqualTo(("First", 1)));
                    Assert.That(list["First"], Is.EqualTo(("First", 1)));
                    Assert.That(list[0], Is.EqualTo(("Second", 2)));
                }
            );
        }

        [Test]
        public static void KeyedLookup_ShouldUseSuppliedComparer()
        {
            KeyedList<string, string> list = new(static item => item, StringComparer.OrdinalIgnoreCase) { "Page.pug" };

            Assert.That(list["PAGE.PUG"], Is.EqualTo("Page.pug"));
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
                    Assert.That(list["Leaf.pug"], Is.EqualTo("Leaf.pug"));
                    Assert.That(list, Is.EqualTo((string[]) ["Entry.pug", "Leaf.pug"]));
                }
            );
        }
    }
}
