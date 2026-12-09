/********************************************************************************
* eslint.config.mjs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
import tsParser from "@typescript-eslint/parser";

export default [
  { ignores: ["**/*.d.mts"] },
  {
    files: ["src/**/*.mts"],
    languageOptions: { parser: tsParser },
    rules: {
      "no-restricted-syntax": [
        "error",
        {
          // TypeScript forbids annotations on for-in and for-of bindings.
          selector: ":not(ForInStatement, ForOfStatement) > VariableDeclaration[kind=/^(const|let)$/] > VariableDeclarator:not([id.typeAnnotation])",
          message: "Add an explicit type annotation to this variable declaration.",
        },
      ],
    },
  },
];
