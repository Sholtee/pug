/********************************************************************************
* bundle.mts                                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
import { resolve } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

export const bundle: string = process.env.PUG_NODE_SDK_DIR ?? fileURLToPath(new URL("../../../BIN/Debug/Pug.NodeSdk/", import.meta.url));

interface BundleModules {
  "connection.mjs": typeof import("../../../Src/Pug.NodeSdk/src/connection.mjs");
  "index.mjs": typeof import("../../../Src/Pug.NodeSdk/src/index.mjs");
  "framing.mjs": typeof import("../../../Src/Pug.NodeSdk/src/framing.mjs");
}

export function importModule<Name extends keyof BundleModules>(name: Name): Promise<BundleModules[Name]> {
  return import(pathToFileURL(resolve(bundle, name)).href);
}
