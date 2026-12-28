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
- `-`, `*`, and `/` perform arithmetic.
- `==`, `!=`, `<`, `<=`, `>`, and `>=` compare values.

## Object-style data

Classes create instances with properties:

```acai
set person to call Person("John", 28)
show person.name
```

## Navigation

- [Classes](classes.md)
- [Errors and Debugging](errors.md)
