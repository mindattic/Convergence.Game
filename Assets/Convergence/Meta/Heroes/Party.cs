using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    // ─────────────────────────────────────────────────────────────────────────────
    // Party & Summon Circle (§23.4, §25.5, §25.10)
    // ─────────────────────────────────────────────────────────────────────────────

    public static class Party
    {
        public static Result Toggle(ContentDb c, SaveData s, string classId)
        {
            if (s.Hero(classId) == null) return Result.Fail(c.Ui("result/not-in-roster"));
            if (s.Party.Contains(classId))
            {
                if (s.Party.Count <= 1) return Result.Fail(c.Ui("result/someone-has-to-go"));
                s.Party.Remove(classId);
                return Result.Success(c.Ui("result/moved-to-reserve"));
            }
            if (s.Party.Count >= Progression.MaxPartySize) return Result.Fail(c.Ui("result/party-full", ("n", Progression.MaxPartySize)));
            s.Party.Add(classId);
            return Result.Success(c.Ui("result/joined-the-party"));
        }
    }
}
