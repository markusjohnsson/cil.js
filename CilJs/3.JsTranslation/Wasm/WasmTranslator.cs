
using System;
using System.Collections.Generic;
using System.Linq;
using CilJs.Ast;
using CilJs.JsTranslation;
using CilJs.Loading.Model;
using Managed.Reflection;

namespace CilJs.Wasm
{
    class WasmTranslator : AbstractTranslator
    {

        public WasmTranslator(Context context, SourceMapBuilder sourceMapBuilder) : base(context, sourceMapBuilder)
        {
        }

        public WasmModule Translate(CilAssembly assembly)
        {
            var wasmModule = new WasmModule("WasmModule");
            var allMethods = assembly.Types
                .SelectMany(t => t.Methods)
                .Where(m => ShouldTranslate(m.ReflectionMethod))
                .ToList()
                ;
            var ctx = new WasmCtx
            {
                Context = context,
                Assembly = assembly,
                AllMethods = allMethods
            };
            foreach (var method in allMethods)
            {
                var wasmFunction = Translate(ctx, method);
                wasmModule.Functions.Add(wasmFunction);
            }
            return wasmModule;
        }

        private WasmFunction Translate(WasmCtx ctx, CilMethod method)
        {
            var wasmModule = new WasmModule("WasmModule");
            var wasmFunction = new WasmFunction
            {
                Name = method.Name,
                ExportName = GetMethodIdentifier(method.ReflectionMethod as MethodInfo),
                Parameters = method.ReflectionMethod
                    .GetParameters()
                    .Select(p => MapType(p.ParameterType))
                    .ToList(),
                Locals = method.Locals
                    .Select(l => MapType(l.ReflectionObject.LocalType))
                    .EndWith(WasmType.I32) // Control flow value
                    .ToList(),
                ReturnType = MapType((method.ReflectionMethod as MethodInfo).ReturnType),
                Instructions = TranslateBody(ctx, method).ToList()
            };
            return wasmFunction;
        }

        class WasmCtx
        {
            public Context Context { get; set; }
            public CilAssembly Assembly { get; set; }
            public bool IsInJumpSeq { get; set; } = false;
            public OpExpression Prev { get; set; } = null;
            public List<CilMethod> AllMethods { get; set; } = new List<CilMethod>();
        }

        private IEnumerable<WasmInstruction> TranslateBody(WasmCtx ctx, CilMethod method)
        {
            int pos = GetPosLocalIndex(method);
            var block = method.Block;

            yield return WasmInstruction.ConstI32(GetStartPosition(block));  // Set the start position
            yield return WasmInstruction.LocalSet(pos); // Set the control flow value

            yield return WasmInstruction.Loop(); // Start a loop block

            foreach (var instruction in TranslateBlock(ctx, method, method.Block))
            {
                yield return instruction;
            }

            if (ctx.IsInJumpSeq)
            {
                yield return WasmInstruction.End(); // End the last if block
            }
            yield return WasmInstruction.End(); // End the loop block

            // yield return WasmInstruction.ConstI32(0); // Return from the function
            yield return WasmInstruction.Unreachable(); // Return from the function
        }
        private IEnumerable<WasmInstruction> TranslateBlock(WasmCtx ctx, CilMethod method, Block block)
        {
            int pos = GetPosLocalIndex(method);

            foreach (var node in block.Ast)
            {
                if (node is JumpLabel label)
                {
                    if (ctx.IsInJumpSeq)
                    {
                        if (ctx.Prev.Next != null)
                        {
                            yield return Wasm.WasmInstruction.Nop("Branch to " + ctx.Prev.Next.ToString());
                            yield return WasmInstruction.ConstI32(ctx.Prev.Next.Position);
                            yield return WasmInstruction.LocalSet(pos); // Set control flow value
                            yield return WasmInstruction.End(); // End the previous loop block
                        }
                    }
                    ctx.IsInJumpSeq = true;
                    yield return WasmInstruction.LocalGet(pos);
                    yield return WasmInstruction.ConstI32(label.Position);
                    yield return WasmInstruction.Eq(WasmType.I32); // Compare control flow value with label position
                    yield return WasmInstruction.If(WasmType.Void); // Start an if block
                }
                else if (node is OpExpression exp)
                {
                    foreach (var instruction in TranslateOp(method, ctx.AllMethods, exp))
                    {
                        yield return instruction;
                    }
                    ctx.Prev = exp;
                }
                else if (node is Block innerBlock)
                {
                    foreach (var instruction in TranslateBlock(ctx, method, innerBlock))
                    {
                        yield return instruction;
                    }
                }
                else
                {
                    throw new InvalidOperationException("Node not supported in WASM translation yet.");
                }
            }
        }

