/********************************************************************************
* AssertExtensions.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.TestUtilities
{
    /// <summary>Provides awaitable <see cref="Assert"/> extensions across the supported NUnit versions.</summary>
    internal static class AssertExtensions
    {
        extension(Assert)
        {
            public static Task<TException?> ThrowsTaskAsync<TException>(Func<Task> operation) where TException : Exception
            {
#if NETCOREAPP3_1
                return Task.FromResult<TException?>(Assert.ThrowsAsync<TException>(() => operation()));
#else
                return Assert.ThrowsAsync<TException>(operation);
#endif
            }

            public static Task<TException?> CatchTaskAsync<TException>(Func<Task> operation) where TException : Exception
            {
#if NETCOREAPP3_1
                return Task.FromResult<TException?>(Assert.CatchAsync<TException>(() => operation()));
#else
                return Assert.CatchAsync<TException>(operation);
#endif
            }

            public static Task DoesNotThrowTaskAsync(Func<Task> operation)
            {
#if NETCOREAPP3_1
                Assert.DoesNotThrowAsync(() => operation());
                return Task.CompletedTask;
#else
                return Assert.DoesNotThrowAsync(operation);
#endif
            }
        }
    }
}
