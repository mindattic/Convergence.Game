using Convergence.Core.Content;

namespace Convergence.Core.Battle
{
    internal sealed partial class BattleRunner
    {
        /// <summary>GG-T3239: a <see cref="BuffDef.Lasts"/> status never counts down. One that <see cref="BuffDef.Festers"/> gets
        /// one stack worse as each of its bearer's own turns ends, up to its MaxStacks. The first turn after it lands is a
        /// grace, so there is always one turn to answer it at its mildest.</summary>
        private void Fester(Unit u, BuffInstance b)
        {
            if (!b.Def.Festers || u.Buffs.Find(x => x.Def == b.Def) != b) return; // the oldest stack speaks for all of them
            if (b.Fresh) { b.Fresh = false; return; }
            int stacks = u.Buffs.FindAll(x => x.Def == b.Def).Count;
            if (b.Def.MaxStacks > 0 && stacks >= b.Def.MaxStacks) return;
            ApplyBuff(u, b.Def, b.Def.Duration, b.SourceId);
        }
    }
}
