# Input and Output

Use `show` to print a value and `call input(...)` to read text.

## Print values

```acai
show "Hello World!"
set name to "Alice"
show "Welcome, {name}!"
```

## Read input

```acai
set answer to call input("Favorite food? ")
show "You answered: {answer}"
```

## Strings

- Normal strings support `{variable}` interpolation.
- Raw strings use `r"..."` and do not interpolate.
- Use `#` or `/* ... */` for comments outside strings.

## Navigation

- [Introduction](introduction.md)
- [Control Flow](controlflow.md)
