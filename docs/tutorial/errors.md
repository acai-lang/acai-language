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
acai check demo/example.acai
```

The `check` command performs a lightweight syntax and block check without executing the source.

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
