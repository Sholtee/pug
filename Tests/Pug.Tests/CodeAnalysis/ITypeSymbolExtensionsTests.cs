/********************************************************************************
* ITypeSymbolExtensionsTests.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Pug.CodeAnalysis.Tests
{
    using Compilation;

    [TestFixture]
    internal sealed class ITypeSymbolExtensionsTests
    {
        #region Private
        private const string c_models = """
            public interface IRoot { string Name { get; } }
            public interface ILeft : IRoot { int Left { get; } }
            public interface IRight : IRoot { int Right { get; } }
            public interface IDiamond : ILeft, IRight { new int Name { get; } }
            public class Base
            {
                public string Name { get; }
                public int BaseOnly { get; }
                public int Shadowed { get; }
            }
            public class Model : Base, IRoot
            {
                public new int Name { get; }
                public string name { get; }
                public new int Shadowed { private get; set; }
                public int PrivateSetter { get; private set; }
                private int Private { get; }
                protected int Protected { get; }
                internal int Internal { get; }
                public static int Static { get; }
                public int WriteOnly { set {} }
                public int this[int index] => index;
                string IRoot.Name => "explicit";
            }
            public class Outer<T> { public class Nested<U> {} private class Hidden {} }
            internal class Hidden { public class Nested {} }
            public ref struct RefLike {}
            public static class StaticType {}
            """;

        private static CSharpCompilation CreateCompilation(string source = "") => CSharpCompilation.Create
        (
            "TypeSymbolTests",
            [CSharpSyntaxTree.ParseText(c_models + source)],
            new DependencyCollector(new AssemblyReferenceProvider()).MetadataReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true)
        );

        private static ITypeSymbol GetType(string typeName)
        {
            CSharpCompilation compilation = CreateCompilation($"public unsafe class Probe<T> {{ public {typeName} Value; }}");
            return ((IFieldSymbol) compilation.GetTypeByMetadataName("Probe`1")!.GetMembers("Value").Single()).Type;
        }
        #endregion

        [TestCase("int", true)]
        [TestCase("int?", true)]
        [TestCase("int[,]", true)]
        [TestCase("int[][]", true)]
        [TestCase("IDiamond", true)]
        [TestCase("Outer<int>.Nested<string[]>", true)]
        [TestCase("System.Collections.Generic.Dictionary<string, int[]>", true)]
        [TestCase("Hidden", false)]
        [TestCase("Hidden[]", false)]
        [TestCase("Hidden.Nested", false)]
        [TestCase("Outer<int>.Hidden", false)]
        [TestCase("Outer<Hidden>.Nested<int>", false)]
        [TestCase("Outer<int>.Nested<Hidden>", false)]
        [TestCase("System.Collections.Generic.List<Hidden[]>", false)]
        [TestCase("RefLike", false)]
        [TestCase("StaticType", false)]
        [TestCase("MissingType", false)]
        [TestCase("dynamic", false)]
        [TestCase("T", false)]
        [TestCase("int*", false)]
        [TestCase("delegate*<void>", false)]
        public static void IsPublicType_ShouldRespectCompleteTypeAccessibility(string typeName, bool expected) => Assert.That
        (
            GetType(typeName).IsPublicType,
            Is.EqualTo(expected)
        );

        [Test]
        public static void IsPublicType_VoidShouldBeRejected() => Assert.That
        (
            CreateCompilation().GetSpecialType(SpecialType.System_Void).IsPublicType,
            Is.False
        );

        [Test]
        public static void IsPublicType_UnboundGenericShouldBeRejected() => Assert.That
        (
            CreateCompilation().GetTypeByMetadataName("Outer`1")!.ConstructUnboundGenericType().IsPublicType,
            Is.False
        );

        [TestCase("Model", new string[] { "Model", "Base", "Object" })]
        [TestCase("IDiamond", new string[] { "IDiamond", "ILeft", "IRight", "IRoot" })]
        public static void GetTypes_ShouldIncludeEachAncestorOnce(string typeName, string[] expected) => Assert.That
        (
            GetType(typeName).GetTypes().Select(static type => type.Name),
            Is.EqualTo(expected)
        );

        [TestCase("int[]")]
        [TestCase("dynamic")]
        [TestCase("T")]
        [TestCase("int*")]
        public static void GetTypes_NonNamedTypeShouldBeEmpty(string typeName) => Assert.That(GetType(typeName).GetTypes(), Is.Empty);

        [Test]
        public static void GetProperties_ShouldExposeOnlyPublicReadableInstanceProperties() => Assert.That
        (
            GetType("Model").GetProperties().Select(static property => $"{property.ContainingType.Name}.{property.Name}:{property.Type}"),
            Is.EqualTo((string[]) ["Model.Name:int", "Model.name:string", "Model.PrivateSetter:int", "Base.BaseOnly:int", "Base.Shadowed:int"])
        );

        [TestCase("Model", "Model.Name:int")]
        [TestCase("IDiamond", "IDiamond.Name:int")]
        public static void GetProperties_DerivedTypeShouldWinOverAncestors(string typeName, string expected) => Assert.That
        (
            GetType(typeName).GetProperties().Where(static property => property.Name is "Name").Select(static property => $"{property.ContainingType.Name}.{property.Name}:{property.Type}"),
            Is.EqualTo((string[]) [expected])
        );

        [Test]
        public static void GetProperties_ArrayShouldBeEmpty() => Assert.That(GetType("int[]").GetProperties(), Is.Empty);
    }
}
