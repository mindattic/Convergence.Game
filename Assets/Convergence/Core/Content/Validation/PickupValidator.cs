using System;
using System.Collections.Generic;
using static Convergence.Core.Content.ContentLoader;

namespace Convergence.Core.Content
{
    /// <summary>The pickups.json checks. Part of <see cref="ContentLoader.Validate"/>.</summary>
    internal static class PickupValidator
    {
        internal static void Validate(ContentDb db, List<string> p)
        {
            var need = new ValidationRefs(db, p);
            foreach (var pk in db.Pickups.Values)
            {
                need.Buff(pk.ApplyBuff, $"pickup {pk.Id}");
                if (pk.Weight <= 0) p.Add($"pickup {pk.Id}: weight must be positive");
            }
        }
    }
}
