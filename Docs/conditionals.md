# Conditionals

Pug.NET supports `if`, `else if`, `else`, and `unless`. Conditions are C# Boolean
expressions:

```pug
if User.IsAdministrator
  p Administrator
else if User.IsAuthenticated
  p Signed in
else
  p Guest
```

`unless` negates its condition:

```pug
unless Disabled
  button Save
```

Conditional bodies may contain any ordinary Pug statements. Use block
expansion for a single inline statement:

```pug
if IsVisible: p Visible
else: p Hidden
```

Conditions normally end at the physical line break. See
[multiline C# expressions](data-and-csharp.md#c-expressions) for explicit
continuation.
