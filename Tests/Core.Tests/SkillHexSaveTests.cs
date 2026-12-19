using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T3635: a save written while the Skill Hex was in still loads. Its heroes' HexNodes and AbilityReadySeen
    /// are dropped by <see cref="SaveFiles.Settings"/> (unknown members ignored), and every hero stays.</summary>
    public class SkillHexSaveTests
    {
        private static ContentDb Real => TestKit.Real;

        [Test]
        public void A_save_with_hex_fields_loads_and_keeps_every_hero()
        {
            var s = Progression.NewGame(Real, "Hex");
            var root = JObject.Parse(SaveFiles.Serialize(s));
            foreach (JObject h in (JArray)root["Roster"])
            {
                h["HexNodes"] = new JArray("0,0", "1,-1");
                h["AbilityReadySeen"] = "slash";
            }

            var back = SaveSync.Sync(SaveFiles.Deserialize(root.ToString()), Real);

            Assert.That(back.Roster.Select(h => h.ClassId), Is.EqualTo(s.Roster.Select(h => h.ClassId)));
            Assert.That(SaveFiles.Serialize(back), Does.Not.Contain("HexNodes").And.Not.Contain("AbilityReadySeen"));
        }
    }
}
