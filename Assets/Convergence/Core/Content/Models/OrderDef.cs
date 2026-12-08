using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>What an order is aimed at (§9.2.2): nothing, one living foe, or two heroes.</summary>
    public enum OrderTarget { None, Foe, HeroPair }

    /// <summary>
    /// One of the Commander's orders (orders.json, §9.2.2, GG-T1465): a free, rationed party command that the engine
    /// resolves by id (<c>BattleRunner.OrderTargets</c> lists the ids it knows). The words come from Prose, never the JSON:
    /// <see cref="Name"/> and <see cref="Text"/> from <c>order:&lt;id&gt;</c> ("name", "short"), <see cref="Barks"/> (the
    /// Commander's lines on issuing it) from <c>bark:commander/order/&lt;id&gt;</c>.
    /// </summary>
    public sealed class OrderDef
    {
        public string Id;
        public OrderTarget Target;
        public string Icon;
        public string Name;
        public string Text;
        public List<string> Barks = new List<string>();

        public static string TextKey(string id) => "order:" + id;
        public static string BarkKey(string id) => "bark:commander/order/" + id;
    }
}
