using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    // ─────────────────────────────────────────────────────────────────────────────
    // Skill hexagon board view (GG-T1055)
    // ─────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Draws a <see cref="SkillHexBoard"/> (ContentDb.SkillHex) with <c>generateVisualContent</c>, the way
    /// docs/design/skill-hexagon/app.js render() draws it: the hexagon of radius <see cref="BoardRadius"/> px with a corner
    /// pointing up, six faint stat wedges, the lattice links (ability spokes brighter), passives as small diamonds in their
    /// stat's colour, abilities as circles coloured by their wedge holding the ability's icon, passives holding their stat's glyph (GG-T2852),
    /// Open slots as faint rings; the frontier (buyable next) ringed in accent; a long-press on any node opens its tap-tip card. The hero's trail sits on
    /// top: the Start path in hot, bought nodes in accent, a preview route in fg.
    /// It lives inside a <see cref="PanZoomView"/> (<see cref="Host"/>); a screen that rebuilds keeps one
    /// <see cref="PanZoomState"/> field and hands it to every new host so the pan and zoom survive the rebuild.
    /// A pointer is hit-tested to the nearest lattice point: <see cref="HoverChanged"/> while it moves over the board,
    /// <see cref="Tapped"/> on a click. A press that turned into a pan never reaches <see cref="Tapped"/>: the
    /// PanZoomView swallows the click after a drag before it trickles down to this element.
    /// </summary>
    public sealed class SkillHexView : VisualElement
    {
        /// <summary>Board radius in px (app.js R): the centre-to-corner distance of the outer lattice ring.</summary>
        public const float BoardRadius = 520f;
        /// <summary>Room around the hexagon for the corner labels.</summary>
        public const float Margin = 70f;

        // The design page's palette (docs/design/skill-hexagon/style.css).
        public static readonly Color Bg = Palette.SkillHex.Bg;
        public static readonly Color PanelColor = Palette.SkillHex.Panel;
        public static readonly Color LineColor = Palette.SkillHex.Line;
        public static readonly Color Fg = Palette.SkillHex.Fg;
        public static readonly Color Muted = Palette.SkillHex.Muted;
        public static readonly Color Accent = Palette.SkillHex.Accent;
        public static readonly Color Hot = Palette.SkillHex.Hot;

        private static readonly float Sqrt3 = Mathf.Sqrt(3f);

        public SkillHexBoard Board { get; }

        /// <summary>Raised when the pointer moves onto another lattice point, or off the board (null).</summary>
        public event Action<(int Q, int R)?> HoverChanged;
        /// <summary>Raised when a lattice point is tapped (not after a pan).</summary>
        public event Action<(int Q, int R)> Tapped;

        /// <summary>The lattice point under the pointer, or null.</summary>
        public (int Q, int R)? Hovered { get; private set; }

        private readonly float step;                  // px between neighbouring lattice points (R / Radius)
        private readonly Vector2 centre;              // the board's centre in this element's local space
        private readonly Vector2[] corners = new Vector2[6]; // unit vectors to the six corners, clockwise from the top
        private readonly Color[] statColors = new Color[6];
        private readonly Dictionary<string, Color> colorOf = new Dictionary<string, Color>(StringComparer.Ordinal);
        private readonly List<(int Q, int R)> points = new List<(int, int)>();

        private HashSet<(int Q, int R)> start = new HashSet<(int, int)>();
        private HashSet<(int Q, int R)> bought = new HashSet<(int, int)>();
        private HashSet<(int Q, int R)> preview = new HashSet<(int, int)>();
        private HashSet<(int Q, int R)> frontier = new HashSet<(int, int)>();
        private HashSet<(int Q, int R)> planned = new HashSet<(int, int)>();
        private (int Q, int R)? selected;

        // GG-T2852: node art as child elements in board space, so they pan and zoom with the drawn board. Built once.
        private readonly Dictionary<(int Q, int R), Image> icons = new Dictionary<(int Q, int R), Image>();
        private PanZoomView host;
        private (int Q, int R)? pressedAt;
        private Vector2 pressPan;
        private float pressScale;

        /// <summary>Ability circle radius (owned a little bigger): wide enough to hold the ability's icon.</summary>
        public const float AbilityRadius = 12f;
        private const float AbilityIconSize = 18f;
        /// <summary>Passive diamond half-diagonal: wide enough to hold its stat glyph.</summary>
        public const float PassiveRadius = 7f;
        private const float PassiveGlyphSize = 9f;

        /// <summary>The class whose ability cards the tap-tips show (its weapon and stats fill the numbers); may be null.</summary>
        public ClassDef Wearer { get; set; }

        public SkillHexView(SkillHexBoard board)
        {
            Board = board ?? throw new ArgumentNullException(nameof(board));
            name = "skill-hex";
            int n = Mathf.Max(1, board.Radius);
            step = BoardRadius / n;
            float side = 2f * (BoardRadius + Margin);
            style.width = side;
            style.height = side;
            style.backgroundColor = Bg;
            pickingMode = PickingMode.Position;
            centre = new Vector2(side / 2f, side / 2f);

            for (int k = 0; k < 6; k++)
            {
                float a = (-90f + 60f * k) * Mathf.Deg2Rad;
                corners[k] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            var stats = board.Def.Stats ?? new List<SkillHexStatDef>();
            for (int k = 0; k < 6; k++)
            {
                var s = k < stats.Count ? stats[k] : null;
                statColors[k] = s != null ? Palette.Hex(s.Color, Muted) : Muted;
                if (s?.Id != null) colorOf[s.Id] = statColors[k];
            }
            for (int q = -n; q <= n; q++)
                for (int r = -n; r <= n; r++)
                    if (board.Contains((q, r))) points.Add((q, r));

            generateVisualContent += Draw;
            RegisterCallback<PointerMoveEvent>(e => SetHover(HitTest(e.localPosition)));
            RegisterCallback<PointerLeaveEvent>(_ => SetHover(null));
            RegisterCallback<ClickEvent>(e =>
            {
                var pt = HitTest(e.localPosition);
                if (pt.HasValue) Tapped?.Invoke(pt.Value);
            });

            // GG-T2852: every node explains itself. A tap already selects, so the card opens on a long-press on the node
            // under the press; a press that turned into a pan or pinch shows nothing.
            RegisterCallback<PointerDownEvent>(e =>
            {
                pressedAt = HitTest(e.localPosition);
                pressPan = host != null ? host.Pan : Vector2.zero;
                pressScale = host != null ? host.Scale : 1f;
            }, TrickleDown.TrickleDown);
            Ui.TapTip(this, NodeTip, acts: true);
            AddIcons();
        }

        /// <summary>GG-T2852: each ability slot's icon inside its circle and each stat passive's stat glyph inside its
        /// diamond (<see cref="HeroIcons.Stat"/>), as unpickable child images placed at the node in board space.</summary>
        private void AddIcons()
        {
            var content = GameApp.I?.Content;
            if (content == null) return;
            foreach (var pt in points)
            {
                var node = Board.Node(pt);
                if (node == null) continue;
                Texture2D tex = null;
                float size = 0f;
                if (node.Kind == SkillHexNodeKind.Ability)
                {
                    tex = Art.AbilityIcon(content.TryAbility(node.Ability));
                    size = AbilityIconSize;
                }
                else if (node.Kind == SkillHexNodeKind.Passive && node.Stats != null)
                {
                    foreach (var kv in node.Stats)
                    {
                        var id = HeroIcons.Stat(kv.Key);
                        if (id != null) tex = Art.UiIcon(id);
                        break;
                    }
                    size = PassiveGlyphSize;
                }
                if (tex == null) continue;
                var pos = PositionOf(pt);
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.name = node.Kind == SkillHexNodeKind.Ability ? "skill-hex-icon" : "skill-hex-glyph";
                img.style.position = Position.Absolute;
                img.style.left = pos.x - size / 2f;
                img.style.top = pos.y - size / 2f;
                img.style.width = size;
                img.style.height = size;
                Add(img);
                icons[pt] = img;
            }
            DimIcons();
        }

        /// <summary>GG-T3521: an active on a node is not taught there: the line that says when this hero learns it (its roster
        /// level) or that actives come with levels; null for a passive or reactive, which the node does teach.</summary>
        public static string ActiveNote(ContentDb c, ClassDef hero, AbilityDef a)
        {
            if (c == null || !Convergence.Meta.Progression.IsActive(a)) return null;
            int at = Convergence.Meta.Progression.UnlockLevel(c, hero, a.Id);
            return at > 0 ? UiText.Get("hex/active-at", ("hero", c.ClassName(hero.Id)), ("n", at)) : UiText.Get("hex/active-other");
        }

        /// <summary>Unowned nodes' art sits back; owned nodes' art is full strength.</summary>
        private void DimIcons()
        {
            foreach (var kv in icons) kv.Value.style.opacity = Owns(kv.Key) ? 1f : 0.55f;
        }

        /// <summary>The long-press card for the node under the press: the ability's own card, or the passive's stats.</summary>
        private bool NodeTip(VisualElement body)
        {
            if (!pressedAt.HasValue) return false;
            if (host != null && ((host.Pan - pressPan).sqrMagnitude > 1f || !Mathf.Approximately(host.Scale, pressScale))) return false;
            var node = Board.Node(pressedAt.Value);
            var content = GameApp.I?.Content;
            if (node == null || content == null) return false;
            switch (node.Kind)
            {
                case SkillHexNodeKind.Ability:
                {
                    var ab = content.TryAbility(node.Ability);
                    if (ab == null || !InspectCard.Ability(body, ab, null, Wearer)) return false;
                    if (ActiveNote(content, Wearer, ab) is string note) Ui.Para(note, body, "gold").name = "skill-hex-active-note";
                    return true;
                }
                case SkillHexNodeKind.Passive:
                {
                    var stats = node.Stats ?? new Dictionary<string, int>();
                    var parts = new List<string>();
                    foreach (var kv in stats) parts.Add($"{kv.Key} {(kv.Value >= 0 ? "+" : "")}{kv.Value}");
                    Ui.Heading("Passive · " + string.Join(" · ", parts), body);
                    Ui.Para(UiText.Get("skillhex/stat-node"), body, "dim");
                    foreach (var kv in stats)
                    {
                        var term = content.TryTerm(kv.Key);
                        string val = $"{(kv.Value >= 0 ? "+" : "")}{kv.Value}";
                        GlossaryText.Create(term != null ? $"[{kv.Key}] {val} — {term.Text}" : $"{kv.Key} {val}", "kit-text", body, false);
                    }
                    return true;
                }
                default:
                    Ui.Heading(UiText.Get("skillhex/open-slot"), body);
                    Ui.Para(UiText.Get("skillhex/open-slot-text"), body, "dim");
                    return true;
            }
        }

        /// <summary>A PanZoomView over a new view of <paramref name="board"/>. Pass the screen's long-lived
        /// <paramref name="state"/> field so a rebuild keeps the player's pan and zoom.</summary>
        public static PanZoomView Host(SkillHexBoard board, PanZoomState state, out SkillHexView view)
        {
            var host = new PanZoomView(state) { MinScale = 0.25f };
            view = new SkillHexView(board);
            view.host = host;
            host.Add(view);
            view.AddCornerLabels(host);
            return host;
        }

        /// <summary>
        /// The corner labels (the stat ids) on a layer over <paramref name="host"/>'s viewport rather than in the scaled
        /// board (GG-T2408): fitted whole, the board draws at well under half size, which took labels drawn inside it far
        /// below the 30-px floor (R8). Here they are kit captions at the one GUI size, in the real Heavy cut (POL-A3), each
        /// placed just outside its corner wherever the pan and zoom put it, kept inside the viewport, and hidden while
        /// its corner is panned out of view. The layer takes no taps, so every node under a label still answers.
        /// </summary>
        private void AddCornerLabels(PanZoomView host)
        {
            var layer = new VisualElement { name = "skill-hex-labels", pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.top = layer.style.right = layer.style.bottom = Space.S0;
            host.hierarchy.Add(layer);

            var stats = Board.Def.Stats ?? new List<SkillHexStatDef>();
            var labels = new List<(Label Label, Vector2 Corner, Vector2 Dir)>();
            for (int k = 0; k < 6; k++)
            {
                var id = k < stats.Count ? stats[k]?.Id : null;
                if (string.IsNullOrEmpty(id)) continue;
                var label = Ui.Caption(id, layer, "t-heavy");
                label.name = "skill-hex-label-" + id.ToLowerInvariant();
                label.style.position = Position.Absolute;
                label.style.color = statColors[k];
                labels.Add((label, centre + corners[k] * BoardRadius, corners[k]));
            }

            void Place()
            {
                var view = host.layout.size;
                if (float.IsNaN(view.x) || view.x <= 0f) return;
                foreach (var (label, corner, dir) in labels)
                {
                    var size = label.layout.size;
                    if (float.IsNaN(size.x)) size = Vector2.zero;
                    var at = host.Pan + corner * host.Scale;
                    bool shown = at.x >= 0f && at.y >= 0f && at.x <= view.x && at.y <= view.y;
                    label.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                    if (!shown) continue;
                    // Out from the corner by the label's own half extent along that direction, plus a gap.
                    float reach = Mathf.Abs(dir.x) * size.x / 2f + Mathf.Abs(dir.y) * size.y / 2f + Space.S8;
                    var mid = at + dir * reach;
                    label.style.left = Mathf.Clamp(mid.x - size.x / 2f, 0f, Mathf.Max(0f, view.x - size.x));
                    label.style.top = Mathf.Clamp(mid.y - size.y / 2f, 0f, Mathf.Max(0f, view.y - size.y));
                }
            }
            host.Changed += Place;
            host.RegisterCallback<GeometryChangedEvent>(_ => Place());
            foreach (var (label, _, _) in labels) label.RegisterCallback<GeometryChangedEvent>(_ => Place());
        }

        /// <summary>The hero's trail: its Start path (hot) and the nodes it bought since (accent).</summary>
        public void SetOwned(IEnumerable<(int Q, int R)> startPath, IEnumerable<(int Q, int R)> boughtNodes)
        {
            start = new HashSet<(int, int)>(startPath ?? Array.Empty<(int, int)>());
            bought = new HashSet<(int, int)>(boughtNodes ?? Array.Empty<(int, int)>());
            bought.ExceptWith(start);
            DimIcons();
            MarkDirtyRepaint();
        }

        /// <summary>GG-T2852: every point the hero can buy next (<see cref="SkillHexProgress.Frontier"/>), ringed in accent
        /// so the board shows where the trail can grow; null or empty clears it.</summary>
        public void SetFrontier(IEnumerable<(int Q, int R)> points)
        {
            frontier = new HashSet<(int, int)>(points ?? Array.Empty<(int, int)>());
            MarkDirtyRepaint();
        }

        /// <summary>GG-T2861: the nodes on the hero's shopping list (<see cref="SkillHexCart.Plan"/>), drawn with a dashed
        /// gold ring of their own, wider than the frontier's, so a planned node reads apart from one merely buyable; null or
        /// empty clears it.</summary>
        public void SetPlanned(IEnumerable<(int Q, int R)> points)
        {
            planned = new HashSet<(int, int)>(points ?? Array.Empty<(int, int)>());
            MarkDirtyRepaint();
        }

        /// <summary>A route the player is looking at (e.g. <see cref="SkillHexBoard.CheapestRoute"/> to the hovered node),
        /// drawn in fg; null or empty clears it.</summary>
        public void SetPreview(IEnumerable<(int Q, int R)> route)
        {
            preview = new HashSet<(int, int)>(route ?? Array.Empty<(int, int)>());
            MarkDirtyRepaint();
        }

        /// <summary>Shows a node pressed in and ringed in hot (the one a detail panel is showing); null clears it.</summary>
        public void SetSelected((int Q, int R)? pt)
        {
            selected = pt;
            MarkDirtyRepaint();
        }

        public bool Owns((int Q, int R) pt) => start.Contains(pt) || bought.Contains(pt);

        // ── Geometry ────────────────────────────────────────────────────────────

        /// <summary>A lattice point's position in this element: x = (Q + R/2)·d, y = R·√3/2·d, turned -90° so a corner
        /// points up (app.js rot()), about the element's centre.</summary>
        public Vector2 PositionOf((int Q, int R) pt)
        {
            float x = (pt.Q + pt.R / 2f) * step, y = pt.R * Sqrt3 / 2f * step;
            return centre + new Vector2(y, -x);
        }

        /// <summary>The lattice point nearest a local position, or null when it is off the board or more than half a step
        /// from any point.</summary>
        public (int Q, int R)? HitTest(Vector2 local)
        {
            var v = local - centre;
            float x = -v.y, y = v.x; // undo the -90° turn
            float r = y / (Sqrt3 / 2f * step);
            float q = x / step - r / 2f;
            var pt = AxialRound(q, r);
            if (!Board.Contains(pt)) return null;
            return (PositionOf(pt) - local).sqrMagnitude <= step * step * 0.36f ? pt : ((int, int)?)null;
        }

        private static (int Q, int R) AxialRound(float q, float r)
        {
            float s = -q - r;
            int rq = Mathf.RoundToInt(q), rr = Mathf.RoundToInt(r), rs = Mathf.RoundToInt(s);
            float dq = Mathf.Abs(rq - q), dr = Mathf.Abs(rr - r), ds = Mathf.Abs(rs - s);
            if (dq > dr && dq > ds) rq = -rr - rs;
            else if (dr > ds) rr = -rq - rs;
            return (rq, rr);
        }

        /// <summary>Stat weights at a board-relative point: barycentric in its wedge (corner A, corner B, centre) — app.js
        /// weights(). Returns the wedge index and the A, B and centre weights.</summary>
        private (int K, float A, float B, float O) Weights(Vector2 v)
        {
            float ang = (Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg + 90f + 360f) % 360f;
            int k = Mathf.FloorToInt(ang / 60f) % 6;
            Vector2 ca = corners[k], cb = corners[(k + 1) % 6];
            float det = ca.x * cb.y - ca.y * cb.x;
            float x = v.x / BoardRadius, y = v.y / BoardRadius;
            float a = (x * cb.y - y * cb.x) / det, b = (ca.x * y - ca.y * x) / det;
            return (k, Mathf.Max(0f, a), Mathf.Max(0f, b), Mathf.Max(0f, 1f - a - b));
        }

        private Color AbilityColor(Vector2 pos)
        {
            var w = Weights(pos - centre);
            if (w.O > 0.8f) return Fg;
            return statColors[w.A >= w.B - 1e-5f ? w.K : (w.K + 1) % 6];
        }

        private Color PassiveColor(SkillHexNodeDef node)
        {
            if (node?.Stats != null)
                foreach (var kv in node.Stats)
                    return colorOf.TryGetValue(kv.Key, out var c) ? c : Muted;
            return Muted;
        }

        private static bool IsAbilitySlot((int Q, int R) pt) => SkillHexDef.IsSlot(pt.Q, pt.R);

        // ── Drawing ─────────────────────────────────────────────────────────────

        private void Draw(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;

            // Wedges: stat-tinted triangles from the centre to each pair of corners, edged in the line colour.
            for (int k = 0; k < 6; k++)
            {
                var a = centre + corners[k] * BoardRadius;
                var b = centre + corners[(k + 1) % 6] * BoardRadius;
                p.fillColor = AlphaTimes(statColors[k], 0.035f);
                p.BeginPath();
                p.MoveTo(centre); p.LineTo(a); p.LineTo(b); p.ClosePath();
                p.Fill();
                p.strokeColor = LineColor;
                p.lineWidth = 1f;
                p.Stroke();
            }

            // Lattice links, one stroked path per brightness: ability spokes, then passive-to-passive.
            StrokeLinks(p, true, AlphaTimes(Muted, 0.13f));
            StrokeLinks(p, false, AlphaTimes(Muted, 0.06f));

            // Trail: Start path in hot, bought nodes in accent (each link with a bought end), the preview in fg.
            var hot = new ShapeStyle { Width = 4f, Fill = AlphaTimes(Hot, 0.9f) };
            var acc = new ShapeStyle { Width = 4f, Fill = AlphaTimes(Accent, 0.9f) };
            var pv = new ShapeStyle { Width = 2f, Fill = AlphaTimes(Fg, 0.9f) };
            foreach (var pt in start)
                foreach (var nb in Board.Neighbors(pt))
                    if (start.Contains(nb) && Less(pt, nb)) Shapes.Bar(p, PositionOf(pt), PositionOf(nb), hot);
            foreach (var pt in bought)
                foreach (var nb in Board.Neighbors(pt))
                    if ((bought.Contains(nb) && Less(pt, nb)) || start.Contains(nb)) Shapes.Bar(p, PositionOf(pt), PositionOf(nb), acc);
            foreach (var pt in preview)
                foreach (var nb in Board.Neighbors(pt))
                    if ((preview.Contains(nb) && Less(pt, nb)) || (!preview.Contains(nb) && Owns(nb)))
                        Shapes.Bar(p, PositionOf(pt), PositionOf(nb), pv);

            // GG-T1971: the selected node sits pressed in, as a selected card does (.tap--selected): a dark well under it
            // with a shadowed top rim, drawn before the nodes so the node stays readable on top.
            bool pressed = selected.HasValue && Board.Contains(selected.Value);
            if (pressed)
            {
                var at = PositionOf(selected.Value);
                Shapes.Dot(p, at, AbilityRadius + 5f, new ShapeStyle { Fill = Palette.Black.WithA(0.55f) });
                Shapes.Ring(p, at, AbilityRadius + 4f, new ShapeStyle { Width = 3f, Fill = Palette.Black.WithA(0.7f) }, 180f, 180f);
            }

            // Nodes.
            foreach (var pt in points)
            {
                var node = Board.Node(pt);
                var pos = PositionOf(pt);
                bool own = Owns(pt), inPreview = preview.Contains(pt);
                if (node == null) continue;
                switch (node.Kind)
                {
                    case SkillHexNodeKind.Ability:
                    {
                        var col = AbilityColor(pos);
                        var s = new ShapeStyle { Fill = own ? col : PanelColor, Line = inPreview ? Fg : col, Outline = own ? 2.5f : 2f };
                        Shapes.Dot(p, pos, own ? AbilityRadius + 1f : AbilityRadius, s);
                        break;
                    }
                    case SkillHexNodeKind.Passive:
                        DrawDiamond(p, pos, PassiveRadius, PassiveColor(node), own, inPreview);
                        break;
                    default: // Open slot (or a slot the file left without a kind): a faint ring.
                    {
                        if (own) Shapes.Dot(p, pos, 3f, new ShapeStyle { Fill = Hot });
                        var ring = new ShapeStyle { Width = 1f, Fill = !string.IsNullOrEmpty(node.Note) ? Accent : LineColor };
                        Shapes.Ring(p, pos, 3f, ring);
                        break;
                    }
                }
            }

            // GG-T2852: the frontier (buyable next) ringed in accent just outside each node.
            if (frontier.Count > 0)
            {
                var fr = new ShapeStyle { Width = 2f, Fill = AlphaTimes(Accent, 0.85f) };
                foreach (var pt in frontier)
                {
                    if (!Board.Contains(pt)) continue;
                    var kind = Board.Node(pt)?.Kind;
                    float r = kind == SkillHexNodeKind.Ability ? AbilityRadius + 3.5f : kind == SkillHexNodeKind.Passive ? PassiveRadius + 3f : 6f;
                    Shapes.Ring(p, PositionOf(pt), r, fr);
                }
            }

            // GG-T2861: planned nodes (the shopping list) in a broken gold ring, outside the frontier's ring.
            if (planned.Count > 0)
            {
                var pl = new ShapeStyle { Width = 2.5f, Fill = AlphaTimes(Palette.Gold, 0.95f) };
                foreach (var pt in planned)
                {
                    if (!Board.Contains(pt)) continue;
                    var kind = Board.Node(pt)?.Kind;
                    float r = kind == SkillHexNodeKind.Ability ? AbilityRadius + 7f : kind == SkillHexNodeKind.Passive ? PassiveRadius + 6f : 9f;
                    var at = PositionOf(pt);
                    for (int i = 0; i < 4; i++) Shapes.Ring(p, at, r, pl, i * 90f + 15f, 60f);
                }
            }

            // Selection in hot, set down a little into its well; hover in faint fg.
            if (pressed)
                Shapes.Ring(p, PositionOf(selected.Value) + new Vector2(0f, 1.5f), AbilityRadius + 5f, new ShapeStyle { Width = 2f, Fill = Hot });
            if (Hovered.HasValue && !Hovered.Equals(selected))
                Shapes.Ring(p, PositionOf(Hovered.Value), AbilityRadius + 3f, new ShapeStyle { Width = 1.5f, Fill = AlphaTimes(Fg, 0.6f) });
        }

        private void StrokeLinks(Painter2D p, bool abilitySpokes, Color color)
        {
            p.strokeColor = color;
            p.lineWidth = 1f;
            p.BeginPath();
            foreach (var pt in points)
                foreach (var nb in Board.Neighbors(pt))
                {
                    if (!Less(pt, nb)) continue;
                    bool spoke = IsAbilitySlot(pt) || IsAbilitySlot(nb);
                    if (spoke != abilitySpokes) continue;
                    p.MoveTo(PositionOf(pt));
                    p.LineTo(PositionOf(nb));
                }
            p.Stroke();
        }

        /// <summary>A passive: a small diamond, filled in its stat colour when owned, otherwise only edged (faintly).</summary>
        private static void DrawDiamond(Painter2D p, Vector2 c, float r, Color col, bool own, bool inPreview)
        {
            p.BeginPath();
            p.MoveTo(c + new Vector2(0f, -r));
            p.LineTo(c + new Vector2(r, 0f));
            p.LineTo(c + new Vector2(0f, r));
            p.LineTo(c + new Vector2(-r, 0f));
            p.ClosePath();
            if (own)
            {
                p.fillColor = col;
                p.Fill();
            }
            p.strokeColor = inPreview ? Fg : own ? col : AlphaTimes(col, 0.45f);
            p.lineWidth = 1f;
            p.Stroke();
        }

        private void SetHover((int Q, int R)? pt)
        {
            if (Nullable.Equals(pt, Hovered)) return;
            Hovered = pt;
            MarkDirtyRepaint();
            HoverChanged?.Invoke(pt);
        }

        private static bool Less((int Q, int R) a, (int Q, int R) b) => a.Q < b.Q || (a.Q == b.Q && a.R < b.R);

        private static Color AlphaTimes(Color c, float k) { c.a *= k; return c; }
    }
}
