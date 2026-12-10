# Shared npm dependencies

Declare tools used by both the SDK and its tests in [Node/package.json](package.json). These include TypeScript, the Node.js type definitions, ESLint, and the TypeScript ESLint parser.

Keep tools used by only one project in its own `package.json`. The [SDK](Src/Pug.NodeSdk/package.json) declares its schema generator, and the [test project](Tests/Pug.NodeSdk.Tests/package.json) declares Vitest and its coverage provider.

The SDK and test scripts run ESLint and TypeScript directly from `Node/node_modules/`. npm searches each project’s `node_modules/.bin` first, so an old launcher such as `eslint.cmd` can hide the shared tool and point to a package that’s no longer installed locally.

## When npm install runs

You can [build the SDK](Src/Pug.NodeSdk/README.md#build-and-run) from a fresh checkout without running `npm install` manually. Three targets in [Directory.Build.targets](Directory.Build.targets) handle installation at different times.

- `RestoreNodePackages` installs each project’s dependencies in its own directory before the JavaScript SDK checks them.
- `RestoreNodeTestPackages` triggers that same check for the test project during solution restore so Visual Studio Test Explorer can discover Vitest tests before the first build.
- `RestoreNodeBuildTools` installs shared tools in `Node/` before linting. It waits for project references to finish building so the SDK and its tests don’t run `npm install` in the shared directory at the same time.

## When dependencies need reinstalling

After a successful install, MSBuild writes a stamp (`NodeInstallStamp`) in that directory’s `node_modules`. The stamp identifies the operating system (`NodePlatform`) because some packages include native binaries. MSBuild reports both Linux and macOS as `Unix`, so the targets distinguish macOS explicitly.

The JavaScript SDK checks only `package.json`. The targets also check `package-lock.json` and `node_modules/.package-lock.json`. Together, these three files form `NodeInstallInput`. MSBuild runs `npm install` if the current platform’s stamp is missing or any input is newer. This catches manual installs and switches between operating systems that replace native binaries without changing `package.json`.
