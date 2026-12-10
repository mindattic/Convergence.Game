using System;
using System.Collections.Generic;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>Where a request (<see cref="RequestDef"/>, GG-T2621) stands for a save.</summary>
    public enum RequestState
    {
        /// <summary>The hero has not been met at the entry yet.</summary>
        NotMet,
        /// <summary>Met and asked; the item is not in the bag.</summary>
        Met,
        /// <summary>Met, and the item is in the bag: back at the entry the hero is met again.</summary>
        Held,
        /// <summary>The item was handed over at a full-trust victory and the hero joined.</summary>
        Joined,
    }

    /// <summary>
    /// GG-T2621: the request state machine, over <see cref="SaveData.Requests"/>. NotMet → <see cref="Meet"/> at the entry →
    /// Met → the item drops later (Held, read from the bag) → met again at the same entry → <see cref="HandOver"/> with the
    /// trust gauge full (the wanderer gauge, GG-T2712): the item leaves the bag and the hero joins. While a request is open
    /// (met, not joined) one of its item is held back from crafting (<see cref="Reserved"/>).
    /// </summary>
    public static class Requests
    {
        public static RequestState State(SaveData s, RequestDef r)
        {
            if (s?.Requests == null || r?.Id == null || !s.Requests.TryGetValue(r.Id, out var rs) || rs == null) return RequestState.NotMet;
            if (rs.Joined) return RequestState.Joined;
            return s.Count(r.Item) > 0 ? RequestState.Held : RequestState.Met;
        }

        /// <summary>The request whose hero is met at <paramref name="stageId"/> in this battle, if any: one not met yet (its
        /// hero unowned), or one whose item is now held. Met-without-the-item and joined requests meet no one.</summary>
        public static RequestDef At(ContentDb c, SaveData s, string stageId)
        {
            if (c == null || s == null || stageId == null) return null;
            foreach (var r in c.Requests)
            {
                if (r == null || !string.Equals(r.Entry, stageId, StringComparison.OrdinalIgnoreCase)) continue;
                var st = State(s, r);
                if ((st == RequestState.NotMet && s.Hero(r.Hero) == null) || st == RequestState.Held) return r;
            }
            return null;
        }

        /// <summary>The first meeting: records the request (NotMet → Met), noting its item. Later calls change nothing.</summary>
        public static bool Meet(SaveData s, RequestDef r)
        {
            if (s == null || r?.Id == null) return false;
            s.Requests ??= new Dictionary<string, RequestSave>(StringComparer.OrdinalIgnoreCase);
            if (s.Requests.ContainsKey(r.Id)) return false;
            s.Requests[r.Id] = new RequestSave { Item = r.Item };
            return true;
        }

        /// <summary>Met again at the entry with the item held and the trust gauge full (<paramref name="trust"/> &gt;=
        /// <paramref name="trustNeeded"/>, both above zero): the item leaves the bag and the request is done. The caller joins
        /// the hero to the roster. False (nothing changes) otherwise.</summary>
        public static bool HandOver(SaveData s, RequestDef r, string stageId, int trust, int trustNeeded)
        {
            if (State(s, r) != RequestState.Held) return false;
            if (!string.Equals(r.Entry, stageId, StringComparison.OrdinalIgnoreCase)) return false;
            if (trustNeeded <= 0 || trust < trustNeeded) return false;
            s.AddItem(r.Item, -1);
            s.Requests[r.Id].Joined = true;
            return true;
        }

        /// <summary>How many of <paramref name="itemId"/> open requests hold back from crafting: one per request met and not
        /// yet joined that asks for it.</summary>
        public static int Reserved(SaveData s, string itemId)
        {
            if (s?.Requests == null || itemId == null) return 0;
            int n = 0;
            foreach (var rs in s.Requests.Values)
                if (rs != null && !rs.Joined && string.Equals(rs.Item, itemId, StringComparison.OrdinalIgnoreCase)) n++;
            return n;
        }

        /// <summary>What crafting may spend of <paramref name="itemId"/>: the bag less <see cref="Reserved"/>.</summary>
        public static int Spare(SaveData s, string itemId) => Math.Max(0, s.Count(itemId) - Reserved(s, itemId));
    }
}
