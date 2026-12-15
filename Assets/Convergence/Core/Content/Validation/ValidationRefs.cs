using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>The unknown-id checks the validators share: each adds "&lt;where&gt;: unknown &lt;kind&gt; '&lt;id&gt;'" to the
    /// problem list when a non-null id is missing from its table.</summary>
    internal readonly struct ValidationRefs
    {
        private readonly ContentDb db;
        private readonly List<string> p;

        internal ValidationRefs(ContentDb db, List<string> p) { this.db = db; this.p = p; }

        internal void Class(string id, string where) { if (id != null && !db.Classes.ContainsKey(id)) p.Add($"{where}: unknown class '{id}'"); }
        internal void Item(string id, string where) { if (id != null && !db.Items.ContainsKey(id)) p.Add($"{where}: unknown item '{id}'"); }
        internal void Ability(string id, string where) { if (id != null && !db.Abilities.ContainsKey(id)) p.Add($"{where}: unknown ability '{id}'"); }
        internal void Buff(string id, string where) { if (id != null && !db.Buffs.ContainsKey(id)) p.Add($"{where}: unknown buff '{id}'"); }
    }
}
