/********************************************************************************
* TemplateSourceAttribute.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug
{
    /// <summary>
    /// Identifies the logical source path of a generated template implementation.
    /// </summary>
    /// <param name="path">The normalized logical template path.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class TemplateSourceAttribute(string path) : Attribute
    {
        /// <summary>
        /// Gets the normalized logical template path.
        /// </summary>
        public string Path { get; } = path ?? throw new ArgumentNullException(nameof(path));
    }
}
