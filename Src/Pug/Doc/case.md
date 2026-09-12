# Case

`case` compiles to a C# `switch`. Each `when` value is therefore a C# constant
pattern compatible with the case expression:

```pug
case Status
  when OrderStatus.Ready
    p Ready
  when OrderStatus.Pending
    p Pending
  default
    p Unknown
```

A body-less `when` groups its label with the next section:

```pug
case Count
  when 0
  when 1
    p At most one
  default
    p Many
```

Only one `default` section is allowed. It may appear anywhere in the template;
the generated C# places it after the other switch sections. Case branches may
use block expansion for a single statement:

```pug
case Status
  when OrderStatus.Ready: p Ready
  default: p Unknown
```
