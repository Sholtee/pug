# `ExtendsTokenProcessor` workflow

The processor resolves template inheritance by building one recursive layout from
the root template and applying each derived template as an ordered transformation
of that layout.

## 1. Read the template header

A template header consists of zero or more `using` directives followed
immediately by an optional `extends` directive:

```pug
using Pug.Models
using Pug.Components
extends layouts/page.pug
```

Processed `using` and `extends` tokens are removed from the template's token
stream. Required usings are returned separately as an ordered, distinct set.

## 2. Resolve the inheritance chain

Starting with the requested template, follow `extends` references until reaching
the first template that does not extend another template. That terminal template
is the root layout.

While walking the chain, the processor:

- collects the distinct required usings;
- records the extending templates as transformation layers; and
- tracks template identities and throws when an identity repeats, indicating a
  circular dependency.

The recorded layers are subsequently applied from the root's direct child toward
the originally requested template.

## 3. Split the root into layout parts

The root is represented as an ordered collection of parts. A part contains either
ordinary unnamed content or a named block slot.

For example:

```pug
.head
block head
  .default-content
.foot
block foot
```

becomes conceptually:

```text
[name: null,   tokens: .head]
[name: "head", tokens: .default-content]
[name: null,   tokens: .foot]
[name: "foot", tokens: empty]
```

Named parts also support direct lookup by slot name without duplicating the
stored part, for example through a keyed list or a name-to-index map.

## 4. Preserve nested blocks recursively

A block body is itself a layout and may contain further named slots:

```pug
block outer
  .outer-content
  block inner
    .inner-content
```

Keeping this recursive structure allows a derived template to replace `outer`
with content that introduces new extension points, which later descendants can
then target.

Replacing a slot removes its previous body and therefore removes every nested
slot owned by that body. Prepending or appending retains the existing body and
its nested slots while potentially introducing additional ones.

## 5. Apply extension layers

Each block in an extending template is an operation on a currently active named
slot:

- `replace` replaces the slot's current body;
- `prepend` inserts a body before the current body; and
- `append` inserts a body after the current body.

After a layer is applied, slots introduced by that layer are available to later
descendants. Slot lookup is therefore performed against the effective layout at
that point in the inheritance chain, rather than only against the original root.

## 6. Validate the effective layout

The processor enforces the following invariants:

- the inheritance chain is acyclic;
- active slot names are unique;
- duplicate block operations within one template are rejected; and
- every block operation targets an active slot, otherwise the processor throws
  for the unknown slot name.

## 7. Emit the composed template

Finally, the processor streams the transformed root layout in source order.
Unnamed parts are emitted directly, while named parts emit their current bodies
recursively. Directives and block wrappers consumed during composition are not
included in the resulting token stream.

In short:

```text
requested template
    -> resolve extends chain and usings
    -> parse the terminal root as a recursive layout
    -> apply extension layers from root to leaf
    -> stream the transformed layout
```
