
using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CilJs.JSAst;

namespace CilJs.Wasm
{

    abstract class WasmNode
    {
        public abstract void Emit(Emitter emitter);
    }

    class WasmModule : WasmNode
    {
        public string Name { get; set; }
        public List<WasmFunction> Functions { get; set; } = new List<WasmFunction>();

        public WasmModule(string name)
        {
            Name = name;
        }

        public override void Emit(Emitter emitter)
        {
            emitter.EmitString($"(module ${Name}");
            emitter.Formatting.IncreaseIndentation();
            foreach (var function in Functions)
            {
                emitter.EmitNewLineAndIndentation();
                function.Emit(emitter);
            }
            emitter.Formatting.DecreaseIndentation();
            emitter.EmitNewLineAndIndentation();
            emitter.EmitString(")");
        }
    }

    class WasmFunctionSignatureType : IEquatable<WasmFunctionSignatureType>
    {
        public WasmFunctionSignatureType()
        {
            Parameters = new List<WasmType>();
        }
        public List<WasmType> Parameters { get; set; } = new List<WasmType>();
        public WasmType ReturnType { get; set; }

        public override string ToString()
        {
            var paramStr = string.Join(" ", Parameters.Select(p => p.Name));
            return $"(param {paramStr}) (result {ReturnType.Name})";
        }

        public bool Equals(WasmFunctionSignatureType other)
        {
            if (other == null) return false;
            return Parameters.SequenceEqual(other.Parameters) && ReturnType == other.ReturnType;
        }
        public override bool Equals(object obj)
        {
            return Equals(obj as WasmFunctionSignatureType);
        }
        public override int GetHashCode()
        {
            return HashCode.Combine(Parameters, ReturnType);
        }

    }

    class WasmFunction : WasmNode
    {
        public string Name { get; set; }
        public bool IsExported { get; set; } = true;
        public string ExportName { get; set; }
        public List<WasmType> Parameters { get; set; } = new List<WasmType>();
        public List<WasmType> Locals { get; set; } = new List<WasmType>();
        public WasmType ReturnType { get; set; }

        public WasmFunctionSignatureType Signature => new WasmFunctionSignatureType
        {
            Parameters = Parameters,
            ReturnType = ReturnType
        };
        public List<WasmInstruction> Instructions { get; set; } = new List<WasmInstruction>();


        public override void Emit(Emitter emitter)
        {
            var paramDefs = string.Join(" ", Parameters.Select(p => $"(param {p.Name})"));
            var resultDef = ReturnType != null ? $"(result {ReturnType.Name})" : string.Empty;
            emitter.EmitString(@$"(func ${Name} ");
            emitter.Formatting.IncreaseIndentation();

            if (IsExported)
            {
                emitter.EmitString($"(export \"{ExportName ?? Name}\")");
            }

            emitter.EmitNewLineAndIndentation();
            emitter.EmitString(paramDefs);

            emitter.EmitNewLineAndIndentation();
            emitter.EmitString(resultDef);

            if (Locals.Count > 0)
            {
                var localDefs = string.Join(" ", Locals.Select(l => $"(local {l.Name})"));
                emitter.EmitNewLineAndIndentation();
                emitter.EmitString(localDefs);
            }

            foreach (var instruction in Instructions)
            {
                emitter.EmitNewLineAndIndentation();
                emitter.EmitString(instruction.ToString());
            }

            emitter.Formatting.DecreaseIndentation();
            emitter.EmitNewLineAndIndentation();
            emitter.EmitString(")");
        }
    }

    public class WasmType : IEquatable<WasmType>
    {
        public string Name { get; set; }
        public byte Code { get; set; }
        public static readonly WasmType I32 = new WasmType { Name = "i32", Code = 0x7F };
        public static readonly WasmType I64 = new WasmType { Name = "i64", Code = 0x7E };
        public static readonly WasmType F32 = new WasmType { Name = "f32", Code = 0x7D };
        public static readonly WasmType F64 = new WasmType { Name = "f64", Code = 0x7C };
        public static readonly WasmType Void = new WasmType { Name = "void", Code = 0x40 };

        public override bool Equals(object obj)
        {
            return Equals(obj as WasmType);
        }

        public bool Equals(WasmType other)
        {
            return other != null && Name == other.Name;
        }

        public override int GetHashCode()
        {
            return Name.GetHashCode();
        }

        public static bool operator ==(WasmType left, WasmType right)
        {
            return EqualityComparer<WasmType>.Default.Equals(left, right);
        }
        public static bool operator !=(WasmType left, WasmType right)
        {
            return !(left == right);
        }
    }

