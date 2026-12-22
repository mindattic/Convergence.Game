#if CONVERGENCE_DEV || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Convergence.App.Dev
{
    /// <summary>
    /// GG-T3348: a feel lab room (epic GG-T3335 decision 7; docs/FEEL_LAB.md). The <see cref="LabScreen"/> frame around it
    /// gives every room the same small board built from <see cref="Seed"/>, a Reset button, a tap counter and a
    /// tap-to-response latency readout; the room fills the board (<see cref="Build"/>) and answers taps (<see cref="OnTap"/>),
    /// calling <see cref="LabRoomFrame.Responded"/> the moment it puts its first visible response on screen.
    /// </summary>
    public abstract class LabRoom
    {
        /// <summary>The <c>lab:&lt;id&gt;</c> name.</summary>
        public abstract string Id { get; }
        /// <summary>One line under the header saying what the room is for.</summary>
        public virtual string Purpose => "";
        /// <summary>The board's seed: the same seed is the same board on every Reset and every device.</summary>
        public virtual int Seed => 1;
        public virtual int Cols => 4;
        public virtual int Rows => 4;

        /// <summary>The board was (re)built from the seed: put the room's pieces on it.</summary>
        public virtual void Build(LabRoomFrame frame) { }

        /// <summary>A tile was tapped; the default lights it (<see cref="LabRoomFrame.Flash"/>, which reports the response).</summary>
        public virtual void OnTap(LabRoomFrame frame, Vector2Int tile) => frame.Flash(tile);

        public virtual void Tick(LabRoomFrame frame, float dt) { }

        /// <summary>The room is leaving the screen.</summary>
        public virtual void Close() { }
    }

    /// <summary>GG-T3727: who stands on a lab's board: classes picked from the loaded title by team and place, so no lab names
    /// a title's content (docs/ENGINE.md section 1). Variants of one creature (bat00, bat01) count once.</summary>
    public static class LabCast
    {
        /// <summary>The <paramref name="n"/>th class of <paramref name="team"/> in content order, wrapping round.</summary>
        public static Convergence.Core.Content.ClassDef Of(Convergence.Core.Content.ContentDb c, Convergence.Core.Content.Team team, int n)
        {
            var kinds = c.Classes.Values.Where(x => x.Team == team).GroupBy(x => x.Id.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9')).Select(g => g.First()).ToList();
            return kinds[n % kinds.Count];
        }
    }

    /// <summary>GG-T3348: <c>lab:empty</c>, the bare frame: a seeded board whose tiles flash on a tap, the dial panel and the
    /// readouts. Every other room starts as a copy of this one.</summary>
    public sealed class EmptyLabRoom : LabRoom
    {
        public override string Id => "empty";
        public override string Purpose => "The bare frame: tap a tile, read the counter and the latency, turn the dials.";
    }

    /// <summary>
    /// GG-T3348: the lab rooms, by <c>lab:&lt;room&gt;</c> name. Dev builds and the editor only (this file compiles nowhere
    /// else), and only while <see cref="Allowed"/>: Developer options are on (<see cref="DevOptions.Enabled"/>) or the player
    /// was launched into a scenario (<see cref="ScenarioMode.Active"/>, itself a dev launch flag). Add a room: one line in
    /// <see cref="Rooms"/>.
    /// </summary>
    public static class LabRooms
    {
        public static readonly IReadOnlyDictionary<string, Func<LabRoom>> Rooms =
            new Dictionary<string, Func<LabRoom>>(StringComparer.OrdinalIgnoreCase)
            {
                ["empty"] = () => new EmptyLabRoom(),
                ["hit"] = () => new HitLabRoom(), // GG-T3349
                ["turn"] = () => new TurnLabRoom(), // GG-T3351
                ["cast"] = () => new CastLabRoom(), // GG-T3633
                ["prop"] = () => new PropLabRoom(), // GG-T3690
            };

        public static bool Allowed => DevOptions.Available && (DevOptions.Enabled || ScenarioMode.Active);

        public static bool Has(string id) => id != null && Rooms.ContainsKey(id.Trim());

        public static string Names => string.Join(", ", Rooms.Keys.OrderBy(k => k));

        /// <summary>A fresh room; throws on an unknown name or while <see cref="Allowed"/> is false.</summary>
        public static LabRoom Create(string id)
        {
            if (!Allowed) throw new InvalidOperationException("lab rooms need Developer options on (Settings > Developer) or a -scenario launch");
            if (!Has(id)) throw new ArgumentException($"no lab room '{id}' (one of {Names})");
            return Rooms[id.Trim()]();
        }
    }
}
#endif