        private static int GetPosLocalIndex(CilMethod method)
        {
            return method.ReflectionMethod.GetParameters().Length + method.Locals.Length;
        }

        public static bool ShouldTranslate(MethodBase mb)
        {
            return mb
                ?.GetCustomAttributesData()
                ?.Any(attr => attr.AttributeType.FullName == "CilJs.Runtime.TranslatorServices.WasmAttribute")
                ?? false;
        }

        public bool CanTranslateSignature(CilMethod method)
        {
            var mi = method.ReflectionMethod as MethodInfo;
            return mi != null &&
                mi.IsStatic &&
                MapTypeOrDefault(mi.ReturnType) != null &&
                mi.GetParameters().All(p => MapTypeOrDefault(p.ParameterType) != null);
        }

        public WasmType MapTypeOrDefault(Managed.Reflection.Type cilType)
        {
            if (cilType == context.SystemTypes.Int32)
                return WasmType.I32;
            if (cilType == context.SystemTypes.UInt32)
                return WasmType.I32;
            if (cilType == context.SystemTypes.Int64)
                return WasmType.I64;
            if (cilType == context.SystemTypes.UInt64)
                return WasmType.I64;
            if (cilType == context.SystemTypes.Single)
                return WasmType.F32;
            if (cilType == context.SystemTypes.Double)
                return WasmType.F64;
            if (cilType == context.SystemTypes.Boolean)
                return WasmType.I32;

            return null;
        }
        public WasmType MapType(Managed.Reflection.Type cilType)
        {
            var result = MapTypeOrDefault(cilType);
            if (result != null)
                return result;
            throw new NotSupportedException($"Type not supported in WASM: {cilType}");
        }

