# Acai Changelog

This changelog records Acai releases in reverse chronological order.

## Version 1.0.0

Acai 1.0.0 is the first major stable release of the human-friendly Acai programming language. It brings together the interpreter, a limited native compiler, a standalone updater, and a browser-playground runtime.

### Language

- Added a readable, indentation-based syntax for grouping code. Blocks do not need braces, `then`, `end`, or semicolons.
- Added conversational variable assignment with either `set name to value` or `set name = value`.
- Added `show` output, string interpolation with `{expression}`, and raw strings using the `r"..."` prefix.
- Added `if`, `else if`, and `else` conditional blocks.
- Added `repeat while`, `repeat until`, and range-based `for` loops, with `continue` and `stop` loop control.
- Added logical operators: `and`, `or`, and `not`.
- Added arithmetic operators for addition, subtraction, multiplication, division, modulo (`%`), and exponentiation (`^` or `**`), as well as comparison operators.
- Added list literals, dictionary literals, indexing, nested access and updates, and for-each loops over lists, dictionary keys, and strings.
- Added functions with parameters, optional type annotations, default parameter values, return values, and return type annotations.
- Added classes with constructor parameters, default values, instance properties, and `self`.
- Added `try`, `catch`, and `finally` blocks for handling runtime errors.
- Added explicit variable type annotations and inference for supported values. Available built-in types include `number`, `string`, `boolean`, `list`, `dictionary`, `nothing`, and `any`.
- Added built-in `input`, `append`, and `length` functions.
- Added `#` line comments and `/* ... */` block comments.

### Interpreter and static checking

- Added the `acai <file.acai>` command to execute Acai source files.
- Added `acai check <file.acai>` for indentation, syntax-pattern, and static type checks. Type-check failures return a nonzero status.
- Added runtime validation for explicitly typed variables, function parameters, and function return values.
- Added configurable execution-step and parser-depth limits, plus injectable input and output streams for embedding the runtime in the browser playground.
- Improved runtime diagnostics for invalid arithmetic, division by zero, invalid collection indexes, missing dictionary keys, and unsupported collection operations.

### Native compiler

- Added `acai compile` to translate the supported Acai subset to C and build native executables.
- Added C-source-only generation with `--emit-c`, output selection with `--output`, custom compiler selection with `--cc` or `CC`, and optional linker arguments with `--link-args`.
- Added Windows PE and Linux ELF output support.
- Added bundled Tiny C Compiler (TCC) toolchains to the Windows and Linux release packages.
- Native compilation intentionally supports a smaller language subset than the interpreter. Unsupported constructs report a diagnostic; use the interpreter for programs requiring the full language.

### Releases, updater, and playground

- Added self-contained Windows and Linux release builds with the .NET runtime bundled, so users do not need to install .NET separately.
- Added a standalone updater and channel selection for stable and beta releases.
- Added GitHub Releases REST API lookup for the latest release and its matching platform package.
- Added automatic update-channel inference from `metadata/VERSION`, with explicit `--channel stable` and `--channel beta` overrides.
- Added persistent package downloads in the per-user Acai `downloads` directory.
- Added the `Acai.Playground.Runtime.dll` release asset for the browser-based Acai playground.
- Added `acai bugreport` to prepare a GitHub issue report for user review and submission.

### Documentation and examples

- Added tutorials for syntax, input/output, control flow, data, functions, classes, checking, and errors.
- Added categorized, runnable examples under `examples/`, covering basic syntax, control flow, collections, functions, error handling, and the native compiler subset.
- Added Windows installer and Linux tarball packaging with documentation, metadata, native toolchains, and curated examples.

### Known limitations

- The native compiler does not implement every interpreter feature. In particular, use the interpreter for logical operators, collections, for-each loops, typed functions, classes, imports, exception handling, or other unsupported constructs.
- Type inference in `acai check` is static and limited to expressions whose types can be determined from the source. The interpreter enforces explicit annotations at runtime.
- The browser playground runs Acai through its dedicated runtime assembly and may have different host input/output behavior from the command-line application.

## Version 0.2.0-beta.1 (beta)

- Introduced a secure updater and fresh-install workflow for channel-based installs (`stable` and `beta`).
- Added staged patch application and binary assembly to safely update running executables.
- Updated release selection to use GitHub's Releases REST API and locate the matching platform asset.
- Added platform-aware fresh-install packages for Windows (`.exe`) and Linux (`.tar.gz`).
- Made `metadata/VERSION` the source for the installed version and default update channel.

## Version 0.1

- Established the initial Acai language runtime and early language examples.
- Began the interpreter, syntax, and documentation that subsequent beta and stable releases expanded.

## Navigation

- [Acai 1.0.0](1.0.0.md)
- [What's New](main.md)
- [Contents](../contents.md)
