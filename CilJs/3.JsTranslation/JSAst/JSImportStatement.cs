
using System.Collections.Generic;
using System.Linq;

namespace CilJs.JSAst
{
    class JSImportStatement : JSStatement
    {
        public string ModuleName { get; set; }
        public List<string> Imports { get; set; } = new List<string>();

        public override void Emit(Emitter emitter)
        {
            emitter.EmitNewLineAndIndentation();
            emitter.EmitString("import { ");
            emitter.EmitString(string.Join(", ", Imports));
            emitter.EmitString(" } from '");
            emitter.EmitString(ModuleName);
            emitter.EmitString("';");
        }

        public override IEnumerable<JSExpression> GetChildren()
        {
            yield break;
        }
    }
    class JSImportDefaultStatement : JSStatement
    {
        public string ModuleName { get; set; }
        public string ImportName { get; set; }

        public override void Emit(Emitter emitter)
        {
            emitter.EmitNewLineAndIndentation();
            emitter.EmitString("import ");
            emitter.EmitString(ImportName);
            emitter.EmitString(" from '");
            emitter.EmitString(ModuleName);
            emitter.EmitString("';");
        }

        public override IEnumerable<JSExpression> GetChildren()
        {
            yield break;
        }
    }
    class JSImportAllStatement : JSStatement
    {
        public string ModuleName { get; set; }
        public string ImportName { get; set; }

        public override void Emit(Emitter emitter)
        {
            emitter.EmitNewLineAndIndentation();
            emitter.EmitString("import * as ");
            emitter.EmitString(ImportName);
            emitter.EmitString(" from '");
            emitter.EmitString(ModuleName);
            emitter.EmitString("';");
        }

        public override IEnumerable<JSExpression> GetChildren()
        {
            yield break;
        }
    }
    class JSExportDefaultStatement : JSStatement
    {
        public JSExpression Expression { get; set; }

        public override void Emit(Emitter emitter)
        {
            emitter.EmitNewLineAndIndentation();
            emitter.EmitString("export default ");
            if (Expression != null)
            {
                Expression.Emit(emitter);
            }
            else
            {
                emitter.EmitString("undefined");
            }
            emitter.EmitString(";");
        }

        public override IEnumerable<JSExpression> GetChildren()
        {
            yield return Expression;
        }
    }
}