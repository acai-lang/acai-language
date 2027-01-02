# Variables and Data

Acai stores values in simple named variables.

## Creating variables

```acai
set age to 32
set greeting to "Hello"
set total = 12 + 5
```

## Strings and numbers

- `+` concatenates strings or adds numbers.
- `-`, `*`, `/`, and `%` perform arithmetic.
- `^` or `**` raises a number to a power.
- `==`, `!=`, `<`, `<=`, `>`, and `>=` compare values.
- `and`, `or`, and `not` combine or invert truth values.

Use an optional type annotation when declaring a variable. `acai check` infers types from simple initial values and reports incompatible reassignments:

```acai
set age: number to 32
set name: string = "Ada"
set active: boolean to true
set age to 33
```

Supported annotation names are `number`, `string`, `boolean`, `list`, `dictionary`, `nothing`, and `any`. Use the `null` literal for a `nothing` value. The interpreter enforces declared variable types at runtime too.

## Lists and dictionaries

Lists use square brackets and zero-based indexes:

```acai
set scores to [10, 20, 30]
show scores[1]
set scores[1] to 25
call append(scores, 40)
show call length(scores)
```

Dictionaries use quoted string keys and curly braces. Curly braces are for dictionary literals, not block delimiters:

```acai
set person to {"name": "Ada", "role": "engineer"}
show person["name"]
set person["role"] to "mathematician"
show call length(person)
```

`for item in dictionary` iterates over its keys. `length` also accepts strings.

## Object-style data

Classes create instances with properties:

```acai
set person to call Person("John", 28)
show person.name
```

## Navigation

- [Classes](classes.md)
- [Errors and Debugging](errors.md)
