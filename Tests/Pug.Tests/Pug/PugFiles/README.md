# Pug compilation fixtures

The fixtures in this directory are adapted from the
[official Pug test cases](https://github.com/pugjs/pug/tree/c323ed3e630b931bc04790efb509d34ac5927040/packages/pug/test/cases).

Each runnable case has a `.pug` input and a matching `.html` snapshot. The test
fixture discovers HTML snapshots, allowing auxiliary Pug templates without an HTML
file to be used by future include and inheritance cases.

Expected output uses the compact form emitted by this implementation. Only line
endings and the snapshot file's final newline are ignored during comparison.
