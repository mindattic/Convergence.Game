using System.Collections.Generic;
using Convergence.Core;
using Convergence.Core.Content;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2442 (BIBLE §14.26): one power site drawn on the board's ground, under the units. A place of power is a rune
    /// ring (a soft disc, a ring and eight rune ticks) centred on its tile, or on the middle of its 2x2; a leyline is a
    /// glowing band joining the centres of its edge-adjacent tiles, with a small node on each tile. Both take the site's
    /// tint; <see cref="Pulse"/> (0..1) breathes the glow, held at 0.5 under Reduce Motion.
    /// </summary>
    public sealed class PowerSiteMark : VisualElement
    {
        private readonly PowerSiteDef site;
        private readonly Color tint;
        public float Pulse = 0.5f;

        public PowerSiteMark(PowerSiteDef site, Color tint)
        {
            this.site = site;
            this.tint = tint;
            generateVisualContent += Draw;
        }

        private static Vector2 Centre(Coord c) => new Vector2((c.X + 0.5f) * BoardView.Tile, (c.Y + 0.5f) * BoardView.Tile);

        private void Draw(MeshGenerationContext ctx)
        {
            if (site == null || site.Tiles.Count == 0) return;
            var p = ctx.painter2D;
            float glow = 0.35f + 0.3f * Pulse;
            if (site.Kind == PowerSiteKind.Place) DrawPlace(p, glow);
            else DrawLeyline(p, glow);
        }

        private void DrawPlace(Painter2D p, float glow)
        {
            // One ring over the whole place: a single tile, or the middle of a 2x2.
            Vector2 sum = Vector2.zero;
            foreach (var c in site.Tiles) sum += Centre(c);
            var mid = sum / site.Tiles.Count;
            float r = BoardView.Tile * (site.Tiles.Count > 1 ? 0.82f : 0.4f);
            p.fillColor = tint.WithA(0.12f + 0.1f * Pulse);
            p.BeginPath(); p.Arc(mid, r, 0f, 360f); p.Fill();
            p.lineWidth = 5f;
            p.strokeColor = tint.WithA(glow + 0.25f);
            p.BeginPath(); p.Arc(mid, r, 0f, 360f); p.Stroke();
            p.lineWidth = 2f;
            p.strokeColor = tint.WithA(glow);
            p.BeginPath(); p.Arc(mid, r * 0.72f, 0f, 360f); p.Stroke();
            // Eight rune ticks between the two rings.
            p.lineWidth = 4f;
            p.strokeColor = tint.WithA(glow + 0.2f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                p.BeginPath(); p.MoveTo(mid + dir * r * 0.76f); p.LineTo(mid + dir * r * 0.94f); p.Stroke();
            }
        }

        private void DrawLeyline(Painter2D p, float glow)
        {
            var links = new List<(Vector2, Vector2)>();
            for (int i = 0; i < site.Tiles.Count; i++)
                for (int j = i + 1; j < site.Tiles.Count; j++)
                    if (site.Tiles[i].Manhattan(site.Tiles[j]) == 1) links.Add((Centre(site.Tiles[i]), Centre(site.Tiles[j])));
            p.lineCap = LineCap.Round;
            // A wide soft band under a bright core.
            p.lineWidth = BoardView.Tile * 0.22f;
            p.strokeColor = tint.WithA(0.12f + 0.12f * Pulse);
            foreach (var (a, b) in links) { p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke(); }
            p.lineWidth = 4f;
            p.strokeColor = tint.WithA(glow + 0.2f);
            foreach (var (a, b) in links) { p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke(); }
            p.fillColor = tint.WithA(glow + 0.25f);
            foreach (var c in site.Tiles) { p.BeginPath(); p.Arc(Centre(c), BoardView.Tile * 0.07f, 0f, 360f); p.Fill(); }
        }
    }
}
