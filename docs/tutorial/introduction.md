# Introduction to Acai

Acai is a human-friendly language for scripts and small programs.

## Acai syntax

Acai uses readable keywords instead of braces or semicolons:

```acai
set name to "Acai"
show "Hello {name}!"
```

Comments can use `#` or `/* ... */`:

```acai
# This line is ignored.
set count to 3 /* inline block comment */
```

## Interpreter and compiler

- Run a source file with the interpreter: `acai demo/example.acai`.
- Compile supported source with: `acai compile demo/native-compiler.acai`.
- Features unsupported by native compilation remain available through the interpreter.

## Start with

- [Control Flow](controlflow.md)
- [Input / Output](inputoutput.md)
- [Variables and Data](datastructure.md)
- [Classes](classes.md)

## Navigation

- [Home](../main.md)
- [Contents](../contents.md)
