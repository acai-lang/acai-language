# Introduction to Acai

Acai is a human-friendly language for scripts and small programs.

## Acai syntax

Acai uses indentation to group blocks instead of braces or semicolons:

```acai
set name to "Acai"
show "Hello {name}!"
if name == "Acai"
    show "Welcome!"
```

Indent with spaces or tabs (tabs count as four spaces). Keep indentation levels consistent. Parentheses remain for function arguments and math grouping.

Comments can use `#` or `/* ... */`:

```acai
# This line is ignored.
set count to 3 /* inline block comment */
```

## Interpreter and compiler

- Run a source file with the interpreter: `acai examples/hello.acai`.
- Compile supported source with: `acai compile examples/native/hello-native.acai`.
- Features unsupported by native compilation remain available through the interpreter.

## Start with

- [Control Flow](controlflow.md)
- [Input / Output](inputoutput.md)
- [Variables and Data](datastructure.md)
- [Functions](functions.md)
- [Classes](classes.md)
- [Examples](../../examples/)

## Navigation

- [Home](../main.md)
- [Contents](../contents.md)
