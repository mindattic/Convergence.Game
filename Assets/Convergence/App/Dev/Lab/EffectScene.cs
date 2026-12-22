#if CONVERGENCE_DEV || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App.Dev
{
    // MA:ARCH(GG-T3716 < GG-T3699) Developer Scene
    //   Purpose:   the owner looks at one ability effect alone, over and over, without playing a battle (owner 2026-12-21).
    //   Shape:     a full screen: a real board with the ability's own caster and fitting targets, the ability's name and facts,
    //              Previous / Play / Next, a loop switch, a speed (1, 1/2, 1/4), and lists to pick a hero, then one of its abilities.
    //   Flow:      Settings > Developer > Developer Scene, or a launch into "lab:effect:<abilityId>" (tools/effects.py and the
    //              Studio's Launch button) -> EffectScene -> CastCinematic.Play with that ability's recipe, nothing else.
    //   Contracts: dev builds and the editor only. Never touches the save. Automation can play an id and hold any moment of it
    //              (AutomationServer "effect" route), which is how stills and clips are made.
    //   Files:     this, ScenarioBuilder.cs and ScenarioLander.cs (the target), SettingsScreen.cs (the row),
    //              AutomationServer.Dev.cs (the route), tools/effects.py.
    //   Mockup:    [Back]        Developer Scene
    //              Red Mage  -  Fireball   Spell, Fire, one foe
    //              [ board: caster below, foes above ]
    //              [Previous] [Play] [Next]   Loop: On   Speed: 1x
    //              [Fireball] [Ignite] [Frost] [Bolt]
    //              [Heroes v]

    /// <summary>GG-T3716: plays one ability's 3D cast effect alone (<c>lab:effect:&lt;abilityId&gt;</c>). Dev text, English only,
    /// never shipped.</summary>
    public sealed class EffectScene : GameScreen
    {
        private const string Target = "effect";
        private const int SceneRows = 6;
        private const float LoopGap = 0.5f;
        private static readonly float[] Speeds = { 1f, 0.5f, 0.25f };

        /// <summary>A scenario's lab room names this scene: "effect" or "effect:&lt;abilityId&gt;".</summary>
        public static bool IsTarget(string room) => room != null && (room.Equals(Target, StringComparison.OrdinalIgnoreCase)
            || room.StartsWith(Target + ":", StringComparison.OrdinalIgnoreCase));

        public static string AbilityOf(string room)
        {
            int i = room.IndexOf(':');
            return i < 0 || i == room.Length - 1 ? null : room.Substring(i + 1).Trim();
        }

        /// <summary>Who casts what: every hero's, foe's and leftover ability, in the order the lists and Next walk.</summary>
        private sealed class Owner
        {
            public string Name;
            public ClassDef Class;
            public List<AbilityDef> Abilities;
        }

        private readonly string wanted;
        private readonly Dictionary<int, Unit> units = new Dictionary<int, Unit>();
        private List<Owner> owners;
        private Owner owner;
        private AbilityDef ability;
        private bool loop, picking;
        private int speed, plays;
        private float speedWas;
        private Coroutine driver;
        private BoardView board;
        private VisualElement frame, stage, choices;
        private Label title, facts, brief;
        private Button loopButton, speedButton;

        public EffectScene(string abilityId) { wanted = abilityId; }

        public override string Id => "effects";
        public string Current => ability?.Id;
        public float Seconds => App.Content.CastEffects.Find(ability?.Id)?.Seconds ?? 0f;
        public IReadOnlyList<string> AllIds => owners.SelectMany(o => o.Abilities).Select(a => a.Id).Distinct().ToList();

        protected override void Build(VisualElement root)
        {
            BuildOwners();
            var col = Ui.El("fill col", root);
            Ui.Header("Developer Scene", () => App.Router.Back(), col, out _);
            var body = Ui.PageBody(col);
            var page = Ui.Panel(body, null, true, "effect-scene");
            title = Ui.Heading("", page);
            title.name = "effect-title";
            facts = Ui.Caption("", page);
            brief = Ui.Para("", page);
            brief.style.whiteSpace = WhiteSpace.Normal;
            frame = Ui.El(null, page);
            frame.name = "effect-board";
            frame.style.overflow = Overflow.Hidden;
            frame.style.flexShrink = 0;
            frame.style.marginTop = frame.style.marginBottom = Space.S16;
            frame.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            frame.RegisterCallback<PointerDownEvent>(_ => Play());

            var row = Ui.Actions(page);
            Ui.Button("Previous", () => Step(-1), "btn--small", row).name = "effect-prev";
            Ui.Button("Play", Play, "btn--small", row).name = "effect-play";
            Ui.Button("Next", () => Step(1), "btn--small", row).name = "effect-next";
            var row2 = Ui.Actions(page);
            loopButton = Ui.Button("", () => { loop = !loop; Labels(); if (loop) Play(); }, "btn--small", row2);
            loopButton.name = "effect-loop";
            speedButton = Ui.Button("", () => { speed = (speed + 1) % Speeds.Length; Tween.Speed = Speeds[speed]; Labels(); }, "btn--small", row2);
            speedButton.name = "effect-speed";
            Ui.Button("Choose who", () => { picking = !picking; Choices(); }, "btn--small", row2).name = "effect-owners";
            choices = Ui.ListPanel(page, null, "effect-choices");
            speedWas = Tween.Speed;
            var first = Resolve(wanted) ?? owners[0].Abilities[0];
            Select(first);
        }

        public override void OnShown()
        {
            Tween.Speed = Speeds[speed];
            Play();
        }

        public override void OnHidden()
        {
            StopPlaying();
            Tween.Speed = speedWas;
        }

        private AbilityDef Resolve(string id) => id != null && App.Content.Abilities.TryGetValue(id, out var a) && CastEffectSheet.Castable(a) ? a : null;

        /// <summary>Shows and plays an ability; <paramref name="hold"/> freezes it at that share of its effect.</summary>
        public bool Show(string id, float? hold = null)
        {
            var a = id == null ? ability : Resolve(id);
            if (a == null) return false;
            StopPlaying();
            Select(a);
            Play(hold);
            return true;
        }

        public void StopPlaying()
        {
            if (driver != null) App.StopCoroutine(driver);
            driver = null;
            CastCinematic.Abort();
        }

        private void BuildOwners()
        {
            var c = App.Content;
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            owners = new List<Owner>();
            foreach (var team in new[] { Team.Hero, Team.Enemy })
                foreach (var cls in c.Classes.Values.Where(x => x.Team == team).OrderBy(x => x.Name, StringComparer.Ordinal))
                {
                    var ids = cls.Abilities.Concat(cls.DefaultLoadout);
                    // A foe's shared moves show once, under the first foe that has them; a hero shows its whole list.
                    var list = ids.Distinct().Select(Resolve).Where(a => a != null && a.Kind != AbilityKind.Item && (team == Team.Hero || !used.Contains(a.Id))).ToList();
                    if (list.Count == 0) continue;
                    foreach (var a in list) used.Add(a.Id);
                    owners.Add(new Owner { Name = cls.Name, Class = cls, Abilities = list });
                }
            var rest = c.Abilities.Values.Where(a => CastEffectSheet.Castable(a) && !used.Contains(a.Id)).OrderBy(a => a.Name, StringComparer.Ordinal).ToList();
            var fighter = c.TryClass("fighter") ?? owners[0].Class;
            var items = rest.Where(a => a.Kind == AbilityKind.Item).ToList();
            if (items.Count > 0) owners.Add(new Owner { Name = "Items", Class = fighter, Abilities = items });
            var others = rest.Where(a => a.Kind != AbilityKind.Item).ToList();
            if (others.Count > 0) owners.Add(new Owner { Name = "Everything else", Class = fighter, Abilities = others });
        }

        private void Select(AbilityDef a)
        {
            ability = a;
            if (owner == null || !owner.Abilities.Contains(a)) owner = owners.FirstOrDefault(o => o.Abilities.Contains(a)) ?? owners[0];
            picking = false;
            var e = App.Content.CastEffects.Find(a.Id);
            title.text = owner.Name + ": " + a.Name;
            facts.text = $"{a.Kind}, {(a.BaseHeal > 0 ? "healing" : a.DamageType.ToString())}, {a.Shape}" + (e == null ? ", no effect recipe yet" : $", {e.Seconds:0.0} s") + $"  ({a.Id})";
            brief.text = e?.Brief ?? a.Description ?? "";
            BuildBoard();
            Choices();
            Labels();
        }

        private void Step(int by)
        {
            int o = owners.IndexOf(owner), i = owner.Abilities.IndexOf(ability) + by;
            if (i < 0 || i >= owner.Abilities.Count)
            {
                owner = owners[(o + by + owners.Count) % owners.Count];
                i = by > 0 ? 0 : owner.Abilities.Count - 1;
            }
            StopPlaying();
            Select(owner.Abilities[i]);
            Play();
        }

        private void Labels()
        {
            loopButton.text = loop ? "Loop: on" : "Loop: off";
            speedButton.text = "Speed: " + (speed == 0 ? "full" : speed == 1 ? "half" : "quarter");
        }

        private void Choices()
        {
            choices.Clear();
            if (picking)
            {
                foreach (var o in owners)
                {
                    var pick = o;
                    Ui.MenuRow(o.Name, o.Abilities.Count.ToString(), () => { StopPlaying(); owner = pick; Select(pick.Abilities[0]); Play(); }, choices).name = "effect-owner-" + (o.Class?.Id ?? o.Name);
                }
                return;
            }
            foreach (var a in owner.Abilities)
            {
                var pick = a;
                Ui.MenuRow(a.Name, a == ability ? "showing" : "", () => { StopPlaying(); Select(pick); Play(); }, choices, Art.AbilityIcon(a)).name = "effect-ability-" + a.Id;
            }
        }

        // ── The board ──

        private void BuildBoard()
        {
            frame.Clear();
            units.Clear();
            stage = new VisualElement { name = "effect-stage", pickingMode = PickingMode.Ignore };
            stage.style.position = Position.Absolute;
            stage.style.width = BoardView.Tile * BattleConfig.Cols;
            stage.style.height = BoardView.Tile * SceneRows;
            stage.style.transformOrigin = new TransformOrigin(0, 0);
            frame.Add(stage);
            board = new BoardView(stage);
            board.Root.pickingMode = PickingMode.Ignore;
            int mid = BattleConfig.Cols / 2;
            // Heroes stand below and foes above, whoever casts.
            bool foeCasts = owner.Class.Team == Team.Enemy;
            int near = ability.AdjacentOnly ? 1 : 3, casterY = foeCasts ? 1 : 4, otherY = foeCasts ? casterY + near : casterY - near;
            var friend = foeCasts ? "wolf00" : "cleric";
            Spawn(1, owner.Class.Id, owner.Class.Team, new Coord(mid, casterY));
            Spawn(2, friend, owner.Class.Team, new Coord(mid - 1, casterY - 1));
            Spawn(3, foeCasts ? "wolf00" : "knight", owner.Class.Team, new Coord(mid + 1, casterY));
            var other = foeCasts ? Team.Hero : Team.Enemy;
            Spawn(4, foeCasts ? "fighter" : "frog00", other, new Coord(mid, otherY));
            Spawn(5, foeCasts ? "cleric" : "wolf00", other, new Coord(mid - 1, otherY));
            Spawn(6, foeCasts ? "knight" : "frog00", other, new Coord(mid + 1, otherY));
            Fit();
        }

        private void Fit()
        {
            float w = frame.resolvedStyle.width;
            if (stage == null || float.IsNaN(w) || w <= 0f) return;
            float h = w * SceneRows / BattleConfig.Cols;
            if (Mathf.Abs(frame.resolvedStyle.height - h) > 0.5f) frame.style.height = h;
            stage.style.scale = new Scale(Vector2.one * (w / (BoardView.Tile * BattleConfig.Cols)));
        }

        private void Spawn(int id, string classId, Team team, Coord at)
        {
            var c = App.Content;
            var def = c.TryClass(classId) ?? c.Classes.Values.First(x => x.Team == team);
            var u = new Unit { Id = id, Def = def, Team = team, Level = 1, Pos = at, OnBoard = true, MaxHp = 100, Hp = 100 };
            if (team == Team.Enemy) u.Facing = new Coord(0, 1);
            units[id] = u;
            board.Add(u);
        }

        /// <summary>The units this ability would touch here: itself, its friends, one foe, or several.</summary>
        private List<int> Targets()
        {
            var a = ability;
            if (a.Shape == TargetShape.Self) return new List<int> { 1 };
            if (a.Filter == TargetFilter.EmptyOnly) return new List<int>();
            bool friends = a.Shape == TargetShape.AllAllies || a.Filter == TargetFilter.AllyOnly || a.Shape != TargetShape.AllEnemies && a.Filter == TargetFilter.Any && a.BaseDamage <= 0;
            bool one = a.Shape == TargetShape.SingleActor || a.Shape == TargetShape.SingleTile;
            int n = one ? a.Mode == TargetMode.PickMulti ? Mathf.Clamp(a.MaxPicks, 2, 3) : 1 : 3;
            return (friends ? one ? new[] { 2, 3, 1 } : new[] { 1, 2, 3 } : new[] { 4, 5, 6 }).Take(n).ToList();
        }

        private void Play() => Play(null);

        private void Play(float? hold)
        {
            if (driver != null) return; // a tap while one plays is the cinematic's own skip
            driver = App.StartCoroutine(Drive(hold));
        }

        private IEnumerator Drive(float? hold)
        {
            do
            {
                var a = ability;
                var ids = Targets();
                var c = a.BaseHeal > 0 ? Palette.Good : Palette.Element(a.DamageType);
                var figs = CastCinematic.Figures(board, units[1], ids.Select(i => units[i]), c);
                foreach (var f in figs)
                {
                    if (!ids.Contains(f.UnitId)) continue;
                    if (a.BaseHeal > 0) { f.Number = "+" + a.BaseHeal; f.NumberColor = Palette.Good; }
                    else if (a.BaseDamage > 0) { f.Number = "-" + a.BaseDamage; f.NumberColor = Palette.Bad; }
                }
                if (ids.Count == 0) figs.Add(CastCinematic.GroundAt(new Coord(BattleConfig.Cols / 2, owner.Class.Team == Team.Enemy ? 3 : 2), c));
                var shape = a.Kind == AbilityKind.Item ? CastShape.Item : ids.Count == 0 || ids.Count > 1 ? CastShape.Area
                    : ids[0] == 1 ? CastShape.Self : units[ids[0]].Team == units[1].Team ? CastShape.Ally : CastShape.Enemy;
                var e = App.Content.CastEffects.Find(a.Id);
                App.Audio.Sfx(CastSounds.Start(a), 0.9f);
                // A still or a film must come out the same every time, so only the owner's own replays vary the camera.
                yield return CastCinematic.Play(board, figs, App.Settings.ReduceMotion, shape, hold != null || ScenarioMode.Active ? 0 : plays++, effect: e,
                    onImpact: () => App.Audio.Sfx(CastSounds.Impact(a)), holdAt: hold);
                if (loop) yield return Tween.Wait(LoopGap);
            }
            while (loop && hold == null);
            driver = null;
        }
    }
}
#endif
