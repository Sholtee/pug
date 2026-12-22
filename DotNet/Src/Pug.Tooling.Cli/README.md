# Pug.NET.Cli

**Preview** — For experimental use. Command-line options may change between previews.

`pugc` renders Pug templates to files from the command line. It requires the .NET 11 runtime.

Install the tool for your account.

```console
dotnet tool install --global Pug.NET.Cli --prerelease
```

Create `views/index.pug` containing `h1 Welcome`, then render it.

```console
pugc --template views/index.pug --output-directory dist
```

Open `dist/views/index.html` to see `<h1>Welcome</h1>`.

Run `pugc --help` for all options. For project-local installation, JSON models, batch rendering, and extensions, see the [pugc user guide](https://sholtee.github.io/pug/docs/Pug/pugc.html).
