using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// The shared vendor screen (GG-T2222, docs/DESIGN_SYSTEM.md §3.1): the station's backdrop, the keeper's full portrait
    /// cropped from the top and sinking into the stage behind the menu, the header (Back, the vendor's role, gold), a
    /// speech window (the keeper's greeting, or the selected row's caption) and the bottom-anchored command menu built by
    /// <see cref="VendorMenu"/>. Rows are select-then-confirm; Talk and Exit are handled here, the rest by the vendor.
    /// </summary>
    public abstract class VendorPage : HubPage
    {
        /// <summary>What this vendor offers (<see cref="VendorMenu.Build(ContentDb, SaveData, string, VendorMenuSpec)"/>).</summary>
        protected abstract VendorMenuSpec Menu { get; }
        /// <summary>Runs a Buy, Sell or service row: opens the station screen for it.</summary>
        protected abstract void Open(VendorRow row);
        /// <summary>The keeper's portrait id (a class or a Portraits/ file), or null: the station emblem stands in.</summary>
        protected virtual string Portrait => null;
        /// <summary>The station's emblem: the portrait stand-in and the service rows' icon.</summary>
        protected virtual RowKind Emblem => RowKind.Station;
        /// <summary>The speech window's nameplate.</summary>
        protected virtual string VendorName => Title;
        /// <summary>The line said on arrival (Prose <c>bark:shop/&lt;npc&gt;/greet</c>), or null.</summary>
        protected virtual string Greeting =>
            Npc != null && C.ShopBarks.TryGetValue(Npc + "/greet", out var lines) && lines.Count > 0 ? lines[Random.Range(0, lines.Count)] : null;

        public override bool ShowsNav => false;

        private Label speech;
        private string greeting;
        private readonly List<(VisualElement row, VendorRow def)> rows = new List<(VisualElement, VendorRow)>();

        protected override void Build(VisualElement root)
        {
            var bg = Ui.El("fill", root);
            LivingBackdrop.Show(bg, Backdrop, 1);
            bg.style.unityBackgroundImageTintColor = Palette.Backdrop.Hub;
            var figure = BuildPortrait(root);
            var fade = new VisualElement { pickingMode = PickingMode.Ignore };
            fade.style.position = Position.Absolute;
            fade.style.left = fade.style.right = fade.style.bottom = 0;
            fade.generateVisualContent += StageFade;
            root.Add(fade);

            var col = Ui.El("fill col", root);
            Ui.Header(Title, () => App.Router.Back(), col, out CurrencyBar, Subtitle,
                App.Save != null && App.Router.OnHubTrail && App.Router.PagesAboveHub > 1 ? () => App.Router.Home() : (System.Action)null);
            Body = Ui.PageBody(col);
            Ui.El("grow", Body);
            BuildBody(Body);
            Typography.Watch(Body);
            Ui.Currencies(CurrencyBar, App.Save, ShardsTap);

            // The fade runs from FadeReach above the menu to the bottom, so the figure sinks behind it instead of being cut.
            var menu = Body.Q(VendorMenuName);
            menu?.RegisterCallback<GeometryChangedEvent>(_ =>
                fade.style.top = Mathf.Max(0f, menu.worldBound.yMin - root.worldBound.yMin - FadeReach));
            if (figure != null)
            {
                figure.style.opacity = 0f;
                GameApp.I.StartCoroutine(Tween.Fade(figure, 0f, 1f, Timing.Standard));
            }
            CampTipOverlay.ShowIfPending(this, TipStation);
        }

        private const string VendorMenuName = "vendor-menu";
        /// <summary>How far above the menu the portrait starts fading into the stage (§3.1).</summary>
        private const float FadeReach = Size.PortraitW;

        /// <summary>The keeper in full portrait (R9's named exception), top edge a gap under the header, cropped from the
        /// top so the face sits between the header and the speech window; the station emblem as a sign without art.</summary>
        private VisualElement BuildPortrait(VisualElement root)
        {
            VisualElement figure;
            string id = Portrait;
            if (!string.IsNullOrEmpty(id) && Art.HasPortrait(id))
            {
                figure = new VisualElement();
                figure.style.backgroundImage = new StyleBackground(Art.PortraitFigure(id));
                figure.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                figure.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
                figure.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top);
            }
            else
            {
                figure = RowIcon.SetIcon(RowIcon.IconId(Emblem), null);
                figure.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top);
            }
            bool emblem = string.IsNullOrEmpty(id) || !Art.HasPortrait(id);
            figure.name = "vendor-portrait";
            figure.pickingMode = PickingMode.Ignore;
            figure.style.position = Position.Absolute;
            figure.style.left = figure.style.right = figure.style.bottom = 0;
            figure.style.top = Kit.HeaderHeight + Kit.Gap;
            if (emblem)
            {
                // a small icon stretched to the whole stage is a wall of pixels: hang it as a shop sign instead
                figure.style.left = figure.style.right = Length.Percent(33);
                figure.style.top = Length.Percent(24);
            }
            root.Add(figure);
            return figure;
        }

        /// <summary>Clear at the top to the stage colour at the bottom, drawn as one vertex-tinted quad.</summary>
        private static void StageFade(MeshGenerationContext ctx)
        {
            var r = ctx.visualElement.contentRect;
            if (r.width <= 0f || r.height <= 0f) return;
            var clear = Palette.Ink.WithA(0f);
            var mesh = ctx.Allocate(4, 6);
            mesh.SetAllVertices(new[]
            {
                new Vertex { position = new Vector3(r.xMin, r.yMax, Vertex.nearZ), tint = Palette.Ink },
                new Vertex { position = new Vector3(r.xMin, r.yMin, Vertex.nearZ), tint = clear },
                new Vertex { position = new Vector3(r.xMax, r.yMin, Vertex.nearZ), tint = clear },
                new Vertex { position = new Vector3(r.xMax, r.yMax, Vertex.nearZ), tint = Palette.Ink },
            });
            mesh.SetAllIndices(new ushort[] { 0, 1, 2, 2, 3, 0 });
        }

        protected override void BuildBody(VisualElement body)
        {
            rows.Clear();
            var talk = VendorMenu.TalkState(C, S, Npc, out var topic);
            var spec = Menu;
            var defs = VendorMenu.Build(spec, talk);
            foreach (var d in defs)
                d.Caption ??= d.Kind == VendorRowKind.Exit ? UiText.Get("vendor/exit-camp")
                    : d.Enabled ? UiText.Get("vendor/talk-to", ("name", spec.Name)) : UiText.Get("vendor/nothing-to-say");
            greeting = Greeting ?? "";

            var say = Ui.Panel(body, null, false, "vendor-speech");
            Ui.Name(VendorName, say, "gold");
            speech = Ui.Para(greeting, say);
            speech.name = "vendor-line";

            var menu = Ui.Panel(body, null, false, VendorMenuName);
            menu.AddToClassList("vendor-menu");
            foreach (var def in defs)
            {
                var d = def;
                var row = Ui.MenuRow(d.Kind == VendorRowKind.Service ? d.Label : UiText.Get("vendor/row/" + d.Id), "", () => Run(d, topic), menu, null, d.Enabled);
                row.name = "vendor-" + d.Id;
                row.KindIcon(KindOf(d));
                if (d.New) Ui.TapTip(Ui.Badge("New", row), "vendor-new", acts: true); // GG-T2788: its own term (glossary "new" is a stage's); the row acts, so a long-press
                // After the row's own select-then-confirm: the speech line follows the selection; a dimmed row never stays selected.
                row.RegisterCallback<ClickEvent>(_ =>
                {
                    if (!d.Enabled) { row.RemoveFromClassList("menu-row--selected"); App.Toast(d.Caption); }
                    Speak();
                });
                row.RegisterCallback<PointerEnterEvent>(_ => Speak());
                rows.Add((row, d));
            }
        }

        /// <summary>The speech line: the selected row's caption, else the greeting.</summary>
        private void Speak()
        {
            var sel = rows.FirstOrDefault(r => r.row.ClassListContains("menu-row--selected"));
            if (speech != null) speech.text = sel.def != null ? sel.def.Caption : greeting;
        }

        private void Run(VendorRow row, DialogueDef topic)
        {
            switch (row.Kind)
            {
                case VendorRowKind.Exit: App.Router.Back(); break;
                case VendorRowKind.Talk: if (topic != null) App.Router.Push(new DialogueScreen(topic, (string)null, (GameScreen)null)); break;
                default: Open(row); break;
            }
        }

        private RowKind KindOf(VendorRow row)
        {
            switch (row.Kind)
            {
                case VendorRowKind.Buy:
                case VendorRowKind.Sell: return RowKind.Shop;
                case VendorRowKind.Talk: return RowKind.Talk;
                case VendorRowKind.Exit: return RowKind.Back;
                default: return Emblem;
            }
        }
    }
}
