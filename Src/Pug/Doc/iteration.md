# Iteration

PUG provides `each` for enumerating .NET collections and `while` for
condition-controlled iteration.

## Each

Declare each binding with an explicit C# type inside parentheses:

```pug
each (Product product) in Products
  article= product.Name
```

An optional second declaration receives a zero-based `int` index for ordinary
sequences:

```pug
each (Product product, int index) in Products
  article(data-index=index)= product.Name
```

For dictionaries, the second declaration receives the key and the first
receives the value:

```pug
each (Product product, string sku) in ProductsBySku
  article(data-sku=sku)= product.Name
```

The optional `else` body renders when the source contains no values:

```pug
each (Product product) in Products
  article= product.Name
else
  p No products
```

Untyped bindings and `var` are rejected because generated surrounding C# may
need the declared type outside the immediate iteration statement.

## While

`while` accepts a C# Boolean expression and requires a PUG body:

```pug
while enumerator.MoveNext()
  p= enumerator.Current
```

Both iteration forms support block expansion for a single statement.
