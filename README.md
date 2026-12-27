# 🍇 Acai Programming Language

Acai is a human-friendly programming language with a .NET interpreter and an experimental native compiler. The interpreter runs the full language implementation; the native compiler currently supports a smaller documented subset.

## Syntax

Acai accepts conversational assignment and familiar operators:

```acai
set name to "Acai"
set count = 3
show "Hello {name}!"
if count >= 3 then
 show "Ready"
else
 show "Not ready"
end
```

## Run a program

Run a source file with the Acai runtime:

```powershell
dotnet run -- demo/example.acai
```

## Compile a native executable

The `compile` command translates supported Acai source to C, compiles that C to an object file, then links a platform-native executable. The output format is provided by the selected native toolchain (PE on Windows, Mach-O on macOS, ELF on Linux).

```powershell
dotnet run -- compile demo/native-compiler.acai
```

Choose an output path, or generate C without compiling:

```powershell
dotnet run -- compile demo/native-compiler.acai --output build/native-demo.exe
dotnet run -- compile demo/native-compiler.acai --emit-c --output build/native-demo
```

Native compilation requires a C compiler and linker:

- Windows: MSVC Build Tools (`cl.exe`), available from a Developer Command Prompt.
- macOS: Clang from Xcode Command Line Tools.
- Linux: GCC or Clang.

By default, Acai uses `CC` if set, otherwise `cl` on Windows or `cc` on macOS/Linux. Override the compiler with `--cc`. Extra linker arguments can be passed with `--link-args`.

The native compiler currently supports `show`, `set`, numbers, strings, simple variable interpolation, arithmetic, comparisons, `call input(...)`, `if/else`, `repeat while/until`, and `for` loops. Functions, classes, imports, object properties, and loop control statements are not yet implemented in the native backend. Use the interpreter for programs that need those features.

## Check a program

```powershell
dotnet run -- check demo/native-compiler.acai
```

## Update Acai

```powershell
dotnet run -- update --channel stable
dotnet run -- update --channel beta
```

See [update documentation](docs/installing/updating.md) for channels, platform behavior, and the update matrix format.

## Project status

The native compiler is an early backend and does not yet compile every feature supported by the interpreter. Contributions and bug reports are welcome through the project repository.
