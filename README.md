# 🍇 Acai Programming Language

Acai is a human-friendly programming language with a .NET interpreter and an experimental native compiler. The interpreter runs the full language implementation; the native compiler currently supports a smaller documented subset.

## Syntax

Acai accepts conversational assignment and familiar operators:

```acai
set name to "Acai"
set count = 3
show "Hello {name}!"
if count >= 3
 show "Ready"
else
 show "Not ready"
```

Blocks begin on the next line and are delimited by indentation. Use tabs or spaces consistently; Acai treats a tab as four spaces. No `then`, `end`, or curly braces are needed for blocks. Parentheses remain available for function arguments and math grouping.

Use `#` for a comment through the end of a line, or `/* ... */` for a comment spanning lines:

```acai
# This is a line comment.
set count to 3 # This is an inline comment.

/* This comment can
 span multiple lines. */
show "Comment markers inside strings, like # and /* */, are text."
```

## Run a program

Run a source file with the Acai runtime:

```powershell
dotnet run -- examples/hello.acai
```

The [Acai playground](https://acai-lang.github.io/playground/) runs `.acai` programs in a browser sandbox. Published releases include an `Acai.Playground.Runtime.dll` asset; the browser build uses the release-tagged lexer and token definitions.

## Compile a native executable

The `compile` command translates supported Acai source to C, compiles that C to an object file, then links a platform-native executable (PE on Windows, ELF on Linux).

```powershell
dotnet run -- compile examples/hello.acai
```

Choose an output path, or generate C without compiling:

```powershell
dotnet run -- compile examples/hello.acai --output build/native-hello.exe
dotnet run -- compile examples/hello.acai --emit-c --output build/native-hello
```

The Windows and Linux release packages include the matching Tiny C Compiler (TCC), so native compilation does not require users to install a separate C toolchain. Acai searches for bundled TCC by default. Set `CC` or pass `--cc` to use another compiler. Extra linker arguments can be passed with `--link-args`.

Release builds are self-contained and include the .NET runtime for both Acai and its updater. Users do not need to install .NET to run the packaged application. Building Acai from source requires the .NET 10 SDK.

The native compiler currently supports `show`, `set`, numbers, strings, simple variable interpolation, arithmetic, comparisons, `call input(...)`, `if/else`, `repeat while/until`, and `for` loops. Functions, classes, imports, object properties, and loop control statements are not yet implemented in the native backend. Use the interpreter for programs that need those features.

## Check a program

```powershell
dotnet run -- check examples/hello.acai
```

The checker performs static checks for inferred variable types and explicit type annotations. The interpreter additionally supports logical operators, lists and dictionaries, modulo and exponentiation, for-each loops, typed functions with default parameters, and `try/catch/finally`. These newer constructs are interpreted but are not supported by the native compiler yet. See the [language tutorials](docs/contents.md), run `examples/hello.acai` to get started, or try the complete [language-features example](examples/language-features.acai).

## Update Acai

```powershell
dotnet run -- update --channel stable
dotnet run -- update --channel beta
```

See [update documentation](docs/installing/updating.md) for channel selection, download locations, and platform behavior.

## Report a bug

Run `acai bugreport` to enter a title, description, and optional local screenshot/proof file paths. Acai opens a prefilled GitHub issue form for review; you must attach proof files in the browser and submit the issue yourself. The report will be public, and local file paths are not shared.

```powershell
acai bugreport
```

## Project status

The native compiler is an early backend and does not yet compile every feature supported by the interpreter. Contributions and bug reports are welcome through the project repository.
