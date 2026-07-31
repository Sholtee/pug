## Elements

### Regular
```pug
div
```

```csharp
writer.WriteStartElement("div");
//  ...attribute declarations (when any)...
writer.WriteFullEndElement();
```

### Nested
```pug
div: span
```

```csharp
writer.WriteStartElement("div");
writer.WriteStartElement("span");
...
writer.WriteFullEndElement();
writer.WriteFullEndElement();
```

### Nested with statement
```pug
div
  //- cannot be accessed outside the div block
  - string str = "PUG"
  span
```

```csharp
writer.WriteStartElement("div");
{
  string str = "PUG";
  writer.WriteStartElement("span");
  ...
  writer.WriteFullEndElement();
}
writer.WriteFullEndElement();
```

### Self closing
```pug
br/
```

```csharp
writer.WriteStartElement("br");
//  ...attribute declarations (when any)...
writer.WriteEndElement();
```

### Text content
```pug
div Text content
```

```csharp
writer.WriteStartElement("div");
writer.WriteString("Text content")
writer.WriteFullEndElement();
```

### Text content (rendered expression)
```pug
div=expression
```

```csharp
writer.WriteStartElement("div");
writer.WriteString((expression).ToString())
writer.WriteFullEndElement();
```

### Text content (raw rendered expression)
```pug
div!=expression
```

```csharp
writer.WriteStartElement("div");
writer.WriteRaw((expression).ToString())
writer.WriteFullEndElement();
```

## Attributes

### Class
Value from `andAttribuges` merged with existing classes

```pug
-
  string[] arrayClasses = ["class-2"];
  Dictionary<string, string> andAttrs = new() { ["class"] = "class-3" };

.class-1(class=arrayClasses)&attributes(andAttrs)
```

```csharp
string[] arrayClasses = ["class-2"];
Dictionary<string, object> andAttrs = new() { ["class"] = "class-3" };

// The expression within &attributes(...) not necessarily a variable reference. Since we don't want to evaluate the expression
// every time we use it we store its value in a dedicated variable
IDictionary andAttrs_XXXlocalNameXXX = andAttrs;

xmlWriter.WriteClass(rawValueIndices: [0, 2], classes: ["class-1", arrayClasses, andAttrs_XXXlocalNameXXX.TryGetValue("class", out object cls) ? cls : null])
```

### Style
Value from `andAttribuges` merged with existing styles

```pug
-
  Dictionary<string, string> styles = new() { ["width"] = "100%" };
  Dictionary<string, string> andAttrs = new() { ["style"] = "position: absolute;" };

div(style=styles)&attributes(andAttrs)
```

```csharp
Dictionary<string, object> styles = new() { ["width"] = "100%" };
Dictionary<string, object> andAttrs = new() { ["style"] = "position: absolute;" };

// The expression within &attributes(...) not necessarily a variable reference. Since we don't want to evaluate the expression
// every time we use it we store its value in a dedicated variable
IDictionary andAttrs_XXXlocalNameXXX = andAttrs;

xmlWriter.WriteStyle(rawValueIndices: [1], styles: [styles, andAttrs_XXXlocalNameXXX.TryGetValue("style", out object stl) ? stl : null])
```

### Regular (+andAttrs)
Value from `andAttributes` has the priority (unless it is `class` or `style`)

```pug
- string attrValue = "xyz"

div(attr-1=attrValue)&attributes(Dictionary<string, string> { ["att-2"] = "value" })
```

```csharp
string attrValue = "xyz";
IDictionary andAttrs_XXXlocalNameXXX = new Dictionary<string, object> { ["att-2"] = "value" };

if (!andAttrs_XXXlocalNameXXX.Contains("attr-1"))
{
  xmlWriter.WriteAttributeString("attr-1", attrValue)
}

xmlWriter.WriteAttributes(andAttrs_XXXlocalNameXXX);
```

### Regular (+no escape)
```pug
div(attr-1!=attrValue)
```

```csharp
xmlWriter.WriteRawAttribute("attr-1", attrValue)
```