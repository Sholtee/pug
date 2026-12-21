/********************************************************************************
* DataProperty.cs                                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.ASTLowerer
{
    using CodeAnalysis;

    /// <summary>
    /// Describes a readable model property selected for the template data scope.
    /// </summary>
    internal readonly struct DataProperty(TypeSyntax type, TypeSyntax? receiverType, DataPropertyFlags flags)
    {
        /// <summary>
        /// The type of the property value.
        /// </summary>
        public TypeSyntax Type { get; } = type;

        /// <summary>
        /// The cast required to read an inherited property, or null for direct access.
        /// </summary>
        public TypeSyntax? ReceiverType { get; } = receiverType;

        /// <summary>
        /// Additional characteristics of the property.
        /// </summary>
        public DataPropertyFlags Flags { get; } = flags;
    }
}
