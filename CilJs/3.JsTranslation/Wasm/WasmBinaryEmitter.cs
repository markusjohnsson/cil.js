
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace CilJs.Wasm
{
    class WasmBinaryEmitter
    {
        const uint WASM_BINARY_MAGIC = 0x6d736100; // "asm" in ASCII
        const uint WASM_BINARY_VERSION = 0x1; // Version 1

        Stream outputStream;
        BinaryWriter writer;

        public WasmBinaryEmitter(Stream outputStream)
        {
            this.outputStream = outputStream;
            this.writer = new BinaryWriter(outputStream);
        }
        public void EmitHeader()
        {
            writer.Write(WASM_BINARY_MAGIC);
            writer.Write(WASM_BINARY_VERSION);
        }

        public void EmitModule(WasmModule module)
        {
            var functionSignatureTypes = module.Functions.Select(f => f.Signature).Distinct().ToList();
            EmitHeader();
            EmitTypeSection(functionSignatureTypes);
            EmitFunctionSection(module, functionSignatureTypes);
            EmitExportSection(module);
            EmitCodeSection(module);
            writer.Flush();
            outputStream.Flush();
        }

        private void EmitFunctionSection(WasmModule module, List<WasmFunctionSignatureType> functionSignatureTypes)
        {
            WriteSection(writer, 0x03, w =>
            {
                w.WriteULEB128((uint)module.Functions.Count);
                foreach (var f in module.Functions)
                {
                    var signatureIndex = functionSignatureTypes.IndexOf(f.Signature);
                    if (signatureIndex < 0)
                    {
                        throw new InvalidOperationException("signature not found");
                    }
                    w.WriteULEB128((uint)signatureIndex);
                }
            });
        }

        private void EmitExportSection(WasmModule module)
        {
            WriteSection(writer, 0x07, w =>
            {
                var numExports = module.Functions.Count(f => f.IsExported);
                w.WriteULEB128((uint)numExports);
                foreach (var (index, function) in module.Functions.Indexed().Where(f => f.Value.IsExported))
                {
                    var name = function.ExportName ?? function.Name;
                    w.WriteULEB128((uint)name.Length); // Export name length
                    w.Write(Encoding.UTF8.GetBytes(name)); // Export name
                    w.Write((byte)0x00); // Export kind: Function
                    w.WriteULEB128((uint)index); // Function index
                }
            });
        }

        private void EmitCodeSection(WasmModule module)
        {
            WriteSection(writer, 0xa, w =>
            {
                var numFunctions = module.Functions.Count;
                w.WriteULEB128((uint)numFunctions);
                foreach (var function in module.Functions)
                {
                    WriteSizedBuffer(w, c =>
                    {
                        var localDecls = function.Locals.SequentialGroupBy(l => l).ToList();
                        c.WriteULEB128((uint)localDecls.Count); // Number of local declarations
                        foreach (var localDecl in localDecls)
                        {
                            c.WriteULEB128((uint)localDecl.Count()); // Count of locals of this type
                            c.Write(localDecl.First().Code); // Local type
                        }

                        foreach (var instruction in function.Instructions)
                        {
                            c.Write((byte)instruction.Code); // Write the opcode
                                                             // Additional logic to write operands if needed
                            var d = instruction.Data;
                            if (d.Length > 0)
                            {
                                c.Write(d);
                            }
                        }
                        c.Write((byte)0x0b); // End of function
                    });
                }
            });
        }

        public static void WriteSection(BinaryWriter writer, byte sectionId, Action<BinaryWriter> writeContents)
        {
            writer.Write(sectionId);
            WriteSizedBuffer(writer, writeContents);
        }

        public static void WriteSizedBuffer(BinaryWriter writer, Action<BinaryWriter> writeContents)
        {
            // Step 1: Create a buffer for the section contents
            using var sectionStream = new MemoryStream();
            using var sectionWriter = new BinaryWriter(sectionStream);

            // Step 2: Write the actual content to the buffer
            writeContents(sectionWriter);
            sectionWriter.Flush();

            // Step 3: Get the bytes and compute the size
            byte[] sectionContent = sectionStream.ToArray();
            uint sectionSize = (uint)sectionContent.Length;

            writer.WriteULEB128(sectionSize); // Size in uLEB128
            writer.Write(sectionContent);     // Section content
        }

        public void EmitTypeSection(List<WasmFunctionSignatureType> functionSignatureTypes)
        {
            WriteSection(writer, 0x01, w =>
            {
                w.WriteSLEB128(functionSignatureTypes.Count); // Number of function signatures
                foreach (var signature in functionSignatureTypes)
                {
                    w.Write((byte)0x60); // Function signature
                    w.Write((byte)signature.Parameters.Count); // Number of parameters
                    foreach (var param in signature.Parameters)
                    {
                        w.Write(param.Code); // Parameter type
                    }

                    if (signature.ReturnType == null)
                    {
                        w.Write((byte)0); // No return type
                    }
                    else
                    {
                        w.Write((byte)1); // One return type
                        w.Write(signature.ReturnType.Code); // Return type
                    }
                }
            });
        }
    }
}

