/********************************************************************************
* PugTemplateAttribute.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

namespace Pug
{
    using CodeAnalysis;
    using Properties;

    /// <summary>
    /// Requests source generation for a PUG template.
    /// </summary>
    /// <remarks>
    /// Embedded C# in the template and its dependencies uses the consuming project's
    /// C# parse options, including its language version and preprocessor symbols.
    /// </remarks>
    /// <example>
    /// <code>
    /// [assembly: PugTemplate("Views/Page.pug", typeof(PageData), "Page")]
    /// </code>
    /// </example>
    /// <param name="path">The template path relative to the C# file containing this declaration.</param>
    /// <param name="modelType">The template model type.</param>
    /// <param name="memberName">The exported <c>Pug.Templates</c> member name.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="path"/>, <paramref name="modelType"/>, or <paramref name="memberName"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="memberName"/> is not a valid unescaped C# identifier or is a reserved keyword.</exception>
    [AttributeUsage(AttributeTargets.Assembly, Inherited = false, AllowMultiple = true)]
    public sealed class PugTemplateAttribute(string path, Type modelType, string memberName) : Attribute
    {
        /// <summary>
        /// Requests source generation for a PUG template using <see cref="EmptyModel"/>.
        /// </summary>
        /// <example>
        /// <code>
        /// [assembly: PugTemplate("Views/Page.pug", "Page")]
        /// </code>
        /// </example>
        /// <param name="path">The template path relative to the C# file containing this declaration.</param>
        /// <param name="memberName">The exported <c>Pug.Templates</c> member name.</param>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="memberName"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="memberName"/> is not a valid unescaped C# identifier or is a reserved keyword.</exception>
        public PugTemplateAttribute(string path, string memberName) : this(path, typeof(EmptyModel), memberName)
        {
        }

        /// <summary>
        /// Gets the template data type.
        /// </summary>
        public Type ModelType { get; } = modelType ?? throw new ArgumentNullException(nameof(modelType));

        /// <summary>
        /// Gets the exported <c>Pug.Templates</c> member name.
        /// </summary>
        public string MemberName { get; } = !SyntaxFactoryHelpers.IsUnescapedIdentifier(memberName ?? throw new ArgumentNullException(nameof(memberName)))
            ? throw new ArgumentException(Resources.PugTemplateAttribute_InvalidMemberName, nameof(memberName))
            : memberName;

        /// <summary>
        /// Gets the template path relative to the C# file containing this declaration.
        /// </summary>
        public string Path { get; } = path ?? throw new ArgumentNullException(nameof(path));
    }
}
