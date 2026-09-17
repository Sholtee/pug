/********************************************************************************
* PugTemplateAttribute.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

using Microsoft.CodeAnalysis.CSharp;

namespace Pug
{
    using Properties;

    /// <summary>
    /// Requests source generation for a PUG template.
    /// </summary>
    /// <example>
    /// <code>
    /// [assembly: PugTemplate("Views/Page.pug", typeof(PageData), "Page")]
    /// </code>
    /// </example>
    /// <param name="path">The template path relative to the C# file containing this declaration.</param>
    /// <param name="dataType">The template data type.</param>
    /// <param name="memberName">The exported <c>Pug.Templates</c> member name.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="path"/>, <paramref name="dataType"/>, or <paramref name="memberName"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="memberName"/> is empty or is not a valid C# identifier.</exception>
    [AttributeUsage(AttributeTargets.Assembly, Inherited = false, AllowMultiple = true)]
    public sealed class PugTemplateAttribute(string path, Type dataType, string memberName) : Attribute
    {
        private static string ValidateMemberName(string memberName)
        {
            if (memberName is null)
                throw new ArgumentNullException(nameof(memberName));

            if (memberName.Length is 0 || !SyntaxFacts.IsValidIdentifier(memberName))
                throw new ArgumentException(Resources.PugTemplateAttribute_InvalidMemberName, nameof(memberName));

            return memberName;
        }

        /// <summary>
        /// Gets the template data type.
        /// </summary>
        public Type DataType { get; } = dataType ?? throw new ArgumentNullException(nameof(dataType));

        /// <summary>
        /// Gets the exported <c>Pug.Templates</c> member name.
        /// </summary>
        public string MemberName { get; } = ValidateMemberName(memberName);

        /// <summary>
        /// Gets the template path relative to the C# file containing this declaration.
        /// </summary>
        public string Path { get; } = path ?? throw new ArgumentNullException(nameof(path));
    }
}
