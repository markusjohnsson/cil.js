using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.Extensions.DependencyModel;
using Microsoft.CodeAnalysis.Emit;
using System.Text;

namespace CilJs.TestRunner
{
    public class TestRunner
    {
        private string workingDir;
        private IJavaScriptRunner scriptRunner;

        public TestRunner(string workingDir)
        {
            this.workingDir = workingDir;
            this.scriptRunner = new NodeScriptRunner();
        }

        class Ref
        {
            public string path;
            public bool translate = true;
            public bool sourceMap = true;
        }

        private static string jsCorlibText;

        private static readonly object corlibGate = new object();

        public TestResult CompileAndRun(string csFile, bool writeToFile)
        {
            var errors = new List<string>();

            var clrRefs = new List<Ref>();
            var ciljsRefs = new List<Ref>();

            var corlib = GetCorlibPath();
            var corlibOutput = Path.Combine(workingDir, "corlib.ciljs.js");

            var timings = new List<Timing>();
            var time = Stopwatch.StartNew();

            lock (corlibGate)
            {
                if (jsCorlibText == null)
                {
                    // translate corlib only if it, or the compiler, or testrunner has been built since last run
                    if (!File.Exists(corlibOutput) ||
                        File.GetLastWriteTime(corlib) > File.GetLastWriteTime(corlibOutput) ||
                        File.GetLastWriteTime(typeof(Compiler).GetTypeInfo().Assembly.Location) > File.GetLastWriteTime(corlibOutput) ||
                        File.GetLastWriteTime(typeof(TestRunner).GetTypeInfo().Assembly.Location) > File.GetLastWriteTime(corlibOutput))
                    {
                        CilToJavaScript(corlib, null, null, corlibOutput, null, ciljsRefs, errors, sourceMaps: true);

                        if (errors.Any())
                        {
                            return new TestResult { Errors = errors };
                        }

                    }

                    jsCorlibText = File.ReadAllText(corlibOutput);
                }
            }

            timings.Add(new Timing("Translate corlib: ", time.ElapsedMilliseconds));

            var dd = typeof(Enumerable).GetTypeInfo().Assembly.Location;
            var coreDir = Directory.GetParent(dd);

            clrRefs.Add(new Ref { path = Path.Combine(Directory.GetCurrentDirectory(), "System.Runtime.dll"), translate = false });
            clrRefs.Add(new Ref { path = Path.Combine(Directory.GetCurrentDirectory(), "System.Runtime.Extensions.dll"), translate = false });
            clrRefs.Add(new Ref { path = Path.Combine(Directory.GetCurrentDirectory(), "System.Console.dll"), translate = false });
            clrRefs.Add(new Ref { path = Path.Combine(Directory.GetCurrentDirectory(), "System.Reflection.dll"), translate = false });

            ciljsRefs.Add(new Ref { path = corlib, translate = false });

            string clrProgramOutputName = null;
            string ciljsProgramOutputName = null;
            string csProgramFile = null;

            var success = true;

            csProgramFile = Path.Combine(workingDir, csFile);
            ciljsProgramOutputName = csProgramFile + ".ciljs.exe";
            clrProgramOutputName = csProgramFile + ".clr.exe";

            string jsOutput = null;
            string exeOutput = null;

            time.Restart();

            // Compile CLR-version of exe
            var programStream = new MemoryStream();

            // using (var programOutput = File.OpenWrite(clrProgramOutputName))
            CSharpToCil(csProgramFile, clrProgramOutputName, clrRefs, programStream, null, errors);

            timings.Add(new Timing("Compile C# for CLR: ", time.ElapsedMilliseconds));

            if (errors.Any())
            {
                errors.Add("Failed to compile for CLR");
                success = false;
                goto DONE;
            }

            time.Restart();

            int exeExitCode;
            // exeOutput = ExecuteExe(clrProgramOutputName, out exeExitCode);
            exeOutput = ExecuteAssembly(programStream, out exeExitCode);

            timings.Add(new Timing("Run on CLR: ", time.ElapsedMilliseconds));

            time.Restart();

            // Compile CilJs-version of exe
            using (var programOutput = new MemoryStream())
            using (var pdbOutput = new MemoryStream())
            {
                CSharpToCil(csProgramFile, ciljsProgramOutputName, ciljsRefs, programOutput, pdbOutput, errors);

                timings.Add(new Timing("Compile C# for ciljs: ", time.ElapsedMilliseconds));

                if (errors.Any())
                {
                    errors.Add("Failed to compile for ciljs");
                    success = false;
                    goto DONE;
                }

                programOutput.Seek(0, SeekOrigin.Begin);
                pdbOutput.Seek(0, SeekOrigin.Begin);

                time.Restart();

                var stringWriter = new StringWriter();
                var sourceMapWriter = new StringWriter();
                var entryPoint = CilToJavaScript(
                    ciljsProgramOutputName,
                    programOutput,
                    pdbOutput,
                    ciljsProgramOutputName + ".js",
                    stringWriter,
                    ciljsRefs,
                    errors);

                var ciljsProgram = stringWriter.ToString();

                timings.Add(new Timing("Translate to JS: ", time.ElapsedMilliseconds));

                if (errors.Any())
                {
                    success = false;
                    goto DONE;
                }

                if (writeToFile)
                    File.WriteAllText(ciljsProgramOutputName + ".js", ciljsProgram);

                time.Restart();

                int jsExitCode;
                jsOutput = scriptRunner.ExecuteJs(
                    jsCorlibText,
                    ciljsProgram,
                    entryPoint,
                    out jsExitCode,
                    errors);

                timings.Add(new Timing("Run JS: ", time.ElapsedMilliseconds));

                if (exeExitCode != jsExitCode)
                {
                    success = false;
                    errors.Add(string.Format("ERROR: Exit codes not equal (clr: {0} js: {1})", exeExitCode, jsExitCode));
                }

                if (exeOutput != jsOutput)
                {
                    success = false;
                    //errors.Add(string.Format("ERROR: Outputs not equal\nCLR:\n{0}\nJS:\n{1}", exeOutput, jsOutput));
                    errors.Add("ERROR: Outputs not equal");
                }

            }

        DONE:
            return new TestResult
            {
                File = csProgramFile.Substring(workingDir.Length),
                Errors = errors,
                TestSuccess = success,
                JsOutput = !success ? jsOutput : "",
                ClrOutput = !success ? exeOutput : "",
                Timings = timings
            };
        }

