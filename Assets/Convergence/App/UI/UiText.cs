using Convergence.Core.Content;

namespace Convergence.App
{
    /// <summary>GG-T3159: the interface's own words, authored in Prose ("ui:&lt;id&gt;", <see cref="ProseText.UiIds"/>) and
    /// joined into <see cref="ContentDb.UiLines"/>; each (token, value) pair fills its {token}.</summary>
    public static class UiText
    {
        public static string Get(string id, params (string token, object value)[] fill)
        {
            var c = GameApp.I?.Content;
            string s = c != null && c.UiLines.TryGetValue(id, out var line) ? line : ProseText.Placeholder(ProseText.UiKey + id);
            foreach (var (token, value) in fill) s = s.Replace("{" + token + "}", value?.ToString() ?? "");
            return s;
        }
    }

    /// <summary>GG-T3159: an amount of mana as the player reads it.</summary>
    public static class ManaText
    {
        public static string Points(int n) => UiText.Get("mana/points", ("n", n));
    }
}
