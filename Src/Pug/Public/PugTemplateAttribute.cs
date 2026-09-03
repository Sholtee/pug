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
    /// <param name="memberName">The exported <c>Pug.Templates</c> member name.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="path"/>, <paramref name="dataType"/>, or <paramref name="memberName"/> is <see langword="null"/>.
    /// </exception>
    [AttributeUsage(AttributeTargets.Assembly, Inherited = false, AllowMultiple = true)]
    public sealed class PugTemplateAttribute(string path, Type dataType, string memberName) : Attribute
    {
        /// <summary>
        /// Gets the template data type.
        /// </summary>
        public Type DataType { get; } = dataType ?? throw new ArgumentNullException(nameof(dataType));

        /// <summary>
        /// Gets the exported <c>Pug.Templates</c> member name.
        /// </summary>
        public string MemberName { get; } = memberName ?? throw new ArgumentNullException(nameof(memberName));

        /// <summary>
        /// Gets the template path relative to the project.
        /// </summary>
        public string Path { get; } = path ?? throw new ArgumentNullException(nameof(path));
    }
}
