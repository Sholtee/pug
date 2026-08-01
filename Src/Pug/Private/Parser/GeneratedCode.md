# Generated Parser Output

This document records the C# code that the parser is expected to generate for
representative PUG constructs. `xmlWriter` is the active `XmlWriter`.

## Elements

### Regular element

```pug
div
```

```csharp
xmlWriter.WriteStartElement("div");
// ...attribute declarations (when any)...
xmlWriter.WriteFullEndElement();
```

### Nested elements

```pug
div: span
```

```csharp
xmlWriter.WriteStartElement("div");
xmlWriter.WriteStartElement("span");
// ...child output...
xmlWriter.WriteFullEndElement();
xmlWriter.WriteFullEndElement();
```

### Nested element with a code statement

```pug
div
  //- str cannot be accessed outside the div block
  - string str = "PUG"
  span
```

```csharp
xmlWriter.WriteStartElement("div");
{
    string str = "PUG";
    xmlWriter.WriteStartElement("span");
    // ...child output...
    xmlWriter.WriteFullEndElement();
}
xmlWriter.WriteFullEndElement();
```

### Self-closing element

```pug
br/
```

```csharp
xmlWriter.WriteStartElement("br");
// ...attribute declarations (when any)...
xmlWriter.WriteEndElement();
```

### Static text content

```pug
div Text content
```

```csharp
xmlWriter.WriteStartElement("div");
xmlWriter.WriteString("Text content");
xmlWriter.WriteFullEndElement();
```

### Escaped expression

```pug
div= expression
```

```csharp
xmlWriter.WriteStartElement("div");
xmlWriter.WriteString((expression).ToString());
xmlWriter.WriteFullEndElement();
```

### Unescaped expression

```pug
div!= expression
```

```csharp
xmlWriter.WriteStartElement("div");
xmlWriter.WriteRaw((expression).ToString());
xmlWriter.WriteFullEndElement();
```

## Attributes

### Class

Values supplied through `&attributes(...)` are merged with explicitly declared
classes.

```pug
-
  string[] arrayClasses = ["class-2"];
  Dictionary<string, string> andAttrs = new() { ["class"] = "class-3" };

.class-1(class=arrayClasses)&attributes(andAttrs)
```

```csharp
string[] arrayClasses = ["class-2"];
Dictionary<string, string> andAttrs = new() { ["class"] = "class-3" };

// Evaluate the &attributes(...) expression once because its value is read
// more than once.
IDictionary andAttrs_0 = andAttrs;

xmlWriter.WriteClass(
    rawValueIndices: [0, 2],
    classes:
    [
        "class-1",
        arrayClasses,
        andAttrs_0.TryGetValue("class", out object? classValue)
            ? classValue
            : null
    ]);
```

### Style

Values supplied through `&attributes(...)` are merged with explicitly declared
styles.

```pug
-
  Dictionary<string, string> styles = new() { ["width"] = "100%" };
  Dictionary<string, string> andAttrs = new() { ["style"] = "position: absolute;" };

div(style=styles)&attributes(andAttrs)
```

```csharp
Dictionary<string, string> styles = new() { ["width"] = "100%" };
Dictionary<string, string> andAttrs = new() { ["style"] = "position: absolute;" };

// Evaluate the &attributes(...) expression once because its value is read
// more than once.
IDictionary andAttrs_0 = andAttrs;

xmlWriter.WriteStyle(
    rawValueIndices: [1],
    styles:
    [
        styles,
        andAttrs_0.TryGetValue("style", out object? styleValue)
            ? styleValue
            : null
    ]);
```

### Regular attributes with `&attributes`

Values supplied through `&attributes(...)` take precedence over explicitly
declared attributes with the same name. `class` and `style` are exceptions:
their values are merged as shown above.

```pug
- string attrValue = "xyz"

div(attr-1=attrValue)&attributes(new Dictionary<string, string> { ["attr-2"] = "value" })
```

```csharp
string attrValue = "xyz";
IDictionary andAttrs_0 = new Dictionary<string, string> { ["attr-2"] = "value" };

if (!andAttrs_0.Contains("attr-1"))
{
    xmlWriter.WriteAttributeString("attr-1", attrValue);
}

xmlWriter.WriteAttributes(andAttrs_0);
```

### Unescaped regular attribute
```pug
div(attr-1!=attrValue)
```

```csharp
xmlWriter.WriteRawAttribute("attr-1", attrValue);
```

## Statements

### each (with key)
```pug
each (string value, string key) in expression
  div
```

```csharp
foreach (KeyValuePair<string, string> kvp in IEnumerableExtensions.Each<string, string>(expression))
{
  string value = kvp.Value;
  string key = kvp.Key;

  xmlWriter.WriteStartElement("div");
  xmlWriter.WriteFullEndElement();
}
```

### each (without key)
```pug
each (string value) in expression
  div
```

```csharp
foreach (string value in IEnumerableExtensions.Each<string>(expression))
{
  xmlWriter.WriteStartElement("div");
  xmlWriter.WriteFullEndElement();
}
```

