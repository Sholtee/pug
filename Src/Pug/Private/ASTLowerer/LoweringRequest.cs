/********************************************************************************
* LoweringRequest.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.ASTLowerer
{
    using Compilation;
    using Properties;

    /// <summary>
    /// Contains immutable caller-supplied inputs for one lowering operation.
    /// </summary>
    internal sealed record LoweringRequest
    {
        #region Private
        private const int c_hashByteCount = 16;

        private const string c_generatedTypePrefix = "Template_";

        private static string CreateDeterministicGeneratedTypeName(string stableIdentity, TypeSyntax dataType)
        {
            byte[] input = Encoding.UTF8.GetBytes
            (
                string.Concat
                (
                    stableIdentity,
                    "\0",
                    dataType.NormalizeWhitespace().ToFullString()
                )
            );

            using SHA256 algorithm = SHA256.Create();
            byte[] hash = algorithm.ComputeHash(input);
            char[] name = new char[c_generatedTypePrefix.Length + c_hashByteCount * 2];

            c_generatedTypePrefix.CopyTo(0, name, 0, c_generatedTypePrefix.Length);

            for (int sourceIndex = 0, targetIndex = c_generatedTypePrefix.Length; sourceIndex < c_hashByteCount; sourceIndex++)
            {
                name[targetIndex++] = GetHexValue(hash[sourceIndex] / c_hashByteCount);
                name[targetIndex++] = GetHexValue(hash[sourceIndex] % c_hashByteCount);
            }

            return new string(name);

            static char GetHexValue(int value) => (char) (value < 10 ? value + '0' : value - 10 + 'A');
        }

        private static string CreateRandomGeneratedTypeName() => string.Concat(c_generatedTypePrefix, Guid.NewGuid().ToString("N").ToUpperInvariant());

        private LoweringRequest(TypeSyntax dataType, string generatedTypeName)
        {
            DataType = dataType;
            GeneratedTypeName = generatedTypeName;
        }
        #endregion

        /// <summary>
        /// Creates a runtime request for a reflection-backed data type and optionally registers it for compilation.
        /// </summary>
        /// <remarks>
        /// A document with a physical path receives a deterministic generated type name. Otherwise a random name is
        /// created because anonymous runtime templates have no stable identity.
        /// </remarks>
        public static LoweringRequest CreateForRuntime(Type dataType, CompilationContext? compilationContext = null, SourceDocument? document = null)
        {
            TypeSyntax dataTypeSyntax = SyntaxLowererBase.CreateType(compilationContext, dataType);

            return new LoweringRequest
            (
                dataTypeSyntax,
                document?.FilePath is { Length: > 0 } filePath
                    ? CreateDeterministicGeneratedTypeName(GetStableDocumentIdentity(filePath), dataTypeSyntax)
                    : CreateRandomGeneratedTypeName()
            );

            static string GetStableDocumentIdentity(string filePath)
            {
                string identity = Path.GetFullPath(filePath).Replace('\\', '/');
                return Path.DirectorySeparatorChar is '\\' ? identity.ToUpperInvariant() : identity;
            }
        }

        /// <summary>
        /// Creates a deterministic source-generation request.
        /// </summary>
        /// <param name="dataType">The source spelling of the template data type.</param>
        /// <param name="stableIdentity">A stable identity containing the template path and target type.</param>
        /// <exception cref="ArgumentException"><paramref name="stableIdentity"/> is empty or whitespace.</exception>
        public static LoweringRequest CreateForSourceGeneration(TypeSyntax dataType, string stableIdentity)
        {
            if (string.IsNullOrWhiteSpace(stableIdentity))
                throw new ArgumentException(Resources.LoweringRequest_MissingStableIdentity, nameof(stableIdentity));

            return new LoweringRequest
            (
                dataType,
                CreateDeterministicGeneratedTypeName(stableIdentity, dataType)
            );
        }

        /// <summary>
        /// Gets the template data type used by the generated render method.
        /// </summary>
        public TypeSyntax DataType { get; }

        /// <summary>
        /// Gets the collision-resistant generated holder type name.
        /// </summary>
        public string GeneratedTypeName { get; }
    }
}
