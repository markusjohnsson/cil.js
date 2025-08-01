using System.Text;
using CilJs;
using CilJs.Wasm;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var server = builder.Build();

server.UseStaticFiles(); // <-- this is the key line
server.MapFallbackToFile("index.html");

// Configure the HTTP request pipeline.
if (server.Environment.IsDevelopment())
{
    server.UseSwagger();
    server.UseSwaggerUI();
}

server.UseHttpsRedirection();

server
    .MapPost(
        "/transpile",
        (TranspileRequest request) =>
        {
            var programText = request.ProgramText;
            if (string.IsNullOrWhiteSpace(programText))
            {
                return Results.BadRequest(new { Message = "Program text cannot be empty." });
            }
            var (resultText, errors) = Transpile(programText, request.Settings);

            return Results.Ok(new
            {
                Message = "Transpilation successful",
                Result = resultText,
                Errors = errors
            });
        })
    .WithName("PostTranspile")
    .WithOpenApi();

server
    .MapGet(
        "/transpiletest",
        () =>
        {
            var programText = @"public class Program { public static int WASM_Add(int a, int b) { return a + b; } public static void Main() { System.Console.WriteLine(""Hello World""); } }";

            var (resultText, errors) = Transpile(programText, new TranspileSettings(true, true));

            return Results.Ok(new
            {
                Message = "Transpilation successful",
                Result = resultText,
                Errors = errors
            });


        })
    .WithName("PostTranspileTest")
    .WithOpenApi();


server.Run();

(string resultText, List<string> errors) Transpile(string programText, TranspileSettings userSettings)
{
    using var programOutput = new MemoryStream();
    var errors = new List<string>();
    var outputName = "TranspiledProgram.exe";
    try
    {
        CSharpToCil(programText, outputName, programOutput, errors);
    }
    catch (Exception ex)
    {
        errors.Add($"Exception during transpilation: {ex.Message}");
    }

    if (errors.Count > 0)
        return (string.Empty, errors);

    programOutput.Seek(0, SeekOrigin.Begin);

    using var writer = new StringWriter();
    var settings = new CompileSettings();
    settings.AddAssembly(Path.GetFullPath("./assets/mscorlib.dll"), translate: false);
    settings.AddAssembly(stream: programOutput, assemblyPath: outputName, translate: true);
    settings.TextWriter = writer;
    settings.OutputRuntimeJs = false;
    settings.OutputFileName = "TranspiledProgram.js";
    settings.OutputILComments = userSettings.IlComments;
    settings.TargetModuleMode = TargetModuleMode.EcmaScript;
    settings.KeepFlatExpressions = userSettings.FlatExpressions;
    settings.RuntimeModuleName = null;  //"../CilJs.Runtime/Runtime";

    var compiler = new Compiler(settings);
    var result = compiler.Compile();

    return (writer.ToString(), errors);
}

void CSharpToCil(string programText, string outputName, Stream output, List<string> errors)
{
    var compilation = CSharpCompilation.Create(
        Path.GetFileNameWithoutExtension(outputName),
        syntaxTrees: [CSharpSyntaxTree.ParseText(programText)],
        references: [MetadataReference.CreateFromFile(Path.GetFullPath("./assets/mscorlib.dll"))],
        options: new CSharpCompilationOptions(OutputKind.ConsoleApplication)
            .WithAllowUnsafe(true));

    var results = compilation.Emit(output);

    if (results.Success == false)
    {
        errors.AddRange(
            results
                .Diagnostics
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .Select(
                    error => string.Format("Line number {0}, Error Number: {1}, '{2};",
                        error.Location.GetLineSpan().StartLinePosition.Line,
                        error.Id,
                        error.GetMessage())));
    }

}

record TranspileSettings(bool FlatExpressions, bool IlComments);
record TranspileRequest(string ProgramText, TranspileSettings Settings);