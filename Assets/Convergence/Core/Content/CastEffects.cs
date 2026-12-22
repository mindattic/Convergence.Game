using System;
using System.Collections.Generic;
using System.Linq;

namespace Convergence.Core.Content
{
    // MA:ARCH(GG-T3715 < GG-T3699) Cast effect recipes
    //   Purpose:   each castable ability's own 3D effect, as data, so an effect is authored, reviewed and signed off as one record.
    //   Shape:     cinematics.json { "Effects": [ CastEffectDef ] }; a CastEffectDef is a shot, two colours, an impact moment and
    //              a list of CastLayerDef. A layer is one drawn thing (a prop volley, a ring on the ground, a beam...).
    //   Flow:      cinematics.json -> ContentDb.CastEffects -> CastCinematic.Play(effect) -> CastFx draws the layers in the 3D rig.
    //   Contracts: Core knows no Unity type. Time inside an effect is a share 0..1 of its run, so Seconds rescales all of it.
    //              Every Skill, Spell and Item ability has a recipe and no two recipes are the same picture (Validate).
    //   Files:     Core/Content/CastEffects.cs, App/Battle/Cinematic/CastFx.cs, Resources/Shaders/CastFx.shader,
    //              App/Battle/CastCinematic.cs (plays it), App/Dev/Lab/EffectScene.cs (shows one alone),
    //              Resources/Content/cinematics.json (the recipes).

    /// <summary>What a <see cref="CastLayerDef"/> draws (docs/gdd/11-art-and-effects.md "Effect grammar").</summary>
    public enum CastLayerKind
    {
        /// <summary>A volley of one low-poly model (<see cref="CastLayerDef.Prop"/>) on a prop motion (<see cref="CastLayerDef.Move"/>).</summary>
        Prop,
        /// <summary>A cloud of small lights moving as <see cref="CastLayerDef.Move"/> says.</summary>
        Motes,
        /// <summary>A shockwave spreading over the ground from <see cref="CastLayerDef.To"/>.</summary>
        Ring,
        /// <summary>A turning magic circle on the ground at <see cref="CastLayerDef.To"/>.</summary>
        Sigil,
        /// <summary>Glowing cracks spreading through the ground at <see cref="CastLayerDef.To"/>.</summary>
        Crack,
        /// <summary>A fan over the ground from <see cref="CastLayerDef.From"/> toward <see cref="CastLayerDef.To"/>.</summary>
        Cone,
        /// <summary>A column of light standing on <see cref="CastLayerDef.To"/>.</summary>
        Pillar,
        /// <summary>A straight ray from <see cref="CastLayerDef.From"/> to <see cref="CastLayerDef.To"/>.</summary>
        Beam,
        /// <summary>A jagged, flickering ray from <see cref="CastLayerDef.From"/> to <see cref="CastLayerDef.To"/>.</summary>
        Lightning,
        /// <summary>A slow, swaying link whose light runs from <see cref="CastLayerDef.From"/> to <see cref="CastLayerDef.To"/>.</summary>
        Tether,
        /// <summary>A crescent cut across <see cref="CastLayerDef.To"/>.</summary>
        Slash,
        /// <summary>A half sphere of light over <see cref="CastLayerDef.To"/>.</summary>
        Dome,
        /// <summary>Billowing smoke, dust or gas around <see cref="CastLayerDef.To"/>.</summary>
        Cloud,
    }

    /// <summary>A point a layer starts from or ends at. Any <c>Target</c> point draws the layer once per target.</summary>
    public enum CastPoint
    {
        /// <summary>The caster's chest.</summary>
        Caster,
        CasterFeet,
        /// <summary>Over the caster's head.</summary>
        CasterAbove,
        /// <summary>A target's chest.</summary>
        Target,
        TargetFeet,
        /// <summary>High over a target: where rain, bolts and falling things start.</summary>
        TargetAbove,
        /// <summary>The ground at the middle of every target.</summary>
        Centre,
    }

    /// <summary>One drawn part of a cast effect.</summary>
    public sealed class CastLayerDef
    {
        public CastLayerKind Kind;
        /// <summary><see cref="CastLayerKind.Prop"/> only: which model (<see cref="CastEffectSheet.Props"/>).</summary>
        public string Prop;
        /// <summary>How a Prop (<see cref="CastEffectSheet.PropMoves"/>) or Motes (<see cref="CastEffectSheet.MoteMoves"/>) travels; null for the rest.</summary>
        public string Move;
        public CastPoint From = CastPoint.Caster;
        public CastPoint To = CastPoint.Target;
        /// <summary>When it starts and ends, as shares of the effect (0..1).</summary>
        public float Start;
        public float End = 1f;
        /// <summary>How many: props in the volley, motes in the cloud, arms of a crack, strokes of a slash, points of a sigil's star.</summary>
        public int Count = 1;
        /// <summary>Its size in board tiles: a Ring's, Sigil's or Crack's radius, a Dome's or Pillar's width, a Slash's length, how
        /// far Motes or a Cloud reach, a ray's thickness. For a Prop, a scale on the model's own size (a sword is 0.95 tiles).</summary>
        public float Size = 1f;
        /// <summary>"main", "accent", "white", "dark" or #RRGGBB.</summary>
        public string Color = "main";

