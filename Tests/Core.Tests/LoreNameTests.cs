using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T3431: concepts have technical names and tokens; the player reads one friendly lore name each.</summary>
    public class LoreNameTests
    {
        [Test]
        public void Every_term_has_a_friendly_name_in_real_content()
        {
            var db = TestKit.Real;
            foreach (var (token, id) in Lore.Terms)
            {
                Assert.That(db.LoreNames.ContainsKey(token), token);
                Assert.That(db.LoreNames[token], Is.EqualTo(db.Ui(id)), token);
                Assert.That(db.LoreNames[token], Does.Not.Contain("{"), token);
            }
            Assert.That(Lore.Name(db, Lore.AbilityCurrency), Is.EqualTo("Essence"));
            Assert.That(Lore.Name(db, Lore.ForfeitTurnForAbilityCurrency), Is.EqualTo("Focus"));
        }

        [Test]
        public void No_token_is_left_unfilled_on_screen()
        {
            var db = TestKit.Real;
            var tokens = Lore.Terms.Select(t => "{" + t.Token + "}").ToArray();
            IEnumerable<(string where, string text)> All()
            {
                foreach (var a in db.Abilities.Values) { yield return ($"ability {a.Id}", a.Name); yield return ($"ability {a.Id}", a.Description); }
                foreach (var i in db.Items.Values) { yield return ($"item {i.Id}", i.Name); yield return ($"item {i.Id}", i.Description); }
                foreach (var kv in db.UiLines) yield return ($"ui:{kv.Key}", kv.Value);
                foreach (var g in db.GlossaryOrder) yield return ($"glossary {g.Id}", g.Term + " " + g.Text);
            }
            foreach (var (where, text) in All())
                foreach (var t in tokens)
                    Assert.That(text ?? "", Does.Not.Contain(t), where);
        }

        [Test]
        public void The_bar_and_the_guard_action_read_by_their_lore_names()
        {
            var db = TestKit.Real;
            Assert.That(db.TryTerm("Essence")?.Id, Is.EqualTo("mana_bar"), "the bar's glossary term is found by its lore name");
            Assert.That(db.TryTerm("Focus")?.Id, Is.EqualTo("guard"));
            Assert.That(db.Ui("mint/guard"), Is.EqualTo("Focus"));
            Assert.That(db.Abilities.Values.Any(a => (a.Name ?? "").Contains("Momentum")), Is.False, "no ability name says Momentum");
        }

        [Test]
        public void Fill_replaces_tokens_and_escapes_inside_json()
        {
            var names = new Dictionary<string, string> { ["AbilityCurrency"] = "Es\"sence" };
            Assert.That(Lore.Fill("costs 2 {AbilityCurrency}", names), Is.EqualTo("costs 2 Es\"sence"));
            Assert.That(Lore.Fill("\"costs {AbilityCurrency}\"", names, json: true), Is.EqualTo("\"costs Es\\\"sence\""));
            Assert.That(Lore.Fill("no token {n}", names), Is.EqualTo("no token {n}"));
        }
    }
}
