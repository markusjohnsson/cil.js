using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using CilJs.Ast;
using CilJs.JSAst;
using CilJs.Loading.Model;
using CilJs.Wasm;
using Managed.Reflection;

namespace CilJs.JsTranslation
{
    class AssemblyTranslator : AbstractTranslator
    {
        private readonly TypeTranslator typeTranslator;
        private readonly MethodTranslator methodTranslator;
        private readonly WasmTranslator wasmTranslator;

        public AssemblyTranslator(Context context, SourceMapBuilder sourceMapBuilder) : base(context, sourceMapBuilder)
        {
            typeTranslator = new TypeTranslator(context, sourceMapBuilder);
            methodTranslator = new MethodTranslator(context, sourceMapBuilder);
            wasmTranslator = new WasmTranslator(context, sourceMapBuilder);
        }

        public IEnumerable<JSStatement> Translate(List<CilAssembly> world, CilAssembly asm)
        {
            var name = "asm" + world.IndexOf(asm);
            var ifier = JSFactory.Identifier(name);

            var runtimeModuleName = context.Settings.RuntimeModuleName;

            if (runtimeModuleName != null)
            {
                if (context.Settings.TargetModuleMode == TargetModuleMode.CommonJS)
                {
                    yield return new JSVariableDelcaration
                    {
                        Name = "CILJS",
                        ForceDeclaration = true,
                        Value = JSFactory.Call(
                            JSFactory.Identifier("require"),
                            JSFactory.String(runtimeModuleName))
                    }.ToStatement();
                }
                else if (context.Settings.TargetModuleMode == TargetModuleMode.EcmaScript)
                {
                    yield return new JSImportAllStatement
                    {
                        ModuleName = runtimeModuleName,
                        ImportName = "CILJS"
                    };
                }
            }
            else
            {
                yield return new JSVariableDelcaration
                {
                    Name = "CILJS",
                    ForceDeclaration = true,
                    Value = JSFactory.Identifier("window", "CILJS")
                }.ToStatement();
            }

            yield return new JSVariableDelcaration
            {
                Name = name,
                ForceDeclaration = true,
                Value = new JSObjectLiteral()
            }.ToStatement();
            yield return new JSVariableDelcaration
            {
                Name = "asm",
                ForceDeclaration = true,
                Value = JSFactory.Identifier(name)
            }.ToStatement();

            foreach (var refAsm in asm.ReflectionAssembly.GetReferencedAssemblies())
                yield return new JSVariableDelcaration
                {
                    Name = "asm" + world.TakeWhile(c => c.ReflectionAssembly.GetName().FullName != refAsm.FullName).Count(),
                    ForceDeclaration = true,
                    Value = JSFactory.Call(JSFactory.Identifier("CILJS", "findAssembly"), JSFactory.Literal(refAsm.Name))
                }.ToStatement();

            foreach (var s in GetBody(world, asm).Select(JSFactory.Statement))
                yield return s;

            foreach (var s in TranslateToWasm(asm))
                yield return s;

            if (context.Settings.TargetModuleMode == TargetModuleMode.CommonJS)
            {
                yield return new JSIfStatement
                {
                    Condition = JSFactory.Binary(JSFactory.Identifier("typeof module"), "!=", JSFactory.Literal("undefined")),
                    Statements =
                    {
                        JSFactory
                            .Assignment(
                                JSFactory.Identifier("module", "exports"),
                                ifier)
                            .ToStatement()
                    }
                };
            }
            else if (context.Settings.TargetModuleMode == TargetModuleMode.EcmaScript)
            {
                yield return new JSExportDefaultStatement
                {
                    Expression = ifier
                };
            }
        }

        private IEnumerable<JSStatement> TranslateToWasm(CilAssembly asm)
        {
            var mod = wasmTranslator.Translate(asm);
            if (mod.Functions.Count == 0)
                yield return new JSEmptyExpression().ToStatement();
            
            var wat = new StringBuilder();
            var emitter = new Emitter(new Formatting(), new StringWriter(wat));
            mod.Emit(emitter);
            var outputStream = new MemoryStream();
            var wasmBinary = new WasmBinaryEmitter(outputStream);
            wasmBinary.EmitModule(mod);
            outputStream.Seek(0, SeekOrigin.Begin);
            var base64 = Convert.ToBase64String(outputStream.ToArray());
            var wasmText = wat.ToString();
            yield return JSFactory
                .Assignment(
                    JSFactory.Identifier("asm", "wat"),
                    new JSTemplateStringLiteral(wasmText))
                .ToStatement();
            yield return JSFactory
                .Assignment(
                    JSFactory.Identifier("asm", "wasm"),
                    new JSTemplateStringLiteral(base64)).ToStatement();
        }

