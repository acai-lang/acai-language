# Errors and Debugging

Acai reports lexer, parser, and runtime errors in the console.

## Common mistakes

- A string or raw string missing its closing `"`.
- A block comment missing `*/`.
- Missing indentation after a block header.
- Inconsistent indentation between nested blocks.
- Using an undefined function or class.

## Check syntax

```powershell
acai check examples/hello.acai
```

The `check` command validates block indentation and performs static type checks without executing the source. It infers simple variable types from initial values, checks later assignments against those inferred types, and checks explicit annotations such as `set age: number to 32`. A failed check reports an error and exits with a nonzero status.

The interpreter also enforces explicit variable, parameter, and return type annotations when the relevant code runs. Available types include `number`, `string`, `boolean`, `list`, `dictionary`, `nothing`, and `any`.

## Debug values

Use `show` to inspect values:

```acai
set x to 1
show x
if x == 1
    show "Yes"
```

## Navigation

- [Control Flow](controlflow.md)
- [About Acai](../about.md)
