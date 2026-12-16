using System.Linq;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// The Wardrobe (GG-T1458, rules in <see cref="Cosmetics"/>, catalogue in <see cref="CosmeticLooks"/>): every cosmetic by
    /// kind (unit frames, window themes, hub backdrops), each with a preview of its look. An owned one is equipped or taken
    /// off; an unowned one says how it is got (its Shard price, its season pass tier, the Shop's offers) and buys with Shards
    /// when it has a Shard price. Its own page from Settings, and the Shop's Cosmetics tab hosts the same body
    /// (<see cref="HubPage.BuildAsTab"/>).
    /// </summary>
    public sealed class WardrobeScreen : HubPage
    {
        private static readonly CosmeticKind[] Kinds = { CosmeticKind.Frame, CosmeticKind.Theme, CosmeticKind.Backdrop };

        /// <summary>The cosmetic card just bought, equipped or taken off, popped when the rebuilt list shows it.</summary>
        private string popId;

        public override string Id => "wardrobe";
        protected override string Title => UiText.Get("wardrobe/title");
        protected override string Backdrop => "cityruins";

        private SettingsSave St => App.Settings;

        protected override void BuildBody(VisualElement body)
        {
            var w = DiamondExchange.Wallet;
            if (w == null || CosmeticLooks.All.Count == 0)
            {
                var none = Ui.Panel(body, UiText.Get("wardrobe/title"), false, "wardrobe-panel");
                Ui.EmptyState(none, RowKind.Item, UiText.Get(w == null ? "wardrobe/no-wallet" : "wardrobe/empty"), "wardrobe-empty");
                return;
            }
            if (Cosmetics.Reconcile(St, w)) { App.ApplySettings(); App.SaveSettings(); }
            var scroll = Ui.List(body);
            scroll.name = "wardrobe-list";
            foreach (var kind in Kinds)
            {
                var looks = CosmeticLooks.OfKind(kind).ToList();
                if (looks.Count == 0) continue;
                string id = kind.ToString().ToLowerInvariant();
                Ui.Section(UiText.Get("wardrobe/kind/" + id), scroll.contentContainer).name = "wardrobe-section-" + id;
                foreach (var c in looks) Card(c, w, scroll.contentContainer);
            }
        }

        private void Card(CosmeticDef c, AccountWallet w, VisualElement list)
        {
            var card = Ui.Panel(list, c.Name, false, "cosmetic-" + c.Id);
            var row = Ui.El("row", card);
            row.style.alignItems = Align.Center;
            Ui.Margin(Preview(c, row), right: Space.S24);
            var col = Ui.El("col grow", row);
            col.style.flexShrink = 1; col.style.minWidth = 0;
            bool owned = CosmeticLooks.Owns(c), on = owned && Cosmetics.Equipped(St, c.Kind) == c.Id;
            if (on) Ui.Caption(UiText.Get("common/equipped"), col, "good").name = "cosmetic-equipped-" + c.Id;
            else if (!owned) Ui.Caption(CosmeticLooks.HowToGet(c), col, "dim").name = "cosmetic-source-" + c.Id;
            var act = Ui.Actions(col);
            if (on) RowIcon.IconButton(UiText.Get("wardrobe/take-off"), RowKind.Close, () => TakeOff(c), null, act).name = "cosmetic-off-" + c.Id;
            else if (owned) RowIcon.IconButton(UiText.Get("common/equip"), RowKind.Item, () => Equip(c, w), "btn--primary", act).name = "cosmetic-equip-" + c.Id;
            else if (c.Has(Cosmetics.Shards))
            {
                var buy = RowIcon.IconButton(UiText.Get("common/buy"), RowKind.Diamond, () => Buy(c, w), "btn--primary", act);
                buy.name = "cosmetic-buy-" + c.Id;
                Ui.SetEnabled(buy, Cosmetics.CanBuyWithShards(w, c));
            }
            if (card.name == popId)
            {
                popId = null;
                App.StartCoroutine(Tween.Pop(card, 1.06f, Timing.Standard));
            }
        }

        /// <summary>The look itself: a portrait in the frame (the party leader's), or a swatch of the theme or backdrop.</summary>
        private VisualElement Preview(CosmeticDef c, VisualElement parent)
        {
            if (c.Kind == CosmeticKind.Frame)
            {
                string lead = S?.Party?.FirstOrDefault();
                var thumb = lead != null ? Ui.Thumb(lead, parent, Kit.Avatar) : Ui.El("thumb", parent);
                thumb.style.width = thumb.style.height = Kit.Avatar;
                CosmeticLooks.DressFrame(thumb, c);
                return thumb;
            }
            var theme = c.Kind == CosmeticKind.Theme ? WindowThemes.Tuned(c.Theme)
                : new WindowThemeDef { Name = c.Id, Gradient = c.Gradient, Texture = c.Texture };
            var tile = Ui.El("thumb", parent);
            tile.style.width = tile.style.height = Kit.Avatar;
            tile.style.backgroundImage = new StyleBackground(WindowThemes.Swatch(theme));
            WindowThemes.DressWith(tile, theme);
            return tile;
        }

        private void Equip(CosmeticDef c, AccountWallet w)
        {
            if (!Cosmetics.Equip(St, w, c)) { App.Toast(UiText.Get("wardrobe/not-yours", ("name", c.Name))); App.Audio.Sfx("ui.error"); return; }
            Changed(c, UiText.Get("wardrobe/equipped", ("name", c.Name)), "ui.equip");
        }

        private void TakeOff(CosmeticDef c)
        {
            Cosmetics.Unequip(St, c.Kind);
            Changed(c, UiText.Get("wardrobe/taken-off", ("name", c.Name)), "ui.select");
        }

        private void Changed(CosmeticDef c, string toast, string cue)
        {
            if (c.Kind == CosmeticKind.Theme) App.ApplySettings();
            App.SaveSettings();
            App.Toast(toast);
            App.Audio.Sfx(cue);
            popId = "cosmetic-" + c.Id;
            Refresh();
        }

        private void Buy(CosmeticDef c, AccountWallet w)
        {
            bool ok = Cosmetics.BuyWithShards(w, c);
            if (ok)
            {
                DiamondExchange.WalletDirty = true;
                App.PersistWallet();
                popId = "cosmetic-" + c.Id;
            }
            App.Toast(ok ? UiText.Get("wardrobe/yours", ("name", c.Name)) : UiText.Get("shop/short", ("shards", ShardText.Plural), ("name", c.Name)), ok ? 2.2f : 3f);
            App.Audio.Sfx(ok ? "ui.diamond" : "ui.error");
            Refresh();
        }
    }
}
