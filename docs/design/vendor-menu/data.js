/* Vendor menu design page data (GG-T2221). Every number is design px from docs/DESIGN_SYSTEM.md and
   docs/devices/DEVICES.md; every vendor row comes from today's App/Screens/Camp screens. Captions are UI copy
   (COPY_STYLE voice); greeting lines are slots for Prose barks, not story text. */
window.VENDOR_DATA = {
  // DESIGN_SYSTEM §2.3 and §5: gutter, gap, window padding, header, the 24-px gap between targets.
  kit: { stageW: 1170, boxH: 2532, gutter: 24, gap: 16, padY: 24, padX: 24, header: 150, rowGap: 24, maxRows: 5, thumbZone: 0.45 },

  // §9 buckets (GG-T2192). safeTop/safeBottom are the representative shape's insets inside the 1170 x 2532 box;
  // in B and C the frame pad absorbs the insets, so the box itself is safe edge to edge.
  buckets: [
    { id: "A", name: "A: Phone, ~19.5:9", shape: "iphone-island-393 (reference)", deviceW: 1170, deviceH: 2536, padX: 0, padY: 0, safeTop: 176, safeBottom: 101, target: 136,
      note: "12 of 15 shapes. The box is the screen; nothing is framed." },
    { id: "B", name: "B: Extra-tall, ~22:9", shape: "galaxy-fold-cover (Fold6)", deviceW: 1170, deviceH: 2872, padX: 0, padY: 170, safeTop: 0, safeBottom: 0, target: 180,
      note: "Flip6 main, Fold6 cover. Same box, framed top and bottom; the camp backdrop bleeds into the pad, the portrait and menu stay in the box. Rows grow to 180 here (TapTarget)." },
    { id: "C", name: "C: Tablet / wide", shape: "ipad", deviceW: 1760, deviceH: 2532, padX: 295, padY: 0, safeTop: 0, safeBottom: 0, target: 132,
      note: "Out of target today. Same box, framed left and right; the backdrop fills the sides." }
  ],

  // The narrowest-zone check behind the five-row cap: available = box - safe bottom - gutter - thumb-zone top.
  capCheck: [
    { shape: "iphone-island-393", target: 136, safeBottom: 101, zoneTop: 1418, boxH: 2536 },
    { shape: "galaxy-fhd (S23-S25 base)", target: 164, safeBottom: 78, zoneTop: 1398, boxH: 2535 },
    { shape: "galaxy-fold-cover, Fold6 (bucket B)", target: 180, safeBottom: 0, zoneTop: 1393, boxH: 2532 },
    { shape: "galaxy-fold-cover, Fold5 (bucket B)", target: 192, safeBottom: 0, zoneTop: 1393, boxH: 2532 }
  ],

  // Row kinds: icon id is ICONS.md's (existing) or a candidate for GG-T2222 to add.
  rowKinds: {
    buy:     { label: "Buy",     icon: "shop",      src: "delapouite/shop", palette: "gold", existing: true },
    sell:    { label: "Sell",    icon: "sell",      src: "lorc/two-coins (candidate)", palette: "gold", existing: false },
    talk:    { label: "Talk",    icon: "talk",      src: "lorc/conversation", palette: "manapunk", existing: true },
    exit:    { label: "Exit",    icon: "exit",      src: "delapouite/exit-door (Quit's art, manapunk not wine)", palette: "manapunk", existing: false }
  },

  // Cast in the owner's order so far (Merchant first, then Blacksmith; the rest follow GG-T2208's order).
  vendors: [
    { id: "merchant", title: "Merchant", npc: "CampNpcs.Merchant", screen: "ShopScreen", tint: "#c9a24a", focus: 0.2,
      today: "Tabs: Buy, Sell, Bargain (with category tabs under Buy).",
      rows: [
        { kind: "buy",  caption: "Potions, flasks and ingredients. Today's bargain sits at the top." },
        { kind: "sell", caption: "Sell anything in your pack for gold." },
        { kind: "talk", caption: "Ask the Merchant about the road." },
        { kind: "exit", caption: "Back to camp." }
      ],
      decision: "Bargain stops being a tab and becomes the first section of Buy, so the Merchant's menu is exactly Buy / Sell / Talk / Exit." },
    { id: "blacksmith", title: "Blacksmith", npc: "CampNpcs.Blacksmith", screen: "BlacksmithScreen", tint: "#9aa4b0", focus: 0.2,
      subtitle: "Forge Lv 2 · 3/5",
      today: "Tabs: Forge, Upgrade, Salvage, Repair. No Buy list.",
      rows: [
        { kind: "buy",  caption: "Weapons and armor off the rack.", flag: "new" },
        { kind: "service", label: "Forge", icon: "blacksmith", src: "lorc/anvil-impact", caption: "Forge new gear or upgrade what you have. (Forge, Upgrade tabs)" },
        { kind: "service", label: "Repair", icon: "repair", src: "lorc/hammer-nails (candidate)", caption: "Mend worn gear, or salvage it for parts. (Repair, Salvage tabs)" },
        { kind: "talk", caption: "Ask the Blacksmith about the forge." },
        { kind: "exit", caption: "Back to camp." }
      ],
      decision: "Four tabs become two service rows: Forge (Forge, Upgrade) and Repair (Repair, Salvage). Buy is new (owner: 'buy, forge and repair weapons'); until GG-T2224 gives the Blacksmith stock, the Buy row is absent, not dimmed." },
    { id: "alchemist", title: "Alchemist", npc: "CampNpcs.Alchemist", screen: "AlchemistScreen", tint: "#7fbf6a", focus: 0.2,
      subtitle: "Lab Lv 1 · 2/4",
      today: "One recipe list with a detail pane. No trade.",
      rows: [
        { kind: "service", label: "Brew", icon: "alchemist", src: "lorc/round-bottom-flask", caption: "Brew potions from your ingredients." },
        { kind: "talk", caption: "Ask the Alchemist about the brews." },
        { kind: "exit", caption: "Back to camp." }
      ],
      decision: "No Buy or Sell: the Merchant already sells potions and ingredients. Owner may want a Buy row of ready-made brews." },
    { id: "enchantress", title: "Enchantress", npc: "CampNpcs.Enchantress", screen: "EnchantressScreen", tint: "#b07ad8", focus: 0.2,
      today: "Tabs: Armor, Weapons; enchants open in a sheet.",
      rows: [
        { kind: "service", label: "Enchant", icon: "enchantress", src: "lorc/magic-swirl", caption: "Enchant a worn piece. (Armor, Weapons tabs)" },
        { kind: "talk", caption: "Ask the Enchantress about the Choir.", talkState: "none" },
        { kind: "exit", caption: "Back to camp." }
      ],
      decision: "Armor and Weapons stay as tabs inside Enchant." },
    { id: "aetherist", title: "Manasmith", npc: "CampNpcs.Aetherist", screen: "AetheristScreen", tint: "#7590c8", focus: 0.18,
      portrait: "../../../Assets/Convergence/Resources/Portraits/aetherist-00.png",
      today: "Two panels: Buy Dust with gold, Refine into Mana Shards.",
      rows: [
        { kind: "buy",  caption: "Buy Dust with gold." },
        { kind: "service", label: "Refine", icon: "aetherist", src: "lorc/crystal-bars", caption: "Refine Dust into Mana Shards." },
        { kind: "talk", caption: "Ask the Manasmith about the Somnolith." },
        { kind: "exit", caption: "Back to camp." }
      ],
      decision: "The two panels become Buy and Refine." },
    { id: "innkeeper", title: "Innkeeper", npc: "CampNpcs.Innkeeper", screen: "RespecScreen (TalentScreens.cs)", tint: "#c98a5a", focus: 0.2,
      today: "Respec list only (title 'Inn — Respec').",
      rows: [
        { kind: "service", label: "Respec", icon: "respec", src: "delapouite/anticlockwise-rotation", caption: "Reset a hero's Talents." },
        { kind: "talk", caption: "Ask the Innkeeper for news." },
        { kind: "exit", caption: "Back to camp." }
      ],
      decision: "Is the Innkeeper one of the caravan cast? If yes, Rest could join Respec here; if no, the inn keeps its own screen." }
  ],

  // Questions the owner answers before GG-T2222 builds it.
  flags: [
    { q: "Where do station services sit?", rec: "As the vendor's own rows between Sell and Talk (Forge, Repair, Brew, Enchant, Refine, Respec), never under Buy. Buying and crafting are different jobs with different confirms; one row per job keeps each screen single-purpose.", alt: "Under Buy as extra tabs. Rejected: it hides crafting a level deeper and turns Buy into a tab bar." },
    { q: "At most five rows", rec: "Buy, Sell, one or two services, Talk, Exit, five at most. Five rows fit the thumb zone on every in-target phone even when rows grow to 164 (Galaxy S base) or 180-192 (Fold cover); six do not fit on the Galaxy S base. The Blacksmith's four tabs fold into two rows.", alt: "Six rows and let the top row sit above the thumb line on narrow Galaxies." },
    { q: "Talk with nothing to say", rec: "Keep the row and dim it (disabled state, a tap toasts 'Nothing new to say.'). The menu keeps the same shape every visit. An unseen topic adds a New badge, which replaces today's 'Talk!' label.", alt: "Hide the row when there is no topic." },
    { q: "R9 exception", rec: "The vendor menu shows the keeper's full portrait without a tap. Owner direction GG-T2198 asks for it, so R9 gains a named exception: the cast are story characters and the vendor menu counts as a story scene.", alt: "None: the owner asked for it." },
    { q: "Exit as a word", rec: "Exit is new to COPY_STYLE §4 (Back, Close and Cancel exist). Use Exit only as the vendor menu's last row; the header keeps Back (R2). Both do the same thing.", alt: "Call the row Back to keep one word." },
    { q: "Sell at every vendor?", rec: "Only the Merchant buys back items (Shop.Sellable already takes everything). Other vendors have no Sell row.", alt: "Each vendor buys back its own kind of goods." },
    { q: "Blacksmith and Alchemist stock", rec: "Blacksmith Buy is new stock for GG-T2224; Alchemist has no Buy. Both are content decisions, not layout ones.", alt: "Give the Alchemist a Buy row of ready-made brews." }
  ]
};
