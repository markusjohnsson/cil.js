using System.Collections.Generic;
using Type = Managed.Reflection.Type;

namespace CilJs.Ast
{
    enum BlockKind { Normal, Try, Catch, Fault, Finally }
    
    class ProtectedRegion : Node
    {
        public TryBlock TryBlock;
        public List<CatchBlock> CatchBlocks;
        public FinallyBlock FinallyBlock;
        public FaultBlock FaultBlock;
    }

    class Block : Node
    {
        public BlockKind Kind;
        public List<Node> Ast = new List<Node>();

        public int From;
        public int To;

        public bool? IsLoop;

        public Block(BlockKind blockType, bool? isLoop, int from, int to)
        {
            Kind = blockType;
            From = from;
            To = to;
            IsLoop = isLoop;
        }

        /// <summary>
        /// Returns the expressions of the block
        /// </summary>
        /// <returns></returns>
        public IEnumerable<OpExpression> GetExpressions()
        {
            foreach (var n in Ast)
            {
                var o = n as OpExpression;
                var b = n as Block;

                if (o != null)
                    yield return o;

                if (b != null)
                {
                    foreach (var s in b.GetExpressions())
                        yield return s;
                }
            }
        }

        public IEnumerable<JumpLabel> GetAllLabels()
        {
            foreach (var n in Ast)
            {
                if (n is JumpLabel)
                    yield return (JumpLabel)n;

                if (n is Block)
                {
                    foreach (var l in ((Block)n).GetAllLabels())
                        yield return l;
                }
            }
        }
    }

    class CatchBlock : Block
    {
        public CatchBlock(Type type, int from, int to)
            : base(BlockKind.Catch, null, from, to)
        {
            this.CatchType = type;
        }

        public Type CatchType { get; set; }
    }

    class TryBlock : Block
    {
        public TryBlock(int from, int to)
            : base(BlockKind.Try, null, from, to)
        {
        }
    }

    class FinallyBlock : Block
    {
        public FinallyBlock(int from, int to)
            : base(BlockKind.Finally, null, from, to)
        {
        }
    }

    class FaultBlock : Block
    {
        public FaultBlock(int from, int to)
            : base(BlockKind.Fault, null, from, to)
        {
        }
    }
}
