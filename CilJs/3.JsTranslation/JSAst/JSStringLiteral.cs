using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CilJs.JSAst
{
    class JSStringLiteral : JSAbstractLiteral
    {
        private string _Value;
        public string Value
        {
            get
            {
                return _Value;
            }
            set
            {
                if (value == null)
                    throw new NotSupportedException();

                _Value = value;
            }
        }

        public override void Emit(Emitter emitter)
        {
            emitter.EmitString("\"");
            emitter.EmitString(Value.Replace("\n", "\\n").Replace("\\", "\\\\").Replace("\"", "\\\""));
            emitter.EmitString("\"");
        }

        public override IEnumerable<JSExpression> GetChildren()
        {
            yield break;
        }
    }
    
    class JSTemplateStringLiteral : JSStringLiteral
    {
        public JSTemplateStringLiteral(string value)
        {
            Value = value;
        }

        public override void Emit(Emitter emitter)
        {
            emitter.EmitString("`");
            emitter.EmitMultiLine(Value.Replace("\\", "\\\\").Replace("$", "\\$").Replace("`", "\\`"));
            emitter.EmitString("`");
        }
    }
}
