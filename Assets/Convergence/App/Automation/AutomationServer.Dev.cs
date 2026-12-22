#if CONVERGENCE_DEV || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App.Automation
{
    /// <summary>Test-only cheat routes: scenarios, gear, items, levels, stages, bonds, and in-battle dev and demo hooks.</summary>
    public sealed partial class AutomationServer
    {
        private object DevRoutes(string path, System.Collections.Specialized.NameValueCollection q, Action<object> reply, GameApp app)
        {
            switch (path)
            {
                case "scenario":
                {
                    // GG-T1801: drop straight into a "show me X" moment on a generated mid-game save (slot -1, never
                    // written). preset=first-boss (tools/scenarios/<name>.json, a path, or a bare target) or spec=<JSON>.
                    try
                    {
                        var def = q["spec"] != null ? Dev.ScenarioDef.Parse(q["spec"]) : Dev.ScenarioLander.Load(q["preset"] ?? q["target"]);
                        var r = Dev.ScenarioLander.Land(def);
                        return r.Summary(app.Content);
                    }
                    catch (Exception e) when (e is ArgumentException || e is JsonException || e is IOException)
                    {
                        return new { error = e.Message };
                    }
                }
                case "devequipall":
                {
                    // Test-only (GG-T39): a fresh save starts every hero bare-handed (weapons are bought
                    // at the Blacksmith), so harness checks of weapon-durability UI need something equipped
                    // first. Mirrors Convergence.Meta.Equipment.Equip (grants + equips) across the whole roster.
                    if (app.Save == null) return new { error = "no save" };
                    // Equips into the item's own slot, so armor set pieces (GG-T182) work too; wear=0.5: battle-worn to that
                    // fraction of max (GG-T175's Blacksmith onboarding check).
                    int equipped = Dev.DevCheats.EquipAll(app.Content, app.Save, q["item"] ?? "eq_gloves_leather", q["wear"] != null ? F(q["wear"]) : (float?)null);
                    return new { ok = equipped > 0, equipped };
                }
                case "devwear":
                {
                    // Test-only (GG-T544): wears one hero's equipped piece to a fraction of its ceiling (slot=Gloves by
                    // default, or another gear slot), so the Repair tab can show pieces above and below the repair threshold.
                    if (app.Save == null) return new { error = "no save" };
                    var h = app.Save.Hero(q["hero"]);
                    if (h == null) return new { error = $"no hero '{q["hero"]}'" };
                    var p = Repair.Pieces(app.Content, app.Save).FirstOrDefault(x => x.Hero == h && x.Slot.ToString() == (q["slot"] ?? "Gloves"));
                    if (p == null) return new { error = "nothing that wears in that slot" };
                    int d = Math.Max(1, (int)(p.Max * F(q["wear"], 0.5f)));
                    h.Armor[p.Slot].Durability = d;
                    return new { ok = true, durability = d, p.Max };
                }
                case "devgive":
                {
                    // Test-only: grants bag items for harness checks that need a specific reagent/material
                    // without grinding a rare drop (e.g. GG-T45 potency-brew UI).
                    if (app.Save == null) return new { error = "no save" };
                    var itemId = q["item"];
                    if (itemId == null) return new { error = "missing item" };
                    return new { ok = true, count = Dev.DevCheats.GiveItem(app.Save, itemId, I(q, "count", 1)) };
                }
                case "devrested":
                {
                    // Test-only (GG-T232): sets the party's Rested points; `limit=1` turns the pool on for this run.
                    if (app.Save == null) return new { error = "no save" };
                    if (q["limit"] != null) Features.Stamina = !(RestedPool.Unlimited = F(q["limit"]) == 0);
                    if (q["points"] != null) app.Save.Rested.Points = Math.Max(0, Math.Min(RestedPool.Max, I(q, "points")));
                    app.Save.Rested.RegenUtc = DateTime.UtcNow;
                    return new { ok = true, points = app.Save.Rested.Points, unlimited = RestedPool.Unlimited };
                }
                case "devxp":
                {
                    // Test-only (GG-T241): sets a roster hero's experience to the start of `level` (LevelReached beats).
                    if (app.Save == null) return new { error = "no save" };
                    // hero=all levels the whole roster.
                    var heroes = q["hero"] == "all" ? app.Save.Roster.ToList()
                        : new[] { q["hero"] != null ? app.Save.Hero(q["hero"]) : app.Save.Roster.FirstOrDefault() }.Where(x => x != null).ToList();
                    if (heroes.Count == 0) return new { error = "no such hero" };
                    Dev.DevCheats.SetLevel(heroes, I(q, "level", 10));
                    app.Persist();
                    return new { ok = true, levels = heroes.ToDictionary(h => h.ClassId, Progression.Level) };
                }
                case "devstage":
                {
                    // Test-only (GG-T241): jump the campaign to `stage` — every earlier stage cleared, at camp (GG-T1786:
                    // travel has no per-region run to fast-forward) — so a biome finale or the ending stage can be launched directly.
                    if (app.Save == null) return new { error = "no save" };
                    if (Dev.DevCheats.JumpToStage(app.Content, app.Save, q["stage"]) == null) return new { error = "unknown stage" };
                    app.Persist();
                    return new { ok = true, cleared = app.Save.HighestClearedStage };
                }
                case "devbond":
                {
                    // Test-only (GG-T1300): moves a hero's Trust (hero=cleric) or a pair's cohesion (hero=cleric&other=monk, or
                    // pair=cleric,monk) by amount=N, or to the floor of tier=N, through the same clamps play uses.
                    if (app.Save == null) return new { error = "no save" };
                    string a = q["hero"], b = q["other"];
                    if (q["pair"] != null) { var p = q["pair"].Split(','); a = p[0].Trim(); b = p.Length > 1 ? p[1].Trim() : null; }
                    bool pair = b != null;
                    if (pair ? Bonds.PairKey(a, b) == null || !Bonds.HasCohesion(app.Save, a) || !Bonds.HasCohesion(app.Save, b) : !Bonds.HasTrust(app.Save, a))
                        return new { error = "no bond for that hero or pair" };
                    int now = pair ? Bonds.Cohesion(app.Save, a, b) : Bonds.Trust(app.Save, a);
                    int delta = q["tier"] != null ? Bonds.Floor(I(q, "tier")) - now : I(q, "amount");
                    int value = pair ? Bonds.AddCohesion(app.Save, a, b, delta) : Bonds.AddTrust(app.Save, a, delta);
                    app.Persist();
                    return new { ok = true, value, tier = Bonds.Tier(value), talk = DialogueRunner.NewTalkCount(app.Content, app.Save) };
                }
                case "devtalk":
                {
                    // Test-only (GG-T241): a throwaway two-speaker conversation between classes a and b (portrait layout checks).
                    string a = q["a"] ?? "cleric", b = q["b"] ?? "monk";
                    if (app.Content.TryClass(a) == null || app.Content.TryClass(b) == null) return new { error = "unknown class" };
                    var def = new DialogueDef { Id = "dev_talk", Title = "Portrait check" };
                    def.Speakers.Add(new DialogueSpeaker { Id = "a", Class = a });
                    def.Speakers.Add(new DialogueSpeaker { Id = "b", Class = b });
                    def.Nodes.Add(new DialogueNode { Id = "n1", Speaker = "a", Text = "Hold still a moment. I want to see how we stand side by side.", Next = "n2" });
                    def.Nodes.Add(new DialogueNode { Id = "n2", Speaker = "b", Text = "Side by side, then. Same box, same light, whoever's speaking.", Next = "n3" });
                    def.Nodes.Add(new DialogueNode { Id = "n3", Speaker = "a", Text = "Good. Back to the road." });
                    app.Router.Push(new DialogueScreen(def, () => new HubScreen()));
                    return new { ok = true };
                }
                case "devwin":
                    if (InBattle(app, out var dwin)) return new { ok = dwin.DevWin() };
                    return NotInBattle;
                case "devwanderer":
                case "devcaptive": // the GG-T241 name, kept for old harness scripts
                    // GG-T342: the next player-launched battle holds this wanderer (skips the 25% roll).
                    BattleScreen.DevNextWanderer = q["class"] ?? Wanderers.Pool(app.Content, app.Save).FirstOrDefault();
                    return new { ok = BattleScreen.DevNextWanderer != null, wanderer = BattleScreen.DevNextWanderer };
                case "devbreeds":
                    // Test-only (GG-T1798): the breed gallery, every masked class in every breed through the real recolour bake.
                    app.Router.Push(new BreedGalleryScreen());
                    return new { ok = true };
                case "givemana":
                    if (InBattle(app, out var gm)) { gm.DevGiveAbilityCurrency(I(q, "n", 6)); return new { ok = true, abilityCurrency = AbilityCurrencyDump(gm.State) }; }
                    return NotInBattle;
                case "devcast":
                    if (InBattle(app, out var dcs)) { int caster = dcs.DevQueueCast(I(q, "target"), q["ability"], I(q, "ticks", 30)); return new { ok = caster >= 0, caster }; }
                    return NotInBattle;
                case "devpushback":
                    // GG-T1094: kind=push|slow|clear, shift= (bar share, default 0.35), k= freezes the slide there (omit to play it).
                    if (InBattle(app, out var dpb)) return (object)dpb.DevPushback(q["kind"] ?? "push", F(q["shift"], 0.35f), F(q["k"], -1f)) ?? new { error = "no timeline" };
                    return NotInBattle;
                case "devhitfx":
                    // GG-T3131: play a hitfx.json profile (id= a profile id, a weapon type, or all for every profile in turn, GG-T3136)
                    // on the nth foe; hold=0..1 freezes it there for a capture, element= a DamageType for "element" tints, tier= the size scale (default 1).
                    if (InBattle(app, out var dhf))
                        return dhf.DevHitFx(q["id"], I(q, "nth", 0), F(q["hold"], -1f),
                            Enum.TryParse<DamageType>(q["element"], true, out var hel) ? hel : DamageType.Physical, F(q["tier"], 1f))
                            ?? new { error = $"no hit-fx profile or foe for '{q["id"]}'" };
                    return NotInBattle;
                case "effect":
                    // GG-T3716: the Developer Scene (screen "effects") plays one ability's 3D effect. id= the ability; hold=0..1 freezes it
                    // at that share of the effect until op=stop; record=<name> films it from its first frame (frames=, every=, step=).
                    if (app.Router.Current is not Dev.EffectScene fxs) return new { error = "not in the Developer Scene (launch lab:effect)" };
                    if (q["op"] == "stop") { fxs.StopPlaying(); return new { ok = true }; }
                    if (q["op"] == "list") return new { ids = fxs.AllIds };
                    if (!fxs.Show(q["id"], q["hold"] != null ? F(q["hold"]) : (float?)null)) return new { error = $"no castable ability '{q["id"]}'" };
                    if (q["record"] != null)
                    {
                        StartCoroutine(Record(SafeName(q["record"], "effect"), I(q, "frames", 90), Math.Max(1, I(q, "every", 1)), F(q["step"], 1f / 30f), reply));
                        return Pending;
                    }
                    return new { ok = true, id = fxs.Current, seconds = fxs.Seconds };
                case "devprefab":
                    // GG-T269: play one vfx.json effect prefab on the first foe (the prefab contact sheet).
                    if (InBattle(app, out var dpf))
                        return new { ok = dpf.DevPrefab(q["id"], q["keep"] == "1", I(q, "nth", 0)) };
                    return NotInBattle;
                case "devvfx":
                    // GG-T253: play one ability's whole look (cast, flight, impact at its tier, the status) without touching state.
                    if (InBattle(app, out var dvx)) return new { ok = dvx.DevVfx(q["ability"]) };
                    return NotInBattle;
                case "devamp":
                    if (InBattle(app, out var dab)) { var ampAt = At(q); if (!dab.State.FreeForSpawn(ampAt) || !dab.State.ItemFree(ampAt)) return new { error = "tile not free" }; dab.State.Amplifier = ampAt; dab.SyncAll(); dab.Feed(BattleScreen.AmpSpawnedFeed, BattleScreen.AmpFeedColor); return new { ok = true }; }
                    return NotInBattle;
                case "devpickup":
                    // GG-T229: drop a pickup (id=pk_..., default the first) on a free tile, drawn with its fade ring.
                    if (InBattle(app, out var dpk))
                    {
                        var pkAt = At(q);
                        if (!dpk.State.FreeForSpawn(pkAt) || !dpk.State.ItemFree(pkAt)) return new { error = "tile not free" };
                        var pkId = q["id"] ?? dpk.State.Content.Pickups.Keys.First();
                        if (!dpk.State.Content.Pickups.ContainsKey(pkId)) return new { error = "unknown pickup " + pkId };
                        int left = Mathf.Clamp(I(q, "left", BattleConfig.PickupLifetimeActions), 1, BattleConfig.PickupLifetimeActions);
                        dpk.State.Pickups.Add(new Pickup { Id = dpk.State.NextPickupId++, PickupId = pkId, At = pkAt, ActionsLeft = left });
                        dpk.SyncAll();
                        return new { ok = true, id = pkId };
                    }
                    return NotInBattle;
                case "democaster":
                    if (InBattle(app, out var democ)) { democ.DemoCaster(); return new { ok = true }; }
                    return NotInBattle;
                case "democutin":
                    if (InBattle(app, out var dc)) { dc.DemoCutIn(); return new { ok = true }; }
                    return NotInBattle;
                case "demosurprise":
                    if (InBattle(app, out var dsp)) { dsp.DemoSurprise(q["speaker"] ?? "captain", q["line"] ?? "Reinforcements!"); return new { ok = true }; }
                    return NotInBattle;
                case "devhp":
                    if (InBattle(app, out var dh)) return new { ok = dh.DevHp(I(q, "unit"), I(q, "hp", 1)) };
                    return NotInBattle;
                case "devweapon":
                    if (InBattle(app, out var dw)) return new { ok = dw.DevWeaponDurability(I(q, "unit"), I(q, "durability", 1)) };
                    return NotInBattle;
                case "setbar":
                    if (InBattle(app, out var setb)) return new { ok = setb.DevSetBar(I(q, "unit"), I(q, "slot"), q["entry"]) };
                    return NotInBattle;
                case "buff":
                    if (InBattle(app, out var bb)) return new { ok = bb.DevBuff(I(q, "unit"), q["id"]) };
                    return NotInBattle;
                case "devrecover":
                    // GG-T3120: s= sets how long every acted turn rests off the bar (BattleConfig.RecoverBaseSeconds), so the
                    // recovery tray fills past its four slots; no s reads it back. Process-wide until the build quits.
                    if (q["s"] != null) BattleConfig.RecoverBaseSeconds = Mathf.Max(0f, F(q["s"]));
                    return new { ok = true, recoverBaseSeconds = BattleConfig.RecoverBaseSeconds };
            }
            return Unrouted;
        }
    }
}
#endif