        public IEnumerable<WasmInstruction> TranslateOp(CilMethod method, IReadOnlyList<CilMethod> allMethods, OpExpression node)
        {
            var posLocal = GetPosLocalIndex(method);

            var cilopc = node.Instruction.OpCode.Name;

            var i = cilopc.IndexOf(".");
            var cilOpc_ = i > 0 ? cilopc.Substring(0, i) : cilopc;

            yield return WasmInstruction.Nop(node.Instruction.ToString());

            switch (cilOpc_)
            {
                case "nop":
                    yield return WasmInstruction.Nop();
                    break;

                // Arithmetic operations

                case "add":
                    yield return WasmInstruction.Add(MapType(node.Arguments.First().ResultType)); break;
                case "sub":
                    yield return WasmInstruction.Sub(MapType(node.Arguments.First().ResultType)); break;
                case "mul":
                    yield return WasmInstruction.Mul(MapType(node.Arguments.First().ResultType)); break;
                case "div":
                    yield return WasmInstruction.Div(MapType(node.Arguments.First().ResultType)); break;

                // Comparison operations
                case "ceq":
                    yield return WasmInstruction.Eq(MapType(node.Arguments.First().ResultType)); break;
                case "cgt":
                    yield return WasmInstruction.Gt(MapType(node.Arguments.First().ResultType)); break;
                case "clt":
                    yield return WasmInstruction.Lt(MapType(node.Arguments.First().ResultType)); break;

                case "brtrue":
                case "brfalse":
                    {
                        // do we need an else block?

                        var target = ReadIntData(node.Instruction);
                        yield return WasmInstruction.ConstI32(0); // Load false
                        if (cilOpc_ == "brtrue")
                            yield return WasmInstruction.Ne(WasmType.I32); // Compare with false
                        else
                            yield return WasmInstruction.Eq(WasmType.I32); // Compare with false

                        yield return WasmInstruction.If(WasmType.Void); // If false, jump
                        // then
                        {
                            yield return WasmInstruction.ConstI32(target); // Load target position
                            yield return WasmInstruction.LocalSet(posLocal); // Set control flow value
                            yield return WasmInstruction.Br(2); // Break to the loop start
                        }
                        // else
                        {
                            // yield return WasmInstruction.Else(); // Else block for the if
                            // yield return WasmInstruction.ConstI32(node.Next.Position);
                            // yield return WasmInstruction.LocalSet(posLocal); // Set control flow value
                            // yield return WasmInstruction.Br(1); // Break to the loop start
                        }
                        yield return WasmInstruction.End(); // End the if block
                        break;
                    }

                case "br":
                    {
                        var target = ReadIntData(node.Instruction);
                        yield return WasmInstruction.ConstI32(target); // Load target position
                        yield return WasmInstruction.LocalSet(posLocal); // Set control flow value
                        yield return WasmInstruction.Br(1); // Break to the loop start
                        break;
                    }

                // Locals and Arguments

                case "ldarg":
                    {
                        var index = cilopc.Contains(".")
                            ? int.Parse(cilopc.Substring("ldarg.".Length))
                            : (int)node.Instruction.Data;
                        yield return WasmInstruction.LocalGet(index);
                        break;
                    }

                case "ldloc":
                    {
                        var index = cilopc.Contains(".")
                            ? int.Parse(cilopc.Substring("ldloc.".Length))
                            : (int)node.Instruction.Data;
                        yield return WasmInstruction.LocalGet(method.ReflectionMethod.GetParameters().Length + index);
                        break;
                    }

                case "stloc":
                    {
                        var index = cilopc.Contains(".")
                            ? int.Parse(cilopc.Substring("stloc.".Length))
                            : (int)node.Instruction.Data;
                        yield return WasmInstruction.LocalSet(method.ReflectionMethod.GetParameters().Length + index);
                        break;
                    }

                case "ldc":
                    foreach (var x in TranslateLdc(node))
                        yield return x;
                    break;

                case "ret":
                    yield return WasmInstruction.Return();
                    break;

                case "call":
                    {
                        var mi = (MethodBase)node.Instruction.Data;
                        var index = allMethods.IndexOf(method => method.ReflectionMethod == mi);
                        yield return WasmInstruction.Call(index);
                        break;
                    }

                // Add more cases as needed
                default:
                    throw new NotSupportedException($"Operation not supported with WASM: {cilopc}");
            }
        }

        private int ReadIntData(OpInstruction i)
        {
            int data;
            if (i.Data is byte)
                data = (sbyte)(byte)i.Data;
            else if (i.Data is int)
                data = (int)i.Data;
            else
                data = 0;

            return 1 + i.Position + i.Size + data;
        }

        private static IEnumerable<WasmInstruction> TranslateLdc(OpExpression node)
        {
            var opc = node.Instruction.OpCode.Name;

            switch (opc)
            {
                case "ldc.i4":
                    var value = (int)node.Instruction.Data;
                    return new[] { WasmInstruction.ConstI32(value) };
                case "ldc.i4.s":
                    var sbyteValue = (sbyte)node.Instruction.Data;
                    return new[] { WasmInstruction.ConstI32(sbyteValue) };
                case "ldc.i4.m1":
                    return new[] { WasmInstruction.ConstI32(-1) };
                case "ldc.i8":
                    var longValue = (long)node.Instruction.Data;
                    return new[] { WasmInstruction.ConstI64(longValue) };
                case "ldc.r4":
                    var floatValue = (float)node.Instruction.Data;
                    return new[] { WasmInstruction.ConstF32(floatValue) };
                case "ldc.r8":
                    var doubleValue = (double)node.Instruction.Data;
                    return new[] { WasmInstruction.ConstF64(doubleValue) };
            }

            if (opc.StartsWith("ldc.i4"))
            {
                var v = int.Parse(opc.Substring("ldc.i4.".Length));
                return new[] { WasmInstruction.ConstI32(v) };
            }
            if (opc.StartsWith("ldc.i8"))
            {
                var v = long.Parse(opc.Substring("ldc.i8.".Length));
                return new[] { WasmInstruction.ConstI64(v) };
            }

            throw new NotSupportedException($"Load operation not supported: {opc}");
        }
    }
}