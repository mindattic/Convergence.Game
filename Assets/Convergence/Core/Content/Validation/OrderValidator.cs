using System.Collections.Generic;
using Convergence.Core.Battle;

namespace Convergence.Core.Content
{
    /// <summary>The order checks (§9.2.2, GG-T1465). Part of <see cref="ContentLoader.Validate"/>. Each order's words and
    /// barks are Prose keys (<see cref="OrderDef.TextKey"/>, <see cref="OrderDef.BarkKey"/>), checked with every other text.</summary>
    internal static class OrderValidator
    {
        internal static void Validate(ContentDb db, List<string> p)
        {
            if (db.OrderOrder.Count > BattleConfig.MaxOrders)
                p.Add($"orders.json: {db.OrderOrder.Count} orders, the HUD holds at most {BattleConfig.MaxOrders}");
            foreach (var o in db.OrderOrder)
            {
                if (!BattleRunner.OrderTargets.TryGetValue(o.Id, out var target)) p.Add($"order {o.Id}: the engine has no case for it (BattleRunner.Orders.cs)");
                else if (o.Target != target) p.Add($"order {o.Id}: target {o.Target}, but the engine resolves it as {target}");
                if (string.IsNullOrWhiteSpace(o.Icon)) p.Add($"order {o.Id}: needs an Icon");
            }
        }
    }
}
