/********************************************************************************
* DataPropertyFlagsTests.cs                                                     *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Linq;
using System.Reflection;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Pug.CodeAnalysis.Tests
{
    using Compilation;

    [TestFixture]
    internal sealed class DataPropertyFlagsTests
    {
        #region Private
        private ref struct Buffer
        {
        }

        private interface IModel
        {
            int Number { get; }

            string Text { get; }

            DateTime Timestamp { get; }

            ref int Reference { get; }

            ref readonly int ReadOnlyReference { get; }

            Buffer Values { get; }

            ref Buffer ValuesReference { get; }
        }

        private static TestCaseData[] PropertyReturnCases =>
        [
            new TestCaseData(nameof(IModel.Number), DataPropertyFlags.None),
            new TestCaseData(nameof(IModel.Text), DataPropertyFlags.None),
            new TestCaseData(nameof(IModel.Timestamp), DataPropertyFlags.None),
            new TestCaseData(nameof(IModel.Reference), DataPropertyFlags.ByRefOrRefLike),
            new TestCaseData(nameof(IModel.ReadOnlyReference), DataPropertyFlags.ByRefOrRefLike),
            new TestCaseData(nameof(IModel.Values), DataPropertyFlags.ByRefOrRefLike),
            new TestCaseData(nameof(IModel.ValuesReference), DataPropertyFlags.ByRefOrRefLike)
        ];
        #endregion

        [TestCaseSource(nameof(PropertyReturnCases))]
        public static void For_ShouldClassifyPropertyReturnsAtRuntime(string name, DataPropertyFlags expected)
        {
            PropertyInfo property = typeof(IModel).GetProperty(name)!;

            Assert.That(DataPropertyFlags.For(property), Is.EqualTo(expected));
        }

        [TestCaseSource(nameof(PropertyReturnCases))]
        public static void For_ShouldClassifyPropertyReturnsDuringSourceGeneration(string name, DataPropertyFlags expected)
        {
            DependencyCollector dependencies = new
            (
                new AssemblyReferenceProvider()
            );
            dependencies.AddType(typeof(IModel));
            CSharpCompilation compilation = CSharpCompilation.Create
            (
                "PropertyFlagsTests",
                references: dependencies.MetadataReferences
            );
            IPropertySymbol symbol = (IPropertySymbol) compilation
                .GetTypeByMetadataName(typeof(IModel).FullName!)!
                .GetMembers(name)
                .Single();

            Assert.That(DataPropertyFlags.For(symbol), Is.EqualTo(expected));
        }
    }
}
