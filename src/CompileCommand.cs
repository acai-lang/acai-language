using System.CommandLine;

namespace Acai.src;

public static class CompileCommand
{
    public static Command Create()
    {
        var command = new Command("compile", "Compile an Acai source file to a native executable.");
        var input = new Argument<FileInfo>("file") { Description = "Acai source file to compile." };
        var output = new Option<string?>("--output") { Description = "Output executable path." };
        output.Aliases.Add("-o");
        var cCompiler = new Option<string?>("--cc") { Description = "C compiler executable (defaults to CC, then the platform default)." };
        var linkArgs = new Option<string?>("--link-args") { Description = "Additional arguments passed to the native linker, such as external library flags." };
        var emitC = new Option<bool>("--emit-c") { Description = "Generate C source only; do not invoke the native compiler or linker." };
        command.Arguments.Add(input);
        command.Options.Add(output);
        command.Options.Add(cCompiler);
        command.Options.Add(linkArgs);
        command.Options.Add(emitC);

        command.SetAction(parseResult =>
        {
            try
            {
                var sourceFile = parseResult.GetValue(input);
                if (sourceFile is not { Exists: true } || !sourceFile.Extension.Equals(".acai", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Provide an existing .acai source file.");

                var outputPath = parseResult.GetValue(output) ?? Path.Combine(
                    sourceFile.DirectoryName ?? Directory.GetCurrentDirectory(),
                    Path.GetFileNameWithoutExtension(sourceFile.Name) + (OperatingSystem.IsWindows() ? ".exe" : ""));

                if (parseResult.GetValue(emitC))
                {
                    var generated = NativeCompiler.GenerateC(File.ReadAllText(sourceFile.FullName));
                    var cPath = Path.ChangeExtension(Path.GetFullPath(outputPath), ".c");
                    File.WriteAllText(cPath, generated);
                    Console.WriteLine($"Generated C source: {cPath}");
                    return;
                }

                NativeCompiler.CompileAsync(
                    sourceFile.FullName,
                    outputPath,
                    parseResult.GetValue(cCompiler),
                    parseResult.GetValue(linkArgs)).GetAwaiter().GetResult();
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine($"Compile error: {exception.Message}");
            }
        });

        return command;
    }
}
