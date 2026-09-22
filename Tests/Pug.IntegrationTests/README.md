# Pug integration tests

This project verifies the consumer experience against a freshly created NuGet package. It intentionally uses a `PackageReference` to `Pug`; `Pug.Tests` uses a `ProjectReference` for unit testing the current source tree.

Before restore, the project packs `Src/Pug` in Release mode into `Artifacts/NuGet` and clears `Pug` from its dedicated `.nuget/integration-packages` cache. `NuGet.Config` maps the `Pug` package to that local feed.

## Assembly isolation

The package assembly and the assembly built for unit tests do not overwrite one another. Repository-wide output paths include both the project name and target framework:

```text
BIN/Debug/Pug.Tests/<target-framework>/Pug.dll
BIN/Debug/Pug.IntegrationTests/<target-framework>/Pug.dll
```

`Scripts/Run-Tests.ps1` also runs the test projects sequentially in separate test hosts. Avoid running multiple integration-test restores concurrently because they recreate the same local feed and package-cache entry.

Do not replace the package reference with a project reference; doing so would stop these tests from validating the packaged consumer experience.
