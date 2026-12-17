/********************************************************************************
* TemplateCompilerTests.Accessibility.cs                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    internal static partial class TemplateCompilerTests
    {
        #region Private
        private const string c_accessAttributeName = "System.Runtime.CompilerServices.IgnoresAccessChecksToAttribute";

        private const string c_explicitInternalMember = "p= global::Pug.Compilation.Tests.TemplateData.InternalTitle";

        private const string c_explicitPrivateAccess =
            "p= Caption + global::Pug.Compilation.Tests.TemplateCompilerTests.InaccessibleModel.GetPrivateCaption()";

        private sealed class InaccessibleModel
        {
            private static string GetPrivateCaption() => new InaccessibleModel().PrivateCaption;

            private string PrivateCaption { get; } = " secret";

            public string Caption { get; } = "Public";
        }
        #endregion

        // InaccessibleModel is private to this fixture, so the generated assembly cannot access it.
        // Even literal markup requires an accessible model type and must report CS0122 here.
        [Test]
        public static void TemplateChecking_ShouldReportInaccessibleModel([Values] bool diagnosticsOnly)
        {
            TemplateDiagnostics result = diagnosticsOnly ? s_compiler.GetDiagnosticsText<InaccessibleModel>("p Text") : s_compiler.CompileText<InaccessibleModel>("p Text");

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(result.Diagnostics, Has.Some.Property(nameof(Diagnostic.Code)).EqualTo("CS0122"));
            });
        }

        // TemplateData.InternalTitle is static, so EmptyModel is sufficient.
        // Using TemplateData as the model would implicitly reference its assembly.
        [Test]
        public static void TemplateChecking_ShouldRejectExplicitInternalAccessByDefault([Values] bool diagnosticsOnly)
        {
            CompilationOptions options = TestCompilationOptions.Default with { References = [typeof(TemplateData).Assembly] };
            TemplateCompiler compiler = new(options);

            TemplateDiagnostics result = diagnosticsOnly ? compiler.GetDiagnosticsText<EmptyModel>(c_explicitInternalMember) : compiler.CompileText<EmptyModel>(c_explicitInternalMember);

            Assert.That(result.IsSuccess, Is.False);
        }

        [Test]
        public static void GetDiagnostics_ShouldAcceptExplicitPrivateAccessWhenEnabled()
        {
            CompilationOptions options = TestCompilationOptions.Default with { IgnoreAccessibility = true };
            TemplateCompiler compiler = new(options);

            TemplateDiagnostics result = compiler.GetDiagnosticsText<InaccessibleModel>(c_explicitPrivateAccess);

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
        }

        [Test]
        public static void GetDiagnostics_ShouldExcludePrivatePropertiesFromBareModelVariables()
        {
            CompilationOptions options = TestCompilationOptions.Default with { IgnoreAccessibility = true };
            TemplateCompiler compiler = new(options);

            TemplateDiagnostics result = compiler.GetDiagnosticsText<InaccessibleModel>("p= PrivateCaption");

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(result.Diagnostics, Has.Some.Property(nameof(Diagnostic.Code)).EqualTo("CS0103"));
            });
        }

        [Test]
        public static async Task Compile_ShouldRenderExplicitPrivateAccessWhenEnabled()
        {
            CompilationOptions options = TestCompilationOptions.Default with { IgnoreAccessibility = true };
            TemplateCompiler compiler = new(options);
            CompilationResult<InaccessibleModel> result = compiler.CompileText<InaccessibleModel>(c_explicitPrivateAccess);

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            Assert.That
            (
                await result.RenderDelegate!
                    .RenderStringAsync
                    (
                        new InaccessibleModel(),
                        RenderOptions.Default
                    )
                    .ConfigureAwait(false),
                Is.EqualTo("<p>Public secret</p>")
            );
        }

        [Test]
        public static async Task Compile_ShouldRenderNonPublicMemberFromExplicitReference()
        {
            CompilationOptions options = TestCompilationOptions.Default with
            {
                IgnoreAccessibility = true,
                References = [typeof(TemplateData).Assembly]
            };
            TemplateCompiler compiler = new(options);
            CompilationResult<EmptyModel> result = compiler.CompileText<EmptyModel>(c_explicitInternalMember);

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            Assert.That
            (
                await result.RenderDelegate!
                    .RenderStringAsync(EmptyModel.Instance, RenderOptions.Default)
                    .ConfigureAwait(false),
                Is.EqualTo("<p>Internal</p>")
            );
        }

        [Test]
        public static void Compile_ShouldDefineInternalAccessAttributeInGeneratedAssembly()
        {
            CompilationOptions options = TestCompilationOptions.Default with { IgnoreAccessibility = true };
            TemplateCompiler compiler = new(options);
            CompilationResult<InaccessibleModel> result = compiler.CompileText<InaccessibleModel>(c_explicitPrivateAccess);

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));

            Assembly generated = result.RenderDelegate!.Method.DeclaringType!.Assembly;
            Type attributeType = generated.GetType(c_accessAttributeName, throwOnError: true)!;
            PropertyInfo assemblyName = attributeType.GetProperty("AssemblyName")!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(attributeType.IsNotPublic, Is.True);
                    Assert.That(attributeType.Assembly, Is.SameAs(generated));
                    Assert.That(typeof(TemplateCompiler).Assembly.GetType(c_accessAttributeName), Is.Null);
                    Assert.That
                    (
                        generated.GetCustomAttributes(attributeType, inherit: false).Select(grant => assemblyName.GetValue(grant)),
                        Does.Contain(typeof(InaccessibleModel).Assembly.GetName().Name)
                    );
                }
            );
        }

        [Test]
        public static void Compile_ShouldOmitAccessAttributesByDefault()
        {
            CompilationResult<EmptyModel> result = s_compiler.CompileText<EmptyModel>("p Text");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));

            Assembly generated = result.RenderDelegate!.Method.DeclaringType!.Assembly;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(generated.GetType(c_accessAttributeName), Is.Null);
                    Assert.That
                    (
                        generated.CustomAttributes.Select(attribute => attribute.AttributeType.FullName),
                        Does.Not.Contain(c_accessAttributeName)
                    );
                }
            );
        }
    }
}