    public enum WasmOpCode
    {
        Unreachable = 0x00,
        Nop = 0x01,
        Block = 0x02,
        Loop = 0x03,
        If = 0x04,
        Else = 0x05,
        End = 0x0B,

        Br = 0x0C,

        Return = 0x0F,

        Call = 0x10,

        LocalGet = 0x20,
        LocalSet = 0x21,
    
        I32Add = 0x6A,
        I32Sub = 0x6B,
        I32Mul = 0x6C,
        I32Div = 0x6D,
        I64Add = 0x7C,
        I64Sub = 0x7D,
        I64Mul = 0x7E,
        I64Div = 0x7F,
        F32Add = 0x92,
        F32Sub = 0x93,
        F32Mul = 0x94,
        F32Div = 0x95,
        F64Add = 0xA0,
        F64Sub = 0xA1,
        F64Mul = 0xA2,
        F64Div = 0xA3,
        I32Const = 0x41,
        I64Const = 0x42,
        F32Const = 0x43,
        F64Const = 0x44,

        I32EqZ = 0x45,
        I32Eq = 0x46,
        I32Ne = 0x47,
        I32LtS = 0x48,
        I32LtU = 0x49,
        I32GtS = 0x4A,
        I32GtU = 0x4B,
        I32LeS = 0x4C,
        I32LeU = 0x4D,
        I32GeS = 0x4E,
        I32GeU = 0x4F,

        I64EqZ = 0x50,
        I64Eq = 0x51,
        I64Ne = 0x52,
        I64LtS = 0x53,
        I64LtU = 0x54,
        I64GtS = 0x55,
        I64GtU = 0x56,
        I64LeS = 0x57,
        I64LeU = 0x58,
        I64GeS = 0x59,
        I64GeU = 0x5A,

        F32Eq = 0x5B,
        F32Ne = 0x5C,
        F32Lt = 0x5D,
        F32Gt = 0x5E,
        F32Le = 0x5F,
        F32Ge = 0x60,

        F64Eq = 0x61,
        F64Ne = 0x62,
        F64Lt = 0x63,
        F64Gt = 0x64,
        F64Le = 0x65,
        F64Ge = 0x66
    }

    public class WasmInstruction
    {
        public WasmOpCode Code { get; protected set; }
        public string Comment { get; set; }

        public virtual byte[] Data { get { return Array.Empty<byte>(); } }

        public static WasmInstruction From(WasmOpCode code) => new WasmInstruction { Code = code };

        public static WasmInstruction Nop(string comment = null) => new WasmInstruction { Code = WasmOpCode.Nop, Comment = comment };
        public static WasmInstruction Return() => new WasmInstruction { Code = WasmOpCode.Return };

        public static WasmInstruction End() => From(WasmOpCode.End);
        public static WasmInstruction Unreachable() => From(WasmOpCode.Unreachable);
        public static WasmInstruction Loop(WasmType type = null) => new WasmTypeInstruction(WasmOpCode.Loop, type ?? WasmType.Void);
        public static WasmInstruction If(WasmType type = null) => new WasmTypeInstruction(WasmOpCode.If, type ?? WasmType.Void);
        public static WasmInstruction Else() => From(WasmOpCode.Else);

        private static WasmOpCode Pick(WasmType type, WasmOpCode i32Code, WasmOpCode i64Code, WasmOpCode f32Code, WasmOpCode f64Code)
        {
            if (type == WasmType.I32) return i32Code;
            if (type == WasmType.I64) return i64Code;
            if (type == WasmType.F32) return f32Code;
            if (type == WasmType.F64) return f64Code;
            throw new NotSupportedException($"Type not supported in WASM: {type.Name}");
        }

        public static WasmInstruction Add(WasmType type) => new WasmBinaryInstruction(Pick(type, WasmOpCode.I32Add, WasmOpCode.I64Add, WasmOpCode.F32Add, WasmOpCode.F64Add), type);
        public static WasmInstruction Sub(WasmType type) => new WasmBinaryInstruction(Pick(type, WasmOpCode.I32Sub, WasmOpCode.I64Sub, WasmOpCode.F32Sub, WasmOpCode.F64Sub), type);
        public static WasmInstruction Mul(WasmType type) => new WasmBinaryInstruction(Pick(type, WasmOpCode.I32Mul, WasmOpCode.I64Mul, WasmOpCode.F32Mul, WasmOpCode.F64Mul), type);
        public static WasmInstruction Div(WasmType type) => new WasmBinaryInstruction(Pick(type, WasmOpCode.I32Div, WasmOpCode.I64Div, WasmOpCode.F32Div, WasmOpCode.F64Div), type);

