# Installation

PUG is distributed as [`Pug.NET`](https://www.nuget.org/packages/Pug.NET) on
NuGet.

## .NET CLI

Run this command from the directory that contains your project file:

```console
dotnet add package Pug.NET
```

If only a prerelease version is available, include the prerelease option:

```console
dotnet add package Pug.NET --prerelease
```

## Package Manager Console

In the Visual Studio Package Manager Console, run:

```powershell
Install-Package Pug.NET
```

## Project file

You can also add the package reference directly to your project file. Replace
`VERSION` with the version you want to use:

```xml
<ItemGroup>
  <PackageReference Include="Pug.NET" Version="VERSION" />
</ItemGroup>
```

The package targets .NET Standard 2.0 and .NET Standard 2.1. After installation,
continue with [runtime compilation](compilation.md) or
[source-generated templates](source-generation.md).
