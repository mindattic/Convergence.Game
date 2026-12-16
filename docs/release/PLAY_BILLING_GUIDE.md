# Selling in-app purchases on Google Play: the owner's guide

GG-T3056. This guide is for the owner. It explains, in plain words, how in-app purchases (IAP) work on Google Play: what to set up, what money you actually receive, how card safety works, and what this game still needs before monetization is switched on.

Microtransactions stay in the code but are switched off at launch (GG-T3055). Nothing here has to happen until you decide to turn them on.

Play Console menus get renamed from time to time. If a label below doesn't match what you see, search the Console's help for the same words.

---

## 1. The big picture (read this first)

- **Google takes the payment, not you.** When a player buys Diamonds, Google Play shows its own payment sheet, charges the card (or PayPal, gift card or carrier billing), handles fraud checks, and in many countries collects the sales tax or VAT. Your game never sees, touches or stores a card number. That is the answer to "how do I make card transactions safe": **you don't handle cards at all**, and Google's billing is required for digital goods on Play anyway.
- **What your game receives** is a *purchase token*: a receipt that says "this Google account bought `diamonds_500`". The game checks it, gives the Diamonds, and tells Google the item was delivered.
- **What you receive** is money: Google pays out your earnings minus its service fee, once a month, into the bank account on your payments profile.

```
Player taps "Buy 500 Diamonds"
   → Google Play payment sheet (Google charges the card)
   → the game gets a purchase token
   → the game verifies it, adds 500 Diamonds, confirms delivery to Google
   → about a month later, Google pays you the price minus fee and taxes
```

---

## 2. One-time setup in Play Console

You said your bank account is already connected. Check each item off.

1. **Developer account.** You need the Google Play Console account you publish with: a one-time $25 registration, with identity verified.
2. **Payments profile (merchant account).** Go to *Play Console → Setup → Payments profile*. The payments profile is what turns the account into one that can sell things. It holds:
   - your legal name or business name and address;
   - the **bank account** for payouts. You have this; Google sends a small test deposit to verify it if it hasn't already;
   - **tax information.** In the US this is the W-9 form (or W-8 if you are not a US person). Without it, payouts are held or withheld at a higher rate.
3. **The app's Monetization setup.** Under *Monetize with Play → Products*, the "In-app products" page stays locked until the app has a build that includes Google Play Billing, uploaded to *any* track (internal testing is enough). Our Unity IAP package adds billing, so the first internal-test upload of the full game unlocks it.
4. **License testers.** In *Setup → License testing*, add your own Gmail addresses and any testers. Their purchases go through the real flow, but the card is never charged: a test card appears in the payment sheet. **Always test this way first.**
5. **15% fee tier.** Google charges **15% on your first US$1 million of earnings each year**, and 30% above that. Confirm your account is in the 15% tier in Console; it applies to essentially every indie developer. (Subscriptions are 15% from day one, but this game sells none.)

---

## 3. The products: what you'd sell

Each thing for sale is a *product* in Play Console, with an ID that must exactly match the ID in the game's code. These are already in the game (`Assets/Convergence/Meta/DiamondExchange.cs`, `StoreCatalog.cs`):

| Product ID | What the player gets | List price | Google type |
|---|---|---|---|
| `diamonds_100` | 100 Diamonds | $1.00 | Consumable (can be bought again) |
| `diamonds_500` | 500 Diamonds | $5.00 | Consumable |
| `diamonds_1000` | 1,000 Diamonds | $10.00 | Consumable |
| `diamonds_2500` | 2,500 Diamonds | $25.00 | Consumable |
| `starter_pack` | Starter bundle (once per account) | $2.99 | Consumable, limited to 1 in the game |
| `season_pass_s1` | Premium season pass | $4.99 | Non-consumable. **In the code but not sold in 1.0** |
| `cosmetic_*` bundles | Frames, themes, backdrops | $1.99–$2.99 | Non-consumable. **In the code but not sold in 1.0** |

**Prices:** you set the USD price, and Play converts it into local prices for every country (rounded to local conventions, such as ¥160 or €1.09). You can override any country. (The code prices packs at exactly 100 Diamonds per dollar, so $1/$5/$10/$25. Charm prices such as $4.99 would just mean changing `DiamondsPerDollar` or the pack sizes.) Prices shown to players always include tax where tax applies, so your share in high-VAT countries is a bit lower.

**Creating them:**
1. Go to *Monetize with Play → Products → In-app products → Create product*.
2. Enter the ID, a name and description, and the price, then set it **Active**.
3. Do this once for each row of the table you want to sell.

---

## 4. How Diamonds translate to real money

The game's rates (`DiamondExchange`) are fixed at:

