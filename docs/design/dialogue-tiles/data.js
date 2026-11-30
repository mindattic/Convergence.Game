/* Tile dialogue design page data (GG-T2229). Every number is design px from docs/DESIGN_SYSTEM.md (§2, §3.2, §5,
   §9) and App/Screens/DialogueScreen.cs; the buckets match docs/design/vendor-menu. Spoken lines are slots for
   Prose texts (agents author no story words, BIBLE §27.2), shown at a realistic length so the layout reads true. */
window.TILE_DATA = {
  // DESIGN_SYSTEM §2.3, §3.2: gutter, window padding, the tile (Ui.ThumbMaxSize, the largest baked-thumb draw),
  // the gap beside it, the line's minimum height (DialogueScreen dlg-text), the name plate (Size.Plate) and its lift.
  kit: { stageW: 1170, boxH: 2532, gutter: 24, padY: 21, padX: 24, tile: 200, tileGap: 24, lineMin: 230, plate: 92,
         plateLift: 64, plateInset: 32, boxBottom: 48, choiceH: 136, choiceGap: 24, header: 150, thumbZone: 0.45 },

  buckets: [
    { id: "A", name: "A: Phone, ~19.5:9", shape: "iphone-island-393 (reference)", deviceW: 1170, deviceH: 2536, padX: 0, padY: 0, safeTop: 176, safeBottom: 101, target: 136,
      note: "12 of 15 shapes. The box is the screen. Text column 844 px beside the tile." },
    { id: "B", name: "B: Extra-tall, ~22:9", shape: "galaxy-fold-cover (Fold6)", deviceW: 1170, deviceH: 2872, padX: 0, padY: 170, safeTop: 0, safeBottom: 0, target: 180,
      note: "Same box, framed top and bottom; the backdrop bleeds into the pad. Choice buttons grow with TapTarget (180 here); the tile does not." },
    { id: "C", name: "C: Tablet / wide", shape: "ipad", deviceW: 1760, deviceH: 2532, padX: 295, padY: 0, safeTop: 0, safeBottom: 0, target: 132,
      note: "Out of target today. Same box, framed left and right. Nothing in the box changes." }
  ],

  // Speakers. art: a baked thumb under Resources/Thumbs (null = none yet). emblem: a caravan keeper with no art yet
  // shows its station emblem in the tile (as §3.1 does for the full portrait); anyone else with no art has no tile.
  speakers: {
    commander:  { name: "Commander", commander: true },
    aetherist:  { name: "Manasmith", art: "../../../Assets/Convergence/Resources/Thumbs/aetherist-00.png", tint: "#7590c8" },
    blacksmith: { name: "Blacksmith", emblem: "B", tint: "#9aa4b0" },
    cleric:     { name: "Cleric", art: "../../../Assets/Convergence/Resources/Thumbs/cleric-female-00.png", tint: "#e8d28a" },
    knight:     { name: "Knight", art: "../../../Assets/Convergence/Resources/Thumbs/knight-female-00.png", tint: "#78abff" },
    stranger:   { name: "Stranger", tint: "#a4a3bc" }
  },

  // Scenes. side: 0 left, 1 right (§3.2: in a Commander talk the Commander is right, everyone else left).
  // A step with choices is the Commander answering; its labels are Prose slots too.
  scenes: [
    { id: "vendor", title: "Vendor Talk: Manasmith", from: "Vendor menu, Talk row (§3.1)",
      sides: { aetherist: 0, commander: 1 },
      steps: [
        { who: "aetherist", text: "Prose dialogue line, node 1: the Manasmith opens the topic. Up to three lines of text type out here at 70 characters a second." },
        { who: "aetherist", text: "Node 2, same speaker: the tile stays put and nothing moves. Only the text is replaced." },
        { who: "commander", text: "Node 3 is the Commander's: no tile ever (GG-T2189). The Manasmith's tile stays, dimmed: the one you are talking to." },
        { who: "aetherist", text: "Node 4: the Manasmith's tile lights again, with no slide, because it never left." },
        { who: "commander", choices: ["Choice 1 (Prose label)", "Choice 2 (Prose label)", "Choice 3, the way out"] }
      ] },
    { id: "party", title: "Party chat: two heroes", from: "Camp Talk, a hero topic",
      sides: { cleric: 0, knight: 1 },
      steps: [
        { who: "cleric", text: "Node 1: the Cleric speaks from the left. Her tile sits at the box's left edge, the line beside it." },
        { who: "knight", text: "Node 2: the Knight answers. The Cleric's tile slides out to the left as the Knight's slides in from the right." },
        { who: "cleric", text: "Node 3: back to the left. The plates trade lit and dim exactly as today (GG-T225)." }
      ] },
    { id: "noart", title: "No art yet", from: "A keeper before GG-T2232, then a nameless speaker",
      sides: { blacksmith: 0, commander: 1, stranger: 0 },
      steps: [
        { who: "blacksmith", text: "A caravan keeper with no portrait yet shows its station emblem in the tile, never an empty frame (same rule as §3.1)." },
        { who: "commander", text: "The Commander answers: the emblem tile dims like a face would." },
        { who: "stranger", text: "A speaker who is not a class and not a keeper has no tile: the line runs the whole width of the box, plate only." }
      ] }
  ],

  flags: [
    { q: "Commander on the right", rec: "In a conversation with the Commander, the Commander's plate is on the right and the other speaker's tile on the left, so the face reads first and your words sit where a phone puts a reply. This flips GG-T1576's Commander-left rule.", alt: "Keep the Commander left; the advisor's tile then sits at the box's right edge." },
    { q: "One tile, not two", rec: "Only one tile is in the box at a time: the talker's, or on a Commander line the listener's, dimmed. Two tiles leave 620 px for the text on a phone; one leaves 844.", alt: "Both speakers' tiles, the listener dimmed: 620 px of text column, more wrapping." },
    { q: "200 px, the baked thumb", rec: "The tile is 200 px (Ui.ThumbMaxSize), the largest size that draws the baked 320-px thumbnail, so R9 holds with no exception and no full portrait loads for a conversation. 200 px is 67 pt on the reference phone.", alt: "A 300-px tile (Size.Card) drawn from the live-framed portrait: bigger face, a 1024 texture per speaker again." },
    { q: "Tap the tile for the full art", rec: "A tap on the tile opens ArtPreview (R9: full art on tap); a tap anywhere else in the box finishes or advances the line, as today.", alt: "The tile is not tappable; the whole box advances." },
    { q: "BIBLE §27.1", rec: "This supersedes GG-T225's whole-figure rule. The §27.1 Amended marker and the §12.1.1 list move ('the dialogue stage' from full portrait to thumbnail) land with GG-T2230, after GG-T2202's BIBLE edit.", alt: "None." }
  ]
};