        /// <summary>Drawn once per target.</summary>
        [Newtonsoft.Json.JsonIgnore]
        public bool PerTarget => IsTarget(To) || UsesFrom && IsTarget(From);

        /// <summary>The layer travels, so <see cref="From"/> means something.</summary>
        [Newtonsoft.Json.JsonIgnore]
        public bool UsesFrom => Kind == CastLayerKind.Prop || Kind == CastLayerKind.Cone || Kind == CastLayerKind.Beam || Kind == CastLayerKind.Lightning
            || Kind == CastLayerKind.Tether || Kind == CastLayerKind.Motes && string.Equals(Move, "stream", StringComparison.OrdinalIgnoreCase);

        private static bool IsTarget(CastPoint p) => p == CastPoint.Target || p == CastPoint.TargetFeet || p == CastPoint.TargetAbove;
    }

    /// <summary>One ability's 3D cast effect (cinematics.json).</summary>
    public sealed class CastEffectDef
    {
        /// <summary>The ability's id in abilities.json.</summary>
        public string Id;
        /// <summary>One line for the person signing it off: what they should see.</summary>
        public string Brief;
        /// <summary>The camera shot (<see cref="CastEffectSheet.Shots"/>), or null to rotate through the cast shape's shots.</summary>
        public string Shot;
        /// <summary>The effect's two colours, #RRGGBB.</summary>
        public string Color;
        public string Accent;
        /// <summary>The share of the effect at which it lands: the hit flash, the shake and the numbers start here.</summary>
        public float Impact = 0.55f;
        /// <summary>Seconds the effect runs, over the camera's hold.</summary>
        public float Seconds = 1f;
        /// <summary>How hard the camera shakes at the impact, 0..1.</summary>
        public float Shake;
        /// <summary>How bright the screen blinks at the impact, 0..1. One blink an effect.</summary>
        public float Flash;
        public List<CastLayerDef> Layers = new List<CastLayerDef>();
    }

    /// <summary>cinematics.json (GG-T3715): the 3D cast effect of every castable ability.</summary>
    public sealed class CastEffectSheet
    {
        public static readonly string[] Shots = { "PushIn", "Arc", "Crane", "LowOrbit", "SnapZoom" };
        /// <summary>The model ids App's CastProps can build; CastPropsTests keeps the two lists the same.</summary>
        public static readonly string[] Props =
        {
            "dagger", "sword", "shuriken", "arrow", "axe", "hammer", "spear", "cloud", "flame", "bolt", "ice", "rock", "leaf", "droplet",
            "wave", "orb", "shield", "potion", "star", "sparkle", "skull", "feather", "note", "chain", "gear",
            "fist", "boot", "claw", "bomb", "net", "trap", "parcel", "coin", "crystal", "thorn", "lantern", "bell", "heart", "eye",
            "hook", "scythe", "banner", "mask", "hourglass", "bullet", "snowflake", "book", "wing", "paw", "card",
        };
        public static readonly string[] PropMoves = { "fly-to", "orbit", "rain", "burst", "hover-bob", "rise", "slam" };
        public static readonly string[] MoteMoves = { "rise", "fall", "gather", "burst", "spiral", "stream" };
        public const int MinLayers = 3, MaxLayers = 9, MaxProps = 12, MaxMotes = 60;
        public const float MinSeconds = 0.6f, MaxSeconds = 1.8f;

        public List<CastEffectDef> Effects = new List<CastEffectDef>();

        private Dictionary<string, CastEffectDef> byId;

        /// <summary>The recipe for an ability, or null.</summary>
        public CastEffectDef Find(string abilityId)
        {
            if (abilityId == null) return null;
            if (byId == null || byId.Count != Effects.Count)
            {
                byId = new Dictionary<string, CastEffectDef>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in Effects) if (e?.Id != null) byId[e.Id] = e;
            }
            return byId.TryGetValue(abilityId, out var def) ? def : null;
        }

        /// <summary>An ability a hero, a foe or an item can cast, so one that plays the cinematic.</summary>
        public static bool Castable(AbilityDef a) => a != null && a.Kind != AbilityKind.Passive && a.Kind != AbilityKind.Reactive;

