using System;
using System.Collections.Generic;
using static Convergence.Core.Content.ContentLoader;

namespace Convergence.Core.Content
{
    /// <summary>The traps.json checks. Part of <see cref="ContentLoader.Validate"/>.</summary>
    internal static class TrapValidator
    {
        internal static void Validate(ContentDb db, List<string> p)
        {
            var need = new ValidationRefs(db, p);
            foreach (var t in db.Traps.Values) need.Buff(t.ApplyBuff, $"trap {t.Id}");
        }
    }
}