        public static WasmInstruction Call(int functionIndex) => new WasmIntegerInstruction(WasmOpCode.Call, functionIndex);

        public static WasmInstruction ConstI32(long value) => new WasmIntegerInstruction(WasmOpCode.I32Const, value);
        public static WasmInstruction ConstI64(long value) => new WasmIntegerInstruction(WasmOpCode.I64Const, value);
        public static WasmInstruction ConstF32(float value) => new WasmF32Instruction(WasmOpCode.F32Const, value);
        public static WasmInstruction ConstF64(double value) => new WasmF64Instruction(WasmOpCode.F64Const, value);

        public static WasmInstruction LocalGet(int index) => new WasmIntegerInstruction(WasmOpCode.LocalGet, index);
        public static WasmInstruction LocalSet(int index) => new WasmIntegerInstruction(WasmOpCode.LocalSet, index);

        public static WasmInstruction Eq(WasmType type) => new WasmBinaryInstruction(Pick(type, WasmOpCode.I32Eq, WasmOpCode.I64Eq, WasmOpCode.F32Eq, WasmOpCode.F64Eq), type);
        public static WasmInstruction Ne(WasmType type) => new WasmBinaryInstruction(Pick(type, WasmOpCode.I32Ne, WasmOpCode.I64Ne, WasmOpCode.F32Ne, WasmOpCode.F64Ne), type);
        public static WasmInstruction Lt(WasmType type) => new WasmBinaryInstruction(Pick(type, WasmOpCode.I32LtS, WasmOpCode.I64LtS, WasmOpCode.F32Lt, WasmOpCode.F64Lt), type);
        public static WasmInstruction Gt(WasmType type) => new WasmBinaryInstruction(Pick(type, WasmOpCode.I32GtS, WasmOpCode.I64GtS, WasmOpCode.F32Gt, WasmOpCode.F64Gt), type);

        override public string ToString()
        {
            string v = PascalToDotDelimited(Code.ToString())
                + (Data.Length > 0 ? " " + string.Join(" ", Data.Select(b => b.ToString())) : "");
            return v + (string.IsNullOrEmpty(Comment) ? "" : new string(' ', 30 - v.Length) + $" ;; {Comment}") 
                ;
        }

        protected string PascalToDotDelimited(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var result = new StringBuilder();

            foreach (var c in s)
            {
                if (char.IsUpper(c) && result.Length > 0)
                {
                    result.Append('.');
                }
                result.Append(char.ToLowerInvariant(c));
            }
            return result.ToString();
        }

        public static WasmInstruction Br(int depth) => new WasmIntegerInstruction(WasmOpCode.Br, depth);
    }

    public class WasmIntegerInstruction : WasmInstruction
    {
        public long Value { get; set; }

        public override byte[] Data { get { return BinaryWriterEx.EncodeSLEB128(Value).ToArray(); } }

        public WasmIntegerInstruction(WasmOpCode opCode, long value)
        {
            Code = opCode;
            Value = value;
        }
    }

    public class WasmTypeInstruction : WasmInstruction
    {
        public WasmType Type { get; set; }

        public WasmTypeInstruction(WasmOpCode opCode, WasmType type)
        {
            Code = opCode;
            Type = type;
        }

        public override byte[] Data
        {
            get { return new[] { Type.Code }; }
        }

        public override string ToString()
        {
            return PascalToDotDelimited(Code.ToString());
        }
    }

    public class WasmF32Instruction : WasmInstruction
    {
        public float Value { get; set; }

        public WasmF32Instruction(WasmOpCode opCode, float value)
        {
            Code = opCode;
            Value = value;
        }

        public override byte[] Data { get { return BitConverter.GetBytes(Value); } }
    }
    public class WasmF64Instruction : WasmInstruction
    {
        public double Value { get; set; }

        public WasmF64Instruction(WasmOpCode opCode, double value)
        {
            Code = opCode;
            Value = value;
        }

        public override byte[] Data { get { return BitConverter.GetBytes(Value); } }
    }

    public class WasmBinaryInstruction : WasmInstruction
    {
        public WasmBinaryInstruction(WasmOpCode opCode, WasmType type)
        {
            Code = opCode;
            Type = type;
        }

        public WasmType Type { get; protected set; }

    }
}

