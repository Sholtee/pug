/********************************************************************************
* StringBuilderPoolTests.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class StringBuilderPoolTests
    {
        #region Private
        private const int c_workerCount = 8;

        private StringBuilderPool _pool = null!;

        private static void RunConcurrently(Action<int> action)
        {
            using Barrier start = new(c_workerCount);
            Task[] tasks = new Task[c_workerCount];
            for (int index = 0; index < tasks.Length; index++)
            {
                int worker = index;
                tasks[index] = Task.Factory.StartNew
                (
                    () =>
                    {
                        start.SignalAndWait();
                        action(worker);
                    },
                    CancellationToken.None,
                    TaskCreationOptions.LongRunning,
                    TaskScheduler.Default
                );
            }

            Task.WaitAll(tasks);
        }

        private StringBuilder[] RentBuilders(int count)
        {
            StringBuilder[] builders = new StringBuilder[count];
            for (int index = 0; index < builders.Length; index++)
                builders[index] = _pool.Rent();
            return builders;
        }

        private void ReturnBuilders(StringBuilder[] builders)
        {
            foreach (StringBuilder builder in builders)
                _pool.Return(builder);
        }
        #endregion

        [SetUp]
        public void SetUp() => _pool = new StringBuilderPool();

        [Test]
        public void Rent_ShouldProvideEmptyBuilder()
        {
            StringBuilder builder = _pool.Rent();
            try
            {
                Assert.That(builder.Length, Is.Zero);
            }
            finally
            {
                _pool.Return(builder);
            }
        }

        // The retained buffer stays borrowed while demand grows, so another rental must
        // complete independently and must not clear or lend that buffer a second time.
        [Test]
        public void Rent_ShouldGrowWhileRetainedBuilderIsBorrowed()
        {
            StringBuilder seed = _pool.Rent();
            _pool.Return(seed);

            StringBuilder borrowed = _pool.Rent();
            borrowed.Append("still borrowed");
            StringBuilder additional = _pool.Rent();
            try
            {
                Assert.Multiple
                (
                    () =>
                    {
                        Assert.That(additional, Is.Not.SameAs(borrowed));
                        Assert.That(additional.Length, Is.Zero);
                        Assert.That(borrowed.ToString(), Is.EqualTo("still borrowed"));
                    }
                );
            }
            finally
            {
                _pool.Return(borrowed);
                _pool.Return(additional);
            }
        }

        [TestCase(16)]
        [TestCase(131072)]
        public void Return_ShouldRetainEmptyBuilderWithCapacity(int capacity)
        {
            StringBuilder original = _pool.Rent();
            original.EnsureCapacity(capacity);
            original.Append("used");
            int retainedCapacity = original.Capacity;
            _pool.Return(original);

            StringBuilder reused = _pool.Rent();
            try
            {
                Assert.Multiple
                (
                    () =>
                    {
                        Assert.That(reused, Is.SameAs(original));
                        Assert.That(reused.Length, Is.Zero);
                        Assert.That(reused.Capacity, Is.EqualTo(retainedCapacity));
                    }
                );
            }
            finally
            {
                _pool.Return(reused);
            }
        }

        [Test]
        public void Return_ShouldRetainEveryBuilder()
        {
            StringBuilder[] original = RentBuilders(64);
            ReturnBuilders(original);

            StringBuilder[] reused = RentBuilders(original.Length);
            try
            {
                Assert.That
                (
                    reused,
                    Is.EquivalentTo(original).Using<StringBuilder>(ReferenceEquals)
                );
            }
            finally
            {
                ReturnBuilders(reused);
            }
        }

        [Test]
        public void Rent_ShouldGiveConcurrentBorrowersExclusiveBuilders()
        {
            StringBuilder[] original = RentBuilders(c_workerCount);
            ReturnBuilders(original);

            StringBuilder[] borrowed = new StringBuilder[c_workerCount];
            RunConcurrently
            (
                index => borrowed[index] = _pool.Rent()
            );
            try
            {
                Assert.That
                (
                    borrowed,
                    Is.EquivalentTo(original).Using<StringBuilder>(ReferenceEquals)
                );
            }
            finally
            {
                ReturnBuilders(borrowed);
            }
        }

        [Test]
        public void Return_ShouldRetainConcurrentReturns()
        {
            StringBuilder[] original = RentBuilders(c_workerCount);
            foreach (StringBuilder builder in original)
                builder.Append("previous contents");

            RunConcurrently
            (
                index => _pool.Return(original[index])
            );

            StringBuilder[] reused = RentBuilders(original.Length);
            try
            {
                Assert.Multiple
                (
                    () =>
                    {
                        Assert.That
                        (
                            reused,
                            Is.EquivalentTo(original).Using<StringBuilder>(ReferenceEquals)
                        );
                        Assert.That(reused.Select(builder => builder.Length), Is.All.Zero);
                    }
                );
            }
            finally
            {
                ReturnBuilders(reused);
            }
        }
    }
}
