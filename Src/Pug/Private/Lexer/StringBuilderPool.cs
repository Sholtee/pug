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
    /// Reuses empty text buffers in a pool that grows with demand without waiting for other borrowers.
    /// </summary>
    /// <remarks>
    /// A rented builder belongs exclusively to its borrower until it is returned exactly once.
    /// The borrower must materialize its result before returning the builder and must not use it afterward.
    /// Returned buffers and their capacities are retained for the pool's lifetime without fixed limits.
    /// </remarks>
    internal sealed class StringBuilderPool
    {
        private Slot? _head;

        /// <summary>
        /// Keeps a reusable buffer location in an immutable chain, even while its buffer is borrowed.
        /// </summary>
        private sealed class Slot(StringBuilder builder, Slot? next)
        {
            internal StringBuilder? _builder = builder;

            public Slot? Next { get; } = next;
        }

        /// <summary>
        /// Takes exclusive ownership of an empty buffer, allocating when no retained buffer is available.
        /// </summary>
        public StringBuilder Rent()
        {
            for (Slot? slot = Volatile.Read(ref _head); slot is not null; slot = slot.Next)
                if (Interlocked.Exchange(ref slot._builder, null) is { } builder)
                    return builder;

            return new StringBuilder();
        }

        /// <summary>
        /// Releases a borrowed buffer, retaining it empty and growing the pool when no empty slot is available.
        /// </summary>
        public void Return(StringBuilder builder)
        {
            builder.Clear();

            Slot? head;

            // Slots never move or leave the chain. A failed prepend retries against
            // the new head so concurrent returns can reuse any newly available slot.
            do
            {
                head = Volatile.Read(ref _head);

                for (Slot? slot = head; slot is not null; slot = slot.Next)
                    // Returning to an empty slot allocates no slot object; only growth does.
                    if (Interlocked.CompareExchange(ref slot._builder, builder, null) is null)
                        return;
            }
            while
            (
                Interlocked.CompareExchange
                (
                    ref _head,
                    new Slot(builder, head),
                    head
                ) != head
            );
        }
    }
}
