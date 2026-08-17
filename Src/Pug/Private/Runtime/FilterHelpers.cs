/********************************************************************************
* FilterHelpers.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Provides runtime operations used by generated filter code.
    /// </summary>
    /// <remarks>
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Pug.Internals members are not public API; public accessibility is required by generated code.")]
    public static class FilterHelpers
    {
        /// <summary>
        /// Invokes a registered filter.
        /// </summary>
        /// <param name="filters">The filters available to the template.</param>
        /// <param name="name">The registered filter name.</param>
        /// <param name="content">The fully interpolated filter body.</param>
        /// <param name="arguments">The evaluated named arguments.</param>
        /// <returns>The trusted markup returned by the filter.</returns>
        /// <exception cref="KeyNotFoundException"><paramref name="name"/> is not registered.</exception>
        public static ValueTask<string> ApplyAsync(IReadOnlyDictionary<string, FilterDelegate> filters, string name, string content, IReadOnlyDictionary<string, object?> arguments)
        {
            if (!filters.TryGetValue(name, out FilterDelegate? filter))
                throw new KeyNotFoundException(string.Format(Resources.Culture, Resources.FilterHelpers_FilterNotFound, name));

            return filter(content, arguments);
        }

        /// <summary>
        /// Gets the stable argument set used by filter calls without arguments.
        /// </summary>
        public static IReadOnlyDictionary<string, object?> NoArguments { get; } = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>());
    }
}
