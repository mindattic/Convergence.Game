using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>The unknown-id checks the validators share: each adds "&lt;where&gt;: unknown &lt;kind&gt; '&lt;id&gt;'" to the
    /// problem list when a non-null id is missing from its table, and return whether the id passed.</summary>
    internal readonly struct ValidationRefs
    {
        private readonly ContentDb db;
        private readonly List<string> p;

        internal ValidationRefs(ContentDb db, List<string> p) { this.db = db; this.p = p; }

        internal bool Class(string id, string where) => id == null || Known(db.Classes.ContainsKey(id), "class", id, where);
        internal bool Item(string id, string where) => id == null || Known(db.Items.ContainsKey(id), "item", id, where);
        internal bool Ability(string id, string where) => id == null || Known(db.Abilities.ContainsKey(id), "ability", id, where);
        internal bool Buff(string id, string where) => id == null || Known(db.Buffs.ContainsKey(id), "buff", id, where);
        internal bool Stage(string id, string where) => id == null || Known(db.Stages.ContainsKey(id), "stage", id, where);

        // The Required* checks also report a null id as unknown ("unknown class ''").
        internal bool RequiredClass(string id, string where) => Known(id != null && db.Classes.ContainsKey(id), "class", id, where);
        internal bool RequiredItem(string id, string where) => Known(id != null && db.Items.ContainsKey(id), "item", id, where);
        internal bool RequiredAbility(string id, string where) => Known(id != null && db.Abilities.ContainsKey(id), "ability", id, where);
        internal bool RequiredBuff(string id, string where) => Known(id != null && db.Buffs.ContainsKey(id), "buff", id, where);
        internal bool RequiredStage(string id, string where) => Known(id != null && db.Stages.ContainsKey(id), "stage", id, where);

        private bool Known(bool found, string kind, string id, string where)
        {
            if (!found) p.Add($"{where}: unknown {kind} '{id}'");
            return found;
        }
    }
}
