/********************************************************************************
* PugTemplateAttribute.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug
{
    /// <summary>
    /// Requests source generation for a PUG template.
    /// </summary>
    /// <param name="path">The template path relative to the project.</param>
    /// <param name="dataType">The template data type.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    [AttributeUsage(AttributeTargets.Assembly, Inherited = false, AllowMultiple = true)]
    public sealed class PugTemplateAttribute(string path, Type dataType) : Attribute
    {
        /// <summary>
        /// Gets or sets the template data type.
        /// </summary>
        /// <remarks>The source generator reports a diagnostic when this property is not set.</remarks>
        public Type DataType { get; } = dataType ?? throw new ArgumentNullException(nameof(dataType));

        /// <summary>
        /// Gets the template path relative to the project.
        /// </summary>
        public string Path { get; } = path ?? throw new ArgumentNullException(nameof(path));
    }
}
