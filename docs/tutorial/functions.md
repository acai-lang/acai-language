# Functions

Define functions with `make function`. Parameters may have optional type annotations and default values, and a return type can be declared after the parameter list:

```acai
make function greet(name: string, greeting: string = "Hello"): string
    return "{greeting}, {name}!"

show call greet("Ada")
show call greet("Grace", "Welcome")
```

Call functions with parentheses and comma-separated arguments. Parameters without defaults are required. The `acai check` command checks argument counts and compares statically known argument types with declared parameter types; the runtime also validates arguments and declared return types when the function is called.

The built-in `input` function reads a line from the console:

```acai
set answer to call input("What is your name? ")
show "Hello {answer}"
```

Use `return` to pass a value back to the caller.

## Navigation

- [Variables and Data](datastructure.md)
- [Control Flow](controlflow.md)
- [Errors and Debugging](errors.md)
