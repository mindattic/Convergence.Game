using System;
using System.Collections.Generic;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>What a vendor menu row does (docs/DESIGN_SYSTEM.md §3.1): the rows always come in this order.</summary>
    public enum VendorRowKind { Buy, Sell, Service, Talk, Exit }

    /// <summary>The Talk row's state: hidden before the keeper joins, dimmed with nothing to say, or a topic (New when unseen).</summary>
    public enum VendorTalk { Hidden, Nothing, Seen, New }

    /// <summary>One of a vendor's own trades (Forge, Repair, Brew, Enchant, Refine, Respec): its own row between Sell and Talk.</summary>
    public sealed class VendorService
    {
        /// <summary>Stable id the App maps to the station screen and icon ("forge", "repair", "brew").</summary>
        public string Id;
        public string Label;
        /// <summary>What the speech window says while the row is selected (and toasts while it is dimmed).</summary>
        public string Caption;
        /// <summary>False: the trade is not open yet (the Blacksmith's Forge before his workshop); shown dimmed.</summary>
        public bool Enabled = true;
    }

    /// <summary>What one vendor offers: a null caption leaves its row out.</summary>
    public sealed class VendorMenuSpec
    {
        /// <summary>The vendor's role name ("Merchant"), used in the default Talk caption.</summary>
        public string Name;
        /// <summary>The Buy row's caption, or null: the vendor sells nothing.</summary>
        public string BuyCaption;
        /// <summary>The Sell row's caption, or null: the vendor buys nothing back (only the Merchant does).</summary>
        public string SellCaption;
        /// <summary>At most <see cref="VendorMenu.MaxServices"/>; a station with more jobs folds them into tabs inside a row.</summary>
        public List<VendorService> Services = new List<VendorService>();
        /// <summary>The Talk row's caption when there is a topic; null: the App's "Talk to the &lt;Name&gt;."</summary>
        public string TalkCaption;
        /// <summary>The Exit row's caption; null: the App's "Back to camp."</summary>
        public string ExitCaption;
    }

    /// <summary>One menu row: what it reads, what the speech window says while it is selected, and whether it runs.</summary>
    public sealed class VendorRow
    {
        public VendorRowKind Kind;
        /// <summary>"buy", "sell", "talk", "exit", or the service's own id.</summary>
        public string Id;
        /// <summary>A service row's label; the App reads the shared rows' labels by <see cref="Id"/>.</summary>
        public string Label;
        /// <summary>Null on Talk and Exit when the App words it (nothing to say, the default Talk and Exit lines).</summary>
        public string Caption;
        /// <summary>False: shown dimmed, never runs (Talk with nothing to say, a service not open yet).</summary>
        public bool Enabled = true;
        /// <summary>The row carries a New badge (Talk with an unseen topic).</summary>
        public bool New;
    }

    /// <summary>
    /// The shared vendor screen's command menu (GG-T2222, docs/DESIGN_SYSTEM.md §3.1): Buy, Sell, the vendor's services,
    /// Talk and Exit, in that order, a vendor showing only the rows it has, five at most so the menu stays in the thumb
    /// zone on every target phone. Engine-free: the App's VendorPage draws it and maps each row to a screen.
    /// </summary>
    public static class VendorMenu
    {
        public const string Buy = "buy", Sell = "sell", Talk = "talk", Exit = "exit";
        public const int MaxRows = 5, MaxServices = 2;

        /// <summary>The keeper's Talk state and topic (<see cref="DialogueRunner.TalkTopic"/>).</summary>
        public static VendorTalk TalkState(ContentDb c, SaveData s, string npc, out DialogueDef topic)
        {
            topic = null;
            if (string.IsNullOrEmpty(npc) || !CampNpcs.Joined(s, npc)) return VendorTalk.Hidden;
            topic = DialogueRunner.TalkTopic(c, s, ContentLoader.NpcFlagPrefix + npc);
            if (topic == null) return VendorTalk.Nothing;
            return s.SeenDialogues.Contains(topic.Id) ? VendorTalk.Seen : VendorTalk.New;
        }

        public static List<VendorRow> Build(ContentDb c, SaveData s, string npc, VendorMenuSpec spec) =>
            Build(spec, TalkState(c, s, npc, out _));

        public static List<VendorRow> Build(VendorMenuSpec spec, VendorTalk talk)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            var services = spec.Services ?? new List<VendorService>();
            if (services.Count > MaxServices)
                throw new ArgumentException($"{spec.Name}: {services.Count} service rows, at most {MaxServices}; fold the rest into tabs inside a row");
            var rows = new List<VendorRow>();
            if (spec.BuyCaption != null) rows.Add(new VendorRow { Kind = VendorRowKind.Buy, Id = Buy, Caption = spec.BuyCaption });
            if (spec.SellCaption != null) rows.Add(new VendorRow { Kind = VendorRowKind.Sell, Id = Sell, Caption = spec.SellCaption });
            foreach (var sv in services)
                rows.Add(new VendorRow { Kind = VendorRowKind.Service, Id = sv.Id, Label = sv.Label, Caption = sv.Caption ?? "", Enabled = sv.Enabled });
            if (talk != VendorTalk.Hidden)
            {
                bool any = talk != VendorTalk.Nothing;
                rows.Add(new VendorRow
                {
                    Kind = VendorRowKind.Talk, Id = Talk, Enabled = any, New = talk == VendorTalk.New,
                    Caption = any ? spec.TalkCaption : null,
                });
            }
            rows.Add(new VendorRow { Kind = VendorRowKind.Exit, Id = Exit, Caption = spec.ExitCaption });
            if (rows.Count > MaxRows)
                throw new ArgumentException($"{spec.Name}: {rows.Count} rows, at most {MaxRows} fit the thumb zone");
            return rows;
        }
    }
}
