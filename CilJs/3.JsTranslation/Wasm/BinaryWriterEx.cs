using System.Collections.Generic;
using System.IO;

namespace CilJs.Wasm
{
    public static class BinaryWriterEx
    {

        public static IEnumerable<byte> EncodeSLEB128(long value)
        {
            bool more;
            do
            {
                byte b = (byte)(value & 0x7F);  // Take the lowest 7 bits
                long signBit = b & 0x40;

                value >>= 7;

                more = !((value == 0 && signBit == 0) || (value == -1 && signBit != 0));
                if (more)
                {
                    b |= 0x80; // Set continuation bit
                }

                yield return b;
            } while (more);
        }
        public static IEnumerable<byte> EncodeULEB128(uint value)
        {
            do
            {
                byte b = (byte)(value & 0x7F);
                value >>= 7;
                if (value != 0)
                {
                    b |= 0x80;
                }
                yield return b;
            } while (value != 0);
        }

        public static void WriteSLEB128(this BinaryWriter writer, long value)
        {
            foreach (var b in EncodeSLEB128(value))
            {
                writer.Write(b);
            }
        }

        public static void WriteULEB128(this BinaryWriter writer, uint value)
        {
            foreach (var b in EncodeULEB128(value))
            {
                writer.Write(b);
            }
        }
    }
}