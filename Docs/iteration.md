# Iteration

Pug.NET provides `each` for enumerating .NET collections and `while` for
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

For dictionaries and sequences of matching `KeyValuePair<TKey, TValue>` values,
the second declaration receives the key and the first receives the value:

```pug
each (Product product, string sku) in ProductsBySku
  article(data-sku=sku)= product.Name
```

JSON objects follow the dictionary rules. A value-only loop receives the member
values. A second binding receives the normalized `string` key for each member.

```pug
each (dynamic Value, string Key) in JsonData.child
  p #{Key}:#{Value}

each (dynamic Value, int Index) in ((System.Collections.IDictionary)JsonData.child).Values
  p #{Index}:#{Value}
```

The optional `else` body renders when the source contains no values:

```pug
each (Product product) in Products
  article= product.Name
//- Show a message for an empty list
else
  p No products
```

Always specify the binding type; untyped bindings and `var` are not supported.

## While

`while` accepts a C# Boolean expression and requires a Pug body:

```pug
while enumerator.MoveNext()
  p= enumerator.Current
```

Both iteration forms support block expansion for a single statement.
