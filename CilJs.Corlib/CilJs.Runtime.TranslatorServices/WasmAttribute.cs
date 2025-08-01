using System;
using System.Runtime.CompilerServices;

namespace CilJs.Runtime.TranslatorServices
{
    [JsIgnore]
    [AttributeUsage(AttributeTargets.Method)]
    public class WasmAttribute : Attribute
    {
        public WasmAttribute()
        {
        }
    }
}
