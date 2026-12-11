/* War council design data (GG-T2209): the twin of BIBLE §25.0.1.2. Change both together. */
window.COUNCIL_DATA = {
  stages: [
    { at: "Prologue", label: "The wake" },
    { at: "1", label: "Tithe Moors I" },
    { at: "2", label: "Tithe Moors II" },
    { at: "3", label: "Tithe Moors III" },
    { at: "4", label: "Lantern Road I" },
    { at: "8", label: "Ember Reach II" },
    { at: "10", label: "Arkgrave I" }
  ],
  cast: [
    {
      id: "merchant", name: "Nell Coppergate", role: "Merchant", trade: "Potions and ingredients", tint: "#c9a24a",
      stage: "Prologue", beat: "greenvalley_road_merchant",
      joins: "At the wake. Today her beat plays after The Tithe Moors I; GG-T2210 moves it to the wake.",
      why: "She buys Halcyon scrap from moor scavengers and sells them potions. She staked the Knight, the Barbarian and the Cleric to pry the vault door for a share of what came out, and was holding her gran's dead lantern when it lit in the Commander's hand.",
      link: "The Collector's plate rings like her own scrap. She sold that plating to the Captain's smith, and she knows where he's kept.",
      knows: "Prices, roads, debts, whose names are in the Choir's ledgers.",
      wontSay: "On the first night she meant to sell the Commander to the Collector, and she knows exactly what she'd have got.",
      payoff: "Chapter 6, when every claimant asks her the price.",
      stance: "The tally", stanceLine: "Engines woken, days left, who paid. She only notes that nobody has stopped walking.",
      voice: "Quick and warm, and counts in everything. Calls the Commander \"partner\".",
      line: "Lantern was my gran's. Never once lit. I'd say you owe me for the oil, but there wasn't any."
    },
    {
      id: "blacksmith", name: "Edric Vane", role: "Blacksmith", trade: "Buy, forge, repair weapons", tint: "#9aa4b0",
      stage: "3", beat: "greenvalley_smith",
      joins: "When the Captain falls, The Tithe Moors III.",
      why: "The Captain pressed him into forging for the levy. He made the Collector's plate from the plating Nell sold him.",
      link: "He can't work Halcyon alloy without a flux that only the lantern-shrine splice-cutter makes, which is why his workshop opens with her.",
      knows: "Metal. Halcyon plate doesn't rust, and it mends faster near the Commander. Later: shard-glass is not stone.",
      wontSay: "He left a seam in the Collector's plate on purpose, for anyone who learned to hit it.",
      payoff: "He still can't decide if that makes him brave or a coward.",
      stance: "The wall", stanceLine: "Wake them all and push it back up where Halcyon left it, for another ten thousand years.",
      voice: "Few words, in a hammer's rhythm. Explains by fixing things.",
      line: "Plate's a promise. Mine broke. Give me your sword."
    },
    {
      id: "alchemist", name: "Sen Arakawa", role: "Alchemist", trade: "Brew", tint: "#7fbf6a",
      stage: "4", beat: "desert_alchemist",
      joins: "The Lantern Road I, with a first bottle.",
      why: "She cuts cures at a lantern shrine and supplies Nell's potions. Nell is down to her last bottle, so the caravan comes to restock.",
      link: "Waystone dust spoils before she can use it. Only an Ember Reach refiner can make it keep, and she writes ahead to one.",
      knows: "Mana in bodies: everyone's runs thin from the tithe, and the Commander's is whole.",
      wontSay: "The Commander's light gets brighter as the Somnolith gets closer.",
      payoff: "She has no idea what that means, and neither does anyone else yet.",
      stance: "The beacon", stanceLine: "It comes down whatever anyone does; the engines choose where.",
      voice: "Curious, fond, a little clinical. Writes things down mid-conversation.",
      line: "Everyone's light dims a bit each year. Yours hasn't dimmed at all. Sit still."
    },
    {
      id: "aetherist", name: "Quint Halder", role: "Manasmith", trade: "Mana Dust into Shards", tint: "#7590c8",
      stage: "8", beat: "desert_aetherist",
      joins: "The Ember Reach II.",
      why: "He refined in the Choir's shard mines for twenty years and walked out. Now he sifts dust for whoever pays, and the caravan's waystone dust is cleaner than any he has sifted.",
      link: "For years his best shards have gone into the Arkgrave fog, bought with Halcyon coin. He wants to know who still has it.",
      knows: "The mines' tallies: the Choir sends far more mana up the spire than any Lullaby could need.",
      wontSay: "His own shards are in the Cathedral organ's pipes.",
      payoff: "Chapter 4, when the skim is named.",
      stance: "The tap", stanceLine: "Halcyon built taps and called them Anchors. Push the thing away and every lamp in the world goes out with it.",
      voice: "Dry and suspicious, the one sceptic. Trusts receipts over people.",
      line: "I sifted for the Choir for twenty years. Nobody ever asked where the shards went. I'm asking you."
    },
    {
      id: "enchantress", name: "Isolde Wray", role: "Enchantress", trade: "Runes into armour", tint: "#b07ad8",
      stage: "10", beat: "swamp_enchantress",
      joins: "The Arkgrave I (behind Features.Enchanter).",
      why: "A Fen-dark binder, taught from Halcyon scraps among the grounded Arks.",
      link: "Last of the line. With her the council is complete, and she reads the engines' inscriptions aloud.",
      knows: "Halcyon's script: Ark boarding orders, the engines' plates.",
      wontSay: "She found the Commander's name on an Ark roll, among the commanders who chose to feed the Lullaby.",
      payoff: "Chapter 4. She has kept it to herself since the night they met.",
      stance: "The guest", stanceLine: "In Halcyon's script ward also means a guest in your keeping. What kind of house lights every lamp at once?",
      voice: "Precise. Answers with questions, and translates as she goes.",
      line: "The plate says 'keep'. Or 'keeper'. Halcyon used one word for both. That should worry you more than it does."
    }
  ],
  keeper: {
    id: "innkeeper", name: "Sorrel Ashby", role: "Innkeeper", trade: "Inn and Medic Wagon", tint: "#c98a5a",
    stage: "2", beat: "greenvalley_after_first",
    joins: "The Tithe Moors II, between Nell and Edric.",
    why: "She kept the inn at Tithe, the hamlet the Collector bled dry. With nobody left to serve, she follows Nell's wheel ruts.",
    knows: "Everyone who passes her fire. She pins the bounty board at The Lantern Road III.",
    wontSay: "She paid the tithe for half the hamlet out of her own colour, and she is thinner than she looks. That comes out in chapter 3, when she finds her village's colour in a tank.",
    voice: "Practical and plain. Feeds people before she lets them talk.",
    line: "Eat. Then argue. That's the rule at my table.",
    proposal: "Keep her beat at stage 2, because rest is needed that early, and leave her off the council. She keeps the table the council argues at and never takes a side. The quarrel is over whether to keep a guest, and she is the only one who has ever kept one.",
    alt: "Move her beat after Edric's and give her a seat. Her stance would then be her chapter 3 beat: whoever it saves, someone pays."
  },
  rules: [
    "Talking is optional. The plot moves without a single Talk.",
    "The Commander is never shown. Conversations use the advisor's portrait tile, and the Commander's lines are the player's choices.",
    "Nobody holds the whole truth. Each advisor knows one piece and keeps one thing back.",
    "No text settles the argument over what the engines do."
  ]
};