        private string GetCorlibPath()
        {
            return Path.Combine(workingDir, @"../../CilJs.Corlib/mscorlib.dll");
        }

        private string ExecuteAssembly(MemoryStream assembly, out int exitCode)
        {
            var original = Console.Out;

            var outWriter = new StringWriter();
            Console.SetOut(outWriter);

            assembly.Seek(0, SeekOrigin.Begin);

            try
            {

                var loader = new AssemblyLoader();
                var ourAssembly = loader.LoadFromStream(assembly);
                
                // var type = ourAssembly.GetType("Program");
                var main = ourAssembly.EntryPoint; //type.GetTypeInfo().GetDeclaredMethod("Main");

                exitCode = (int?)main.Invoke(null, new object[] { }) ?? 0;
                return outWriter.ToString();
            }
            catch (Exception e)
            {

                exitCode = 1;
                return e.ToString();
            }
            finally
            {
                Console.SetOut(original);
            }

        }

        public class AssemblyLoader : AssemblyLoadContext
        {
            // Not exactly sure about this
            protected override Assembly Load(AssemblyName assemblyName)
            {
                var deps = DependencyContext.Default;
                var res = deps.CompileLibraries.Where(d => d.Name.Contains(assemblyName.Name)).ToList();
                var assembly = Assembly.Load(new AssemblyName(res.First().Name));
                return assembly;
            }
        }

        private string CilToJavaScript(
            string mainAssemblyName,
            Stream mainAssembly,
            Stream pdbStream,
            string outputName,
            TextWriter writer,
            List<Ref> refs,
            List<string> errors,
            TextWriter sourceMapWriter = null,
            bool sourceMaps = false)
        {
            try
            {
                var settings = new CompileSettings();

                foreach (var r in refs)
                    settings.AddAssembly(r.path, translate: r.translate, sourceMap: sourceMaps);

                settings.OutputRuntimeJs = false;

                if (mainAssembly != null)
                    settings.AddAssembly(stream: mainAssembly, pdbStream: pdbStream, assemblyPath: mainAssemblyName, translate: true);
                else
                    settings.AddAssembly(mainAssemblyName, translate: true, sourceMap: sourceMaps);

                settings.OutputFileName = outputName;
                settings.TextWriter = writer;
                settings.SourceMapTextWriter = sourceMapWriter;
                settings.OutputILComments = true;
                settings.TargetModuleMode = TargetModuleMode.EcmaScript;
                settings.RuntimeModuleName = "../CilJs.Runtime/lib/Runtime.js"; 

                var compiler = new Compiler(settings);

                var result = compiler.Compile();
                return result.EntryPointAssembly;
            }
            catch (Exception e)
            {
                errors.Add(e.Message + "\n" + e.StackTrace);
            }

            return null;
        }

        private void CSharpToCil(string csFile, string outputName, List<Ref> refs, Stream output, Stream pdbOutput, List<string> errors)
        {
            var mrefs = refs.Select(r => MetadataReference.CreateFromFile(r.path));

            var compilation = CSharpCompilation.Create(
                Path.GetFileNameWithoutExtension(outputName),
                syntaxTrees: new[] { CSharpSyntaxTree.ParseText(File.ReadAllText(csFile), path: Path.GetFullPath(csFile), encoding: Encoding.UTF8) },
                references: mrefs.ToArray(),
                options: new CSharpCompilationOptions(OutputKind.ConsoleApplication)
                    .WithAllowUnsafe(true)

                    );

            var results = compilation.Emit(
                output,
                pdbOutput,
                options: new EmitOptions(debugInformationFormat: DebugInformationFormat.PortablePdb));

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
    }
}