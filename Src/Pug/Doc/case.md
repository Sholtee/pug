# Case

`case` selects a branch by matching a value. Each `when` uses a C# constant
pattern compatible with that value:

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

Only one `default` section is allowed. It can appear anywhere among the branches
and runs when no `when` matches. Case branches may use block expansion for a
single statement:

```pug
case Status
  when OrderStatus.Ready: p Ready
  default: p Unknown
```
