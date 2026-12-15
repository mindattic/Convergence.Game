using System;
using System.Collections.Generic;

namespace Convergence.Meta
{
    /// <summary>The save's record of real-money purchases (§25.18.1, GG-T469): every store transaction id already granted.</summary>
    public sealed class PurchaseSave
    {
        /// <summary>Store transaction id (Google Play's purchase token, Apple's transaction id) → what it granted.</summary>
        public Dictionary<string, PurchaseRecord> Granted = new Dictionary<string, PurchaseRecord>(StringComparer.Ordinal);
    }

    public sealed class PurchaseRecord
    {
        public string ProductId;
        public int Diamonds;
        /// <summary>GG-T1447: Summon Tickets it granted.</summary>
        public int Tickets;
        /// <summary>GG-T1447: cosmetic ids it newly granted (taken back on a refund).</summary>
        public string[] Cosmetics;
        /// <summary>GG-T1447: it made the account the owner of its non-consumable product.</summary>
        public bool Ownership;
        public DateTime Utc;
        /// <summary>"GooglePlay", "AppleAppStore", … (informational).</summary>
        public string Store;
        /// <summary>The store reported the purchase refunded or revoked.</summary>
        public bool Refunded;
        /// <summary>Diamonds taken back for the refund (never more than the bag held then).</summary>
        public int ClawedBack;
    }

    public enum GrantOutcome
    {
        /// <summary>The Diamonds were added and the transaction recorded.</summary>
        Granted,
        /// <summary>This transaction was granted before: nothing added (the store re-delivered it). Finish it again.</summary>
        AlreadyGranted,
        /// <summary>Not one of <see cref="DiamondStore.Packs"/>. Nothing added.</summary>
        UnknownProduct,
        /// <summary>No wallet or no transaction id. Nothing added; leave the order unfinished so it comes back.</summary>
        Invalid,
    }

    /// <summary>Reads the per-save purchase record (<see cref="PurchaseSave"/>) without loading a save. Every grant, refund
    /// and spending total is booked in the account wallet (<see cref="AccountWallets"/>).</summary>
    public static class PurchaseLedger
    {
        /// <summary>Whether the save file at <paramref name="path"/> records <paramref name="transactionId"/> as granted. Strictly
        /// read-only: parses the JSON without deserializing, migrating or repairing anything, and never writes; a missing or
        /// unreadable file is simply false. Used to spot an order already granted in another slot or profile.</summary>
        public static bool FileHas(string path, string transactionId)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(transactionId)) return false;
            try
            {
                if (!System.IO.File.Exists(path)) return false;
                var root = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(path));
                return root["Purchases"]?["Granted"] is Newtonsoft.Json.Linq.JObject granted && granted[transactionId] != null;
            }
            catch (Exception) { return false; }
        }
    }
}
