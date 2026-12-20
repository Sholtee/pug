/********************************************************************************
* ITypeSymbolExtensionsTests.cs                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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
        private static CSharpCompilation CreateCompilation(string source = "") => CSharpCompilation.Create
        (
            "TypeSymbolTests",
            [CSharpSyntaxTree.ParseText(source)],
            new DependencyCollector
            (
                new AssemblyReferenceProvider()
            ).MetadataReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true)
        );

        private static ITypeSymbol GetType(string typeName, string source = "")
        {
            CSharpCompilation compilation = CreateCompilation($"{source} public unsafe class Probe<T> {{ public {typeName} Value; }}");
            IFieldSymbol field = (IFieldSymbol) compilation
                .GetTypeByMetadataName("Probe`1")!
                .GetMembers("Value")
                .Single();
            return field.Type;
        }
        #endregion

        [Test]
        public static void ToFullyQualifiedName_ShouldExpandNullableTypeArguments() => Assert.That
        (
            GetType("System.Collections.Generic.List<int?>").ToFullyQualifiedName(),
            Is.EqualTo("global::System.Collections.Generic.List<global::System.Nullable<global::System.Int32>>")
        );

        // Generators must reject unsupported symbols even while the consumer compilation contains errors.
        [TestCase("int", true, "")]
        [TestCase("int?", true, "")]
        [TestCase("int[,]", true, "")]
        [TestCase("int[][]", true, "")]
        [TestCase("IModel", true, "public interface IModel {}")]
        [TestCase("Outer<int>.Nested<string[]>", true, "public class Outer<T> { public class Nested<U> {} }")]
        [TestCase("System.Collections.Generic.Dictionary<string, int[]>", true, "")]
        [TestCase("Hidden", false, "internal class Hidden {}")]
        [TestCase("Hidden[]", false, "internal class Hidden {}")]
        [TestCase("Hidden.Nested", false, "internal class Hidden { public class Nested {} }")]
        [TestCase("Outer<int>.Hidden", false, "public class Outer<T> { private class Hidden {} }")]
        [TestCase("Outer<Hidden>.Nested<int>", false, "public class Outer<T> { public class Nested<U> {} } internal class Hidden {}")]
        [TestCase("Outer<int>.Nested<Hidden>", false, "public class Outer<T> { public class Nested<U> {} } internal class Hidden {}")]
        [TestCase("System.Collections.Generic.List<Hidden[]>", false, "internal class Hidden {}")]
        [TestCase("RefLike", false, "public ref struct RefLike {}")]
        [TestCase("StaticType", false, "public static class StaticType {}")]
        [TestCase("MissingType", false, "")]
        [TestCase("dynamic", false, "")]
        [TestCase("T", false, "")]
        [TestCase("int*", false, "")]
        [TestCase("delegate*<void>", false, "")]
        public static void IsPublicType_ShouldRespectCompleteTypeAccessibility(string typeName, bool expected, string source) => Assert.That
        (
            GetType(typeName, source).IsPublicType,
            Is.EqualTo(expected)
        );

        [Test]
        public static void IsPublicType_ShouldRejectVoid() => Assert.That
        (
            CreateCompilation().GetSpecialType(SpecialType.System_Void).IsPublicType,
            Is.False
        );

        [Test]
        public static void IsPublicType_ShouldRejectUnboundGeneric() => Assert.That
        (
            CreateCompilation("public class Model<T> {}")
                .GetTypeByMetadataName("Model`1")!
                .ConstructUnboundGenericType().IsPublicType,
            Is.False
        );

        [TestCase("", "int[]", new string[] { "Array", "Object" })]
        [TestCase("public interface IModel {} public class Base {} public class Model : Base, IModel {}", "Model", new string[] { "Model", "Base", "Object" })]
        [TestCase("public interface IRoot {} public interface ILeft : IRoot {} public interface IRight : IRoot {} public interface IDiamond : ILeft, IRight {}", "IDiamond", new string[] { "IDiamond", "ILeft", "IRight", "IRoot" })]
        public static void GetTypes_ShouldIncludeEachAncestorOnce(string source, string typeName, string[] expected) => Assert.That
        (
            GetType(typeName, source)
                .GetTypes()
                .Select(static type => type.Name),
            Is.EqualTo(expected)
        );

        [TestCase("dynamic")]
        [TestCase("T")]
        [TestCase("int*")]
        public static void GetTypes_ShouldReturnEmptyForTypeWithoutNamedHierarchy(string typeName) => Assert.That(GetType(typeName).GetTypes(), Is.Empty);

        [TestCase("public int Value { get; }")]
        [TestCase("public int Value { get; private set; }")]
        public static void GetProperties_ShouldIncludePublicReadableInstanceProperty(string property) => Assert.That
        (
            GetType("Model", $"public class Model {{ {property} }}")
                .GetProperties()
                .Select(static item => item.Name),
            Is.EqualTo((string[]) ["Value"])
        );

        [TestCase("private int Value { get; }")]
        [TestCase("protected int Value { get; }")]
        [TestCase("internal int Value { get; }")]
        [TestCase("public static int Value { get; }")]
        [TestCase("public int Value { set {} }")]
        [TestCase("public int Value { private get; set; }")]
        [TestCase("public int this[int index] => index;")]
        public static void GetProperties_ShouldExcludeIneligibleProperty(string property) => Assert.That
        (
            GetType("Model", $"public class Model {{ {property} }}").GetProperties(),
            Is.Empty
        );

        [Test]
        public static void GetProperties_ShouldExcludeExplicitInterfaceImplementation() => Assert.That
        (
            GetType("Model", "public interface IModel { int Value { get; } } public class Model : IModel { int IModel.Value => 1; }").GetProperties(),
            Is.Empty
        );

        [Test]
        public static void GetProperties_ShouldDistinguishNamesByCase() => Assert.That
        (
            GetType("Model", "public class Model { public int Name { get; } public int name { get; } }")
                .GetProperties()
                .Select(static property => property.Name),
            Is.EqualTo((string[]) ["Name", "name"])
        );

        [Test]
        public static void GetProperties_ShouldOrderPropertiesFromDerivedToBase() => Assert.That
        (
            GetType("Model", "public class Base { public int Inherited { get; } } public class Model : Base { public int Own { get; } }")
                .GetProperties()
                .Select(static property => $"{property.ContainingType.Name}.{property.Name}"),
            Is.EqualTo((string[]) ["Model.Own", "Base.Inherited"])
        );

        [Test]
        public static void GetProperties_ShouldUseReadableAncestorWhenDerivedGetterIsPrivate() => Assert.That
        (
            GetType("Model", "public class Base { public int Value { get; } } public class Model : Base { public new int Value { private get; set; } }")
                .GetProperties()
                .Select(static property => $"{property.ContainingType.Name}.{property.Name}"),
            Is.EqualTo((string[]) ["Base.Value"])
        );

        [TestCase("public class Base { public string Name { get; } } public class Model : Base { public new int Name { get; } }")]
        [TestCase("public interface IBase { string Name { get; } } public interface Model : IBase { new int Name { get; } }")]
        public static void GetProperties_ShouldPreferDerivedDeclaration(string source) => Assert.That
        (
            GetType("Model", source)
                .GetProperties()
                .Select(static property => $"{property.ContainingType.Name}.{property.Name}:{property.Type}"),
            Is.EqualTo((string[]) ["Model.Name:int"])
        );

        [Test]
        public static void GetProperties_ShouldIncludeInheritedArrayProperties() => Assert.That
        (
            GetType("int[,]")
                .GetProperties()
                .Select(static property => property.Name),
            Does.Contain("Length").And.Contain("Rank")
        );
    }
}
