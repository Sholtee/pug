/********************************************************************************
* TypeExtensionsTests.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace Pug.CodeAnalysis.Tests
{
    [TestFixture]
    internal sealed class TypeExtensionsTests
    {
        private interface IRoot;

        private interface IParent : IRoot;

        // The base is listed first, but IParent's properties take precedence.
        private interface IModel : IRoot, IParent;

        private interface ISibling : IRoot;

        private interface IDiamond : IParent, ISibling;

        private class ModelBase<T>
        {
            internal sealed class Nested<TValue>;
        }

        private sealed class Model : ModelBase<int>, IModel;

        [TestCase(typeof(Model), new Type[] { typeof(Model), typeof(ModelBase<int>), typeof(object) })]
        [TestCase(typeof(IModel), new Type[] { typeof(IModel), typeof(IParent), typeof(IRoot) })]
        public static void GetModelTypes_ShouldVisitEachModelTypeOnceBeforeItsBases(Type modelType, Type[] expected) =>
            Assert.That(modelType.GetModelTypes(), Is.EqualTo(expected));

        [Test]
        public static void GetModelTypes_ShouldVisitBothParentsBeforeTheirSharedBase() => Assert.That
        (
            typeof(IDiamond).GetModelTypes(),
            Is.EquivalentTo(new[] { typeof(IDiamond), typeof(IParent), typeof(ISibling), typeof(IRoot) })
        );

        [TestCase(typeof(int), new string[] { "System", "Int32" })]
        [TestCase(typeof(Dictionary<string, int>), new string[] { "System", "Collections", "Generic", "Dictionary" })]
        [TestCase(typeof(List<int>.Enumerator), new string[] { "Enumerator" })]
        [TestCase(typeof(ModelBase<>.Nested<>), new string[] { "Nested" })]
        public static void GetDelimitedName_ShouldReturnNameComponentsWithoutGenericArity(Type type, string[] expected) =>
            Assert.That(type.GetDelimitedName(), Is.EqualTo(expected));

        [TestCase(typeof(Model), typeof(TypeExtensionsTests))]
        [TestCase(typeof(Dictionary<string, int>.KeyCollection.Enumerator), typeof(Dictionary<string, int>.KeyCollection))]
        [TestCase(typeof(ModelBase<>.Nested<>), typeof(ModelBase<>))]
        [TestCase(typeof(ModelBase<int>.Nested<string>), typeof(ModelBase<int>))]
        public static void GetEnclosingType_ShouldPreserveTheEnclosingTypeArguments(Type type, Type expected) =>
            Assert.That(type.GetEnclosingType(), Is.EqualTo(expected));

        [TestCase(typeof(int), new Type[] { })]
        [TestCase(typeof(Dictionary<string, int>), new Type[] { typeof(string), typeof(int) })]
        [TestCase(typeof(List<int>.Enumerator), new Type[] { })]
        [TestCase(typeof(ModelBase<int>.Nested<string>), new Type[] { typeof(string) })]
        public static void GetOwnGenericArguments_ShouldReturnOnlyArgumentsDeclaredByTheType(Type type, Type[] expected) =>
            Assert.That(type.GetOwnGenericArguments(), Is.EqualTo(expected));

        [Test]
        public static void GetOwnGenericArguments_ShouldReturnOnlyTheNestedDefinitionParameters() => Assert.That
        (
            typeof(ModelBase<>.Nested<>)
                .GetOwnGenericArguments()
                .Select(static argument => argument.Name),
            Is.EqualTo(new[] { "TValue" })
        );
    }
}
