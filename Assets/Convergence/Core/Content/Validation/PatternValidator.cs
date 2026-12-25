using System;
using System.Collections.Generic;
using Convergence.Core.Battle;
using Convergence.Core.Rules;

namespace Convergence.Core.Content
{
    /// <summary>The patterns.json checks (GG-T3382, BIBLE §5.5), part of <see cref="ContentLoader.Validate"/>: each pattern's
    /// anchor is one its shape supports, its numbers are in range and set only where they are read, its filter fits, and
    /// every <see cref="AbilityDef.Pattern"/> names a known pattern that aims as the ability's own Shape, Mode and
    /// range do (GG-T3383).</summary>
    internal static class PatternValidator
    {
        internal static void Validate(ContentDb db, List<string> p)
        {
            int maxSize = Math.Max(BattleConfig.Cols, BattleConfig.Rows) - 1;
            int maxRange = BattleConfig.Cols + BattleConfig.Rows - 2;
            foreach (var t in db.Patterns.Values)
            {
                string w = $"pattern {t.Id}";
                if (!Enum.IsDefined(typeof(PatternAnchor), t.Anchor) || !Enum.IsDefined(typeof(PatternShape), t.Shape) || !Enum.IsDefined(typeof(TargetFilter), t.Filter))
                {
                    p.Add($"{w}: unknown Anchor, Shape or Filter");
                    continue;
                }
                if (!TargetPatterns.Supports(t.Shape, t.Anchor)) p.Add($"{w}: shape {t.Shape} can't be anchored on {t.Anchor}");

                if (TargetPatterns.IsSized(t.Shape))
                {
                    if (t.Size < 1 || t.Size > maxSize) p.Add($"{w}: Size {t.Size} outside 1..{maxSize}");
                }
                else if (t.Size != 0) p.Add($"{w}: Size means nothing on a {t.Shape}");

                bool ranged = t.Anchor == PatternAnchor.Tile || t.Anchor == PatternAnchor.Unit;
                if (t.Range < 0 || t.Range > maxRange) p.Add($"{w}: Range {t.Range} outside 0..{maxRange} (0 = anywhere)");
                else if (t.Range > 0 && !ranged) p.Add($"{w}: Range is only for a Tile or Unit anchor");

                if (t.Picks < 1 || t.Picks > TargetPattern.MaxPicks) p.Add($"{w}: Picks {t.Picks} outside 1..{TargetPattern.MaxPicks}");
                else if (t.Picks > 1 && (t.Anchor != PatternAnchor.Unit || t.Shape != PatternShape.Single))
                    p.Add($"{w}: more than one pick needs a Unit anchor and a Single shape");

                if (t.Filter == TargetFilter.EmptyOnly && (t.Anchor == PatternAnchor.None || t.Anchor == PatternAnchor.Caster || t.Anchor == PatternAnchor.Unit))
                    p.Add($"{w}: EmptyOnly needs an anchor that is a picked tile, not {t.Anchor}");
                if (t.Shape == PatternShape.AllEnemies && t.Filter != TargetFilter.EnemyOnly) p.Add($"{w}: AllEnemies needs the EnemyOnly filter");
                if (t.Shape == PatternShape.AllAllies && t.Filter != TargetFilter.AllyOnly) p.Add($"{w}: AllAllies needs the AllyOnly filter");
            }
            foreach (var a in db.Abilities.Values)
            {
                if (a.Pattern == null) continue;
                var named = db.TryPattern(a.Pattern);
                if (named == null) { p.Add($"ability {a.Id}: unknown pattern '{a.Pattern}'"); continue; }
                var own = TargetPatterns.FromFields(a);
                if (!TargetPatterns.SameAim(named, own))
                    p.Add($"ability {a.Id}: pattern '{a.Pattern}' ({TargetPatterns.Describe(named)}) disagrees with its own fields ({TargetPatterns.Describe(own)})");
            }
        }
    }
}
