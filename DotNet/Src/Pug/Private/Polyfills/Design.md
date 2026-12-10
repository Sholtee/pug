# Polyfills Design

This module supplies the language support types needed to build PUG against
.NET Standard 2.0. The declarations are compiled into PUG itself; there is no
polyfill generator or additional runtime dependency.

## Components

| Component | Purpose |
| --- | --- |
| Compiler markers | Support init-only setters, required-member contracts, and closed hierarchies. |
| Union contract | Identifies union types and exposes their stored case values. |
| Nullable-analysis attributes | Describe conditional non-null results and methods that never return. |
| Index and range values | Support indexing from the end and slicing while preserving the framework's offset and bounds semantics. |
