using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2938 (GG-T2921 part 3): the Pioneer Pack thank-you card. Shown once, on the full game's first campaign start (or
    /// load) after the demo was finished on this login, before the first road: <see cref="ShowIfDue"/> claims the pack
    /// (<see cref="PioneerPack.Claim"/>) and persists the wallet and the save, then this card shows the thank-you words
    /// (the full game storyline's Pioneer crawl, crawl:story/cdos/pioneer, from the Prose snapshot), each granted item with
    /// its icon and count (tap: the item's card), the Camp Kit and the Pioneer frame badge (tap: what it is; Equip puts it
    /// on now, the Wardrobe keeps it). Never in the demo. Continue sits right; Android Back answers Continue. Single lines
    /// marquee; story paragraphs wrap.
    /// </summary>
    public sealed class PioneerCardScreen : GameScreen
    {
        private readonly Action then;
        private bool done;

        private PioneerCardScreen(Action then) { this.then = then; }

        public override string Id => "pioneer-card";

        /// <summary>When the Pioneer Pack is due (<see cref="PioneerPack.Due"/>, never in <see cref="Demo.Active"/> or the
        /// scripted tour), claims it into the current save, writes the wallet and the save, and pushes the card, which runs
        /// <paramref name="next"/> on Continue. Otherwise runs <paramref name="next"/> at once.</summary>
        public static void ShowIfDue(Action next)
        {
            var app = GameApp.I;
            var w = DiamondExchange.Wallet;
            if (app == null || app.Save == null || DemoMode.Active || !PioneerPack.Due(w, Demo.Active)
                || !PioneerPack.Claim(w, app.Save, app.Content))
            {
                next?.Invoke();
                return;
            }
            DiamondExchange.WalletDirty = true;
            app.PersistWallet();
            app.Persist();
            app.Router.Push(new PioneerCardScreen(next));
        }

        /// <summary>The thank-you paragraphs: the full game storyline's Pioneer crawl (<see cref="StorylineDef.Pioneer"/>)
        /// as <see cref="ProseText.Join"/> filled them into <see cref="ContentDb.StoryParagraphs"/>. Empty until authored.</summary>
        public static IReadOnlyList<string> Words()
        {
            var c = GameApp.I?.Content;
            var key = c?.FullGame?.Pioneer;
            return key != null && c.StoryParagraphs.TryGetValue(key, out var p) ? p : (IReadOnlyList<string>)Array.Empty<string>();
        }

        protected override void Build(VisualElement root)
        {
            var bg = Ui.El("fill", root);
            LivingBackdrop.Show(bg, "cityruins", 0);
            var shade = Ui.El("fill", root);
            shade.style.backgroundColor = Palette.Ink.WithA(0.45f);

            var col = Ui.El("fill col", root);
            Ui.Header("A gift for a Pioneer", null, col, out _);
            var body = Ui.PageBody(col);
            var scroll = Ui.List(body);
            scroll.name = "pioneer-list";
            var list = scroll.contentContainer;

            var words = Ui.Panel(list, null, false, "pioneer-words");
            foreach (var para in Words())
            {
                if (string.IsNullOrWhiteSpace(para)) continue;
                var line = Ui.Para(para, words, "shadow");
                Ui.NoTip(line, "story line; the words are the explanation");
            }
            if (words.childCount == 0)
            {
                var thanks = Ui.Para("Thank you for walking the demo's road. These are yours for the long one.", words, "shadow");
                thanks.name = "pioneer-thanks";
                Ui.NoTip(thanks, "story line; the words are the explanation");
            }

            var items = Ui.ListPanel(list, "The Pioneer Pack", "pioneer-items");
            var c = App.Content;
            foreach (var kv in PioneerPack.Items)
            {
                var it = c?.TryItem(kv.Key);
                if (it == null || kv.Value <= 0) continue;
                var row = Ui.MenuRow(it.Name, "x" + kv.Value, null, items).WithKindIcon(RowKind.Item, Art.ItemIcon(it.Id));
                row.name = "pioneer-item-" + it.Id;
                Ui.TapTip(row, b => InspectCard.Item(b, it));
            }
            var kit = Ui.MenuRow("Camp Kit", "x" + PioneerPack.CampKitCount, null, items).WithKindIcon(RowKind.Station);
            kit.name = "pioneer-campkit";
            Ui.TapTip(kit, "camp-kit");

            Frame(list);

            var foot = Ui.Footer(body, "pioneer-footer");
            var go = Ui.Button("Continue", Continue, "btn--primary", foot);
            go.name = "pioneer-continue";
            go.style.marginLeft = StyleKeyword.Auto; // mobile rules: the primary action sits right
            Ui.TapTip(go, new GlossaryEntry
            {
                Id = "pioneer-continue", Term = "Continue",
                Text = "On to the road. The pack is already in your bag, and the frame in your Wardrobe.",
            });
        }

        /// <summary>The Pioneer frame badge: the party leader's portrait in it, its name, and Equip (or Equipped).</summary>
        private void Frame(VisualElement list)
        {
            var frame = CosmeticLooks.Of(PioneerPack.FrameId);
            if (frame == null) return;
            var card = Ui.Panel(list, "Pioneer frame", false, "pioneer-frame");
            var row = Ui.El("row", card);
            row.style.alignItems = Align.Center;
            string lead = App.Save?.Party?.FirstOrDefault();
            var thumb = lead != null ? Ui.Thumb(lead, row, Kit.Avatar) : Ui.El("thumb", row);
            thumb.style.width = thumb.style.height = Kit.Avatar;
            CosmeticLooks.DressFrame(thumb, frame);
            thumb.name = "pioneer-frame-badge";
            Ui.Margin(thumb, right: Space.S24);
            var info = new GlossaryEntry
            {
                Id = "pioneer-frame", Term = frame.Name + " frame",
                Text = "A portrait frame only demo players get. Equip it here or any time from the Wardrobe in Settings.",
            };
            Ui.TapTip(thumb, info);
            var colm = Ui.El("col grow", row);
            colm.style.flexShrink = 1; colm.style.minWidth = 0;
            var name = Ui.Caption("Yours to wear", colm, "gold");
            Ui.Marquee(name);
            Ui.TapTip(name, info);
            var st = App.Settings;
            bool on = st != null && Cosmetics.Equipped(st, CosmeticKind.Frame) == frame.Id;
            var act = Ui.Actions(colm);
            if (on)
            {
                var eq = Ui.Caption("Equipped", act, "good");
                eq.name = "pioneer-frame-equipped";
                Ui.NoTip(eq, "plain status line; nothing to explain");
                return;
            }
            var equip = RowIcon.IconButton("Equip", RowKind.Item, () => Equip(frame), null, act);
            equip.name = "pioneer-frame-equip";
            Ui.TapTip(equip, new GlossaryEntry { Id = "pioneer-frame-equip", Term = "Equip", Text = "Wear the Pioneer frame on your heroes' portraits now." });
        }

        private void Equip(CosmeticDef frame)
        {
            if (App.Settings == null || !Cosmetics.Equip(App.Settings, DiamondExchange.Wallet, frame)) { App.Audio.Sfx("ui.error"); return; }
            App.SaveSettings();
            App.Toast(frame.Name + " frame equipped");
            App.Audio.Sfx("ui.equip");
            Refresh();
        }

        private void Continue()
        {
            if (done) return;
            done = true;
            App.Audio.Sfx("ui.select");
            then?.Invoke();
        }

        public override bool OnBack()
        {
            Continue();
            return false;
        }
    }
}