        /// <summary>What the eye tells effects apart by: the shot and each layer's kind, model, path, points and rough count.
        /// Colours and timings are left out, so a recolour or a retime of another effect counts as the same picture.</summary>
        public static string Picture(CastEffectDef e) => (e.Shot ?? "") + "|" + string.Join("|", e.Layers.Select(l =>
            $"{l.Kind},{l.Prop},{l.Move},{(l.UsesFrom ? l.From.ToString() : "")},{l.To},{(l.Count > 12 ? l.Count / 12 * 12 : l.Count)}").OrderBy(x => x, StringComparer.Ordinal));

        public static void Validate(ContentDb db, List<string> p)
        {
            var s = db.CastEffects;
            if (s == null || s.Effects.Count == 0) return; // fixtures without the file
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var pictures = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var e in s.Effects)
            {
                if (e == null || string.IsNullOrEmpty(e.Id)) { p.Add("cinematics: an effect with no Id"); continue; }
                string w = $"cinematics {e.Id}";
                if (!seen.Add(e.Id)) p.Add($"{w}: duplicate Id");
                if (!db.Abilities.TryGetValue(e.Id, out var a)) p.Add($"{w}: no such ability");
                else if (!Castable(a)) p.Add($"{w}: {a.Kind} abilities are never cast, so they have no effect");
                if (string.IsNullOrWhiteSpace(e.Brief)) p.Add($"{w}: no Brief");
                if (e.Shot != null && !Shots.Contains(e.Shot)) p.Add($"{w}: unknown Shot '{e.Shot}'");
                if (!IsHex(e.Color)) p.Add($"{w}: Color '{e.Color}' is not #RRGGBB");
                if (!IsHex(e.Accent)) p.Add($"{w}: Accent '{e.Accent}' is not #RRGGBB");
                void Range(float v, float lo, float hi, string name) { if (!(v >= lo && v <= hi)) p.Add($"{w}: {name} {v} out of range [{lo}, {hi}]"); }
                Range(e.Impact, 0.1f, 0.9f, "Impact");
                Range(e.Seconds, MinSeconds, MaxSeconds, "Seconds");
                Range(e.Shake, 0f, 1f, "Shake");
                Range(e.Flash, 0f, 1f, "Flash");
                Range(e.Layers.Count, MinLayers, MaxLayers, "Layers");
                for (int i = 0; i < e.Layers.Count; i++) Layer(e.Layers[i], $"{w} layer {i + 1}", p);
                string pic = Picture(e);
                if (pictures.TryGetValue(pic, out var other)) p.Add($"{w}: the same picture as {other}; every ability needs its own");
                else pictures[pic] = e.Id;
            }
            foreach (var a in db.Abilities.Values)
                if (Castable(a) && !seen.Contains(a.Id)) p.Add($"cinematics: ability '{a.Id}' has no effect");
        }

        private static void Layer(CastLayerDef l, string w, List<string> p)
        {
            if (l == null) { p.Add($"{w}: empty"); return; }
            bool prop = l.Kind == CastLayerKind.Prop, motes = l.Kind == CastLayerKind.Motes;
            if (prop && !Props.Contains(l.Prop)) p.Add($"{w}: unknown Prop '{l.Prop}'");
            if (!prop && l.Prop != null) p.Add($"{w}: a {l.Kind} has no Prop");
            if (prop && !PropMoves.Contains(l.Move)) p.Add($"{w}: unknown prop Move '{l.Move}'");
            if (motes && !MoteMoves.Contains(l.Move)) p.Add($"{w}: unknown mote Move '{l.Move}'");
            if (!prop && !motes && l.Move != null) p.Add($"{w}: a {l.Kind} has no Move");
            if (!(l.Start >= 0f && l.End <= 1f && l.End - l.Start >= 0.08f)) p.Add($"{w}: Start {l.Start} to End {l.End} must lie in 0..1 and last 0.08 or more");
            int max = motes ? MaxMotes : prop ? MaxProps : 8;
            if (l.Count < 1 || l.Count > max) p.Add($"{w}: Count {l.Count} out of range [1, {max}]");
            if (!(l.Size >= 0.2f && l.Size <= 6f)) p.Add($"{w}: Size {l.Size} out of range [0.2, 6]");
            if (l.Color != "main" && l.Color != "accent" && l.Color != "white" && l.Color != "dark" && !IsHex(l.Color)) p.Add($"{w}: Color '{l.Color}' is not main, accent, white, dark or #RRGGBB");
        }

        private static bool IsHex(string c) => c != null && c.Length == 7 && c[0] == '#' && c.Skip(1).All(Uri.IsHexDigit);
    }
}