        private IEnumerable<JSExpression> GetBody(List<CilAssembly> world, CilAssembly asm)
        {
            yield return JSFactory
                .Assignment(
                    JSFactory.Identifier("asm", "FullName"),
                    JSFactory.Literal(asm.ReflectionAssembly.FullName));

            foreach (var type in asm.Types)
            {
                if (type.IsIgnored || type.IsInterface)
                    continue;

                foreach (var method in type.Methods)
                {
                    var function = methodTranslator.Translate(asm, type, method);

                    if (function == null)
                        continue;

                    var rmtd = method.ReflectionMethod;
                    var mtdInfo = rmtd as MethodInfo;

                    yield return new JSLineComment
                    {
                        Text =
                        string.Format("{0}{1} {2}.{3}{4}({5}) ",
                            rmtd.IsStatic ? "static " : "",
                            mtdInfo != null ? mtdInfo.ReturnType.ToString() : null,
                            method.DeclaringType.Name,
                            method.Name,
                            rmtd.IsGenericMethod ? "<" + string.Join(",", rmtd.GetGenericArguments().Select(g => g.Name)) + ">" : "",
                            string.Join(",", rmtd.GetParameters().Select(p => p.ParameterType.Name)))
                    };

                    var accessor = JSFactory.Identifier("asm", GetMethodIdentifier(method.ReflectionMethod));

                    var initializer = methodTranslator.GetInitializer(asm, type, method);

                    JSExpression firstCallFunction = null;

                    if (initializer != null)
                    {
                        firstCallFunction = methodTranslator.GetFirstCallInitializer(asm, type, method);

                        yield return JSFactory
                            .Assignment(
                                JSFactory.Identifier("asm", GetMethodIdentifier(method.ReflectionMethod) + "_init"),
                                initializer)
                            .ToStatement();
                    }

                    yield return JSFactory
                        .Assignment(
                            accessor,
                            firstCallFunction ?? function)
                        .ToStatement();

                    if (firstCallFunction != null)
                    {
                        yield return JSFactory
                            .Assignment(
                                JSFactory.Identifier("asm", GetMethodIdentifier(method.ReflectionMethod) + "_"),
                                function);
                    }

                    if (method.IsAssemblyStatic)
                    {
                        Debug.Assert(method.ReflectionMethod.IsStatic);

                        var name = method.AssemblyStaticName ?? method.Name;

                        yield return JSFactory
                            .Assignment(
                                new JSPropertyAccessExpression
                                {
                                    Host = new JSIdentifier { Name = "asm" },

                                    // CHECKER TODO: check that there are no name conflicts for Assembly Statics

                                    Property = name
                                },
                                accessor);
                    }

                    // if (WasmTranslator.ShouldTranslate(method.ReflectionMethod as MethodInfo))
                    // {
                    //     var sb = new StringBuilder();
                    //     var emitter = new Emitter(new Formatting(), new StringWriter(sb));
                    //     wasmTranslator.Translate(asm, method).Emit(emitter);
                    //     var waText = sb.ToString();
                    //     yield return JSFactory
                    //         .Assignment(
                    //             new JSPropertyAccessExpression
                    //             {
                    //                 Host = new JSIdentifier { Name = "asm" },
                    //                 Property = GetMethodIdentifier(method.ReflectionMethod) + "_wasm"
                    //             },
                    //             new JSRaw
                    //             {
                    //                 Value = "`\n" + waText + "`"
                    //             });
                    // }
                }
            }

            foreach (var t in asm.Types)
            {
                if (t.IsIgnored)
                    continue;

                yield return JSFactory
                    .Assignment(
                        new JSPropertyAccessExpression
                        {
                            Host = new JSIdentifier { Name = "asm" },
                            Property = t.ReflectionType.FullName
                        },
                        typeTranslator.Translate(t));
            }

            if (asm.EntryPoint != null)
            {
                yield return JSFactory
                    .Assignment(
                        JSFactory.Identifier("asm", "entryPoint"),
                        JSFactory.Identifier("asm", "x" + asm.EntryPoint.MetadataToken.ToString("x")));
            }

            yield return JSFactory
                .Call(
                    JSFactory.Identifier("CILJS", "declareAssembly"),
                    JSFactory.Literal(asm.ReflectionAssembly.GetName().Name),
                    JSFactory.Identifier("asm"));
        }
    }
}