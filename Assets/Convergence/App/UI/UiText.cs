using Convergence.Core.Content;

namespace Convergence.App
{
    /// <summary>GG-T3159: the interface's own words, authored in Prose ("ui:&lt;id&gt;", <see cref="ProseText.UiIds"/>) and
    /// joined into <see cref="ContentDb.UiLines"/>; each (token, value) pair fills its {token}.</summary>
    public static class UiText
    {
        public static string Get(string id, params (string token, object value)[] fill) =>
            GameApp.I?.Content?.Ui(id, fill) ?? ProseText.Placeholder(ProseText.UiKey + id);
    }

    /// <summary>GG-T3159: an amount of mana as the player reads it.</summary>
    public static class AbilityCurrencyText
    {
        public static string Points(int n) => UiText.Get("mana/points", ("n", n));
    }
}