- **100 Diamonds = $1.00** (`DiamondsPerDollar`);
- **1 Diamond = 6 gold** (`GoldPerDiamond`). Anything priced in Diamonds can also be paid in gold, so a non-paying player is never locked out.

So:

| | Value |
|---|---|
| 1 Diamond | 1¢ to the player; you keep about **0.85¢** (after the 15% fee, before your income tax) |
| $5.00 pack (500 Diamonds) | you keep about **$4.25** in a no-VAT market; around $3.54 in a 20%-VAT market |
| 600 gold | the same as 100 Diamonds, so **600 gold is "worth" $1** inside the game |

That last line matters for balance. The exchange rate ties the whole gold economy to a dollar value:
- if gold comes too easily, nobody buys Diamonds;
- if it comes too slowly, the free game feels like a paywall.

This is exactly what the Telemetry-driven balance work (GG-T3053) should set: how many gold per hour a normal player earns, and therefore how many minutes of play one dollar of Diamonds is worth. A common, player-respecting target is that **$1 saves about 30–60 minutes of play**, and **nothing is buy-only** (the game already follows the second rule).

---

## 5. Card and purchase safety, and what the game must do

Google secures the payment itself. The game's job is to make sure that:
- only **real** purchases grant Diamonds;
- each purchase grants **once**;
- the player never pays without getting the item.

| Risk | What protects against it | Where the game is today |
|---|---|---|
| Stolen or fake card | Google's fraud checks; it's their payment | Nothing for us to do |
| Fake receipt (a hacked phone pretends it bought something) | **Verify the purchase token.** At minimum on the device, with Google's public key (Unity's `CrossPlatformValidator`); properly on a small server, through the Google Play Developer API | ⚠️ **Not done.** The game trusts the store's callback. A cheater on a rooted phone could give themselves Diamonds. In a single-player game this only costs you a sale, not other players' fairness, but add local validation before launch |
| Double-granting (crash mid-purchase) | Record the transaction ID, grant once, *then* confirm to Google; unconfirmed orders come back on the next launch | ✅ Done. The wallet records each transaction and only confirms after saving |
| Player paid but never got the item | Google **auto-refunds any purchase not acknowledged within 3 days** | ✅ Unity IAP acknowledges on confirm |
| Refunds and chargebacks | Players can self-refund within 48 hours on Play; Google reports refunds of consumables only to a **server** (the Voided Purchases API) | ⚠️ On Android a refunded pack is **not taken back** (no server). Fine for 1.0; add a server later if refund abuse shows up |
| Kids spending | Google's own parental controls and purchase authentication, plus the game's age and spending options | Ticketed (GG-T1436) |

**You never need a payment processor, a PCI audit or card storage.** Those are for apps that take cards themselves, which Play doesn't allow for digital goods.

---

## 6. Google Play policy points that apply to this game

- **Loot-box odds.** Anything random bought with real money, *or with Diamonds bought with real money* (the random summon, the lucky craft), must show its odds **before** purchase. The game already shows them (GG-T503). Some countries restrict paid random items; the game blocks them by storefront country (GG-T1433).
- **The paid full game plus IAP.** Selling Diamonds inside a game that already costs $4.99 is allowed, but reviewers and players notice it. Fall of Somnolith's store page must say "Contains in-app purchases" (Play adds this automatically once products are active). Many premium games keep IAP to cosmetics only. That is your call when you switch it on.
- **Data safety form.** Once purchases are on, the Play Console *Data safety* form must declare "Purchase history: collected". Update it at the same time.
- **Prices are tax-inclusive** where required, and Google handles that.

---

## 7. Turning it on: the checklist

Only when you decide to (today the switch is off, GG-T3055):

1. ☐ The payments profile is complete: bank verified, tax form accepted.
2. ☐ A full-game build with billing is uploaded to internal testing, and the products are created in Play Console with the IDs from §3 and set Active.
3. ☐ Add local receipt validation to the game (the ⚠️ in §5). I can do this; it is one ticket.
4. ☐ Turn the monetization switch on for the full game only (the Prologue demo stays off), then build.
5. ☐ Buy each product as a **license tester** on a real phone. Diamonds arrive, a restart doesn't double them, and a cancelled payment grants nothing.
6. ☐ Update the Data safety form and the store listing text.
7. ☐ Release to a small closed track first, watch the Order management page (*Play Console → Order management*) for a week, then go wide.

**Money flow after launch:**
- *Play Console → Reports → Financial* shows earnings.
- Payouts arrive around the 15th of the following month, once your balance passes the minimum.
- Refunds show in *Order management*, and you can refund a player from there yourself.
