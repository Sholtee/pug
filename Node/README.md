# Shared npm dependencies

Declare tools used by both the SDK and its tests in [Node/package.json](package.json). These include TypeScript, the Node.js type definitions, ESLint, and the TypeScript ESLint parser.

Keep tools used by only one project in its own `package.json`. The [SDK](Src/Pug.NodeSdk/package.json) declares its schema generator, and the [test project](Tests/Pug.NodeSdk.Tests/package.json) declares Vitest and its coverage provider.

During a [build](Src/Pug.NodeSdk/README.md#build-and-run), the `RestoreNodeBuildTools` target in [Directory.Build.targets](Directory.Build.targets) runs `npm install` in `Node/` when needed. Each project installs its own dependencies locally.

When npm runs a script, it adds `node_modules/.bin` from the project and its parent directories to `PATH`. That’s how the SDK’s `compile` script finds `tsc` in `Node/node_modules/.bin` without merging the three `package.json` files or using npm workspaces.
