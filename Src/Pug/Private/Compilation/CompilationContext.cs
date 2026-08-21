/********************************************************************************
* CompilationContext.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Compilation
{
    /// <summary>
    /// Collects the types and assembly references required by a runtime compilation.
    /// </summary>
    internal sealed class CompilationContext
    {
        #region Private
        private readonly HashSet<Assembly> _processedAssemblies = [];
        private readonly IAssemblyReferenceList _references;
        private readonly HashSet<Type> _types = [];

        private static string GetAlias(AssemblyName assemblyName)
        {
            string name = assemblyName.Name!;
            StringBuilder alias = new(name.Length);

            foreach (char character in name)
                if (character is not ('.' or '-' or '_'))
                    alias.Append(SyntaxFacts.IsIdentifierPartCharacter(character) ? character : '_');

            string result = alias.ToString();

            if 
            (
                !SyntaxFacts.IsIdentifierStartCharacter(result[0]) ||
                SyntaxFacts.GetKeywordKind(result) is not SyntaxKind.None ||
                SyntaxFacts.GetContextualKeywordKind(result) is not SyntaxKind.None
            )
                result = "_" + result;

            return result;
        }
        #endregion

        /// <summary>
        /// Creates a compilation context backed by <paramref name="references"/>.
        /// </summary>
        internal CompilationContext(IAssemblyReferenceList references) => _references = references;

        /// <summary>
        /// Adds <paramref name="type"/> and the containing assembly's direct dependencies.
        /// </summary>
        /// <returns>The metadata reference declaring <paramref name="type"/>.</returns>
        public MetadataReference Add(Type type)
        {
            while (type.HasElementType)
                type = type.GetElementType()!;

            Assembly containingAssembly = type.Assembly;
            MetadataReference result = _references.GetOrAdd(containingAssembly, GetAlias);

            if (_processedAssemblies.Add(containingAssembly))
                foreach (AssemblyName referencedAssembly in containingAssembly.GetReferencedAssemblies())
                    _references.GetOrAdd(referencedAssembly);

            _types.Add(type);

            return result;
        }

        /// <summary>
        /// Gets the registered types.
        /// </summary>
        public IReadOnlyCollection<Type> Types => _types;

        /// <summary>
        /// Gets the references collected for the compilation.
        /// </summary>
        public IReadOnlyCollection<MetadataReference> References => _references;

        /// <summary>
        /// Creates a context initialized with the active framework's contract assemblies.
        /// </summary>
        public static CompilationContext CreateDefault() => new(AssemblyReferenceList.CreateFrameworkProvided());
    }
}
