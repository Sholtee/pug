/********************************************************************************
* StringBuilderPool.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Text;
using System.Threading;

namespace Pug.Lexer
{
    /// <summary>
    /// Reuses a bounded number of empty text buffers without waiting for other borrowers.
    /// </summary>
    /// <remarks>
    /// A rented builder belongs exclusively to its borrower until it is returned exactly once.
    /// The borrower must materialize its result before returning the builder and must not use it afterward.
    /// </remarks>
    internal sealed class StringBuilderPool(int maximumRetainedCount = 4, int maximumRetainedCapacity = 4096)
    {
        private readonly StringBuilder?[] _slots = new StringBuilder?[maximumRetainedCount];

        /// <summary>
        /// Takes exclusive ownership of an empty buffer, allocating when no retained buffer is available.
        /// </summary>
        public StringBuilder Rent()
        {
            for (int index = 0; index < _slots.Length; index++)
            {
                if (Volatile.Read(ref _slots[index]) is null)
                    continue;

                StringBuilder? builder = Interlocked.Exchange(ref _slots[index], null);
                if (builder is not null)
                    return builder;
            }

            return new StringBuilder();
        }

        /// <summary>
        /// Releases a borrowed buffer, retaining it empty only when both retention bounds permit it.
        /// </summary>
        public void Return(StringBuilder builder)
        {
            if (builder.Capacity > maximumRetainedCapacity)
                return;

            builder.Clear();

            // Clearing a chunked builder can increase its capacity on some runtimes.
            // Enforce the bound on the final retained state as well.
            if (builder.Capacity > maximumRetainedCapacity)
                return;

            for (int index = 0; index < _slots.Length; index++)
            {
                if (Volatile.Read(ref _slots[index]) is not null)
                    continue;

                if (Interlocked.CompareExchange(ref _slots[index], builder, null) is null)
                    return;
            }
        }
    }
}
