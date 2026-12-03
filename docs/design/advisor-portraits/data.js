/* Advisor portrait data (GG-T2234): the twin of docs/ART_GAPS.md section 1.6. Change both together. */
window.PORTRAIT_DATA = {
  suffix: "full body character concept art, standing three-quarter view, painterly anime style, loose ink linework, soft flat shading, muted palette, isolated on plain off-white background, no text, no frame --ar 1:1 --niji 5",
  thumbs: "../../../Assets/Convergence/Resources/Thumbs/",
  cast: [
    {
      speaker: "merchant", stem: "nell-coppergate", name: "Nell Coppergate", role: "Merchant", tint: "#c9a24a",
      now: "courier-female-00", nowNote: "The Courier hero's art.",
      hook: "Her gran's dead brass lantern, now lit.",
      prompt: "Nell Coppergate, travelling moor merchant woman in her forties, quick warm grin, sleeves rolled, weathered ochre coat with brass buttons and a satchel of corked potion bottles and herb bundles, a strap of pale rustless Halcyon scrap plates etched with faint glyphs over one shoulder, holding up an old dented brass lantern at chest height that glows with pale blue mana light, a pencil-stub tally ledger tucked in her belt, gold accent, facing the viewer, face well lit, nothing raised above her head"
    },
    {
      speaker: "innkeeper", stem: "sorrel-ashby", name: "Sorrel Ashby", role: "Innkeeper (keeper, not council; owner to decide)", tint: "#c98a5a",
      now: "panda-keeper-female-00", nowNote: "The Panda Keeper hero's art.",
      hook: "Paid the hamlet's tithe from her own colour: thinner and paler than she looks.",
      prompt: "Sorrel Ashby, sturdy village innkeeper woman in her fifties, plain kind face, faintly too pale and thin under her clothes as if her own colour had been drained, one grey streak in auburn hair tied back, rust-orange shawl over a flour-dusted apron, holding a steaming bowl of stew and a wooden ladle at chest height, a ring of old inn keys and a small mana lamp glowing pale blue at her hip, warm copper accent, facing the viewer, face well lit, nothing raised above her head"
    },
    {
      speaker: "smith", stem: "edric-vane", name: "Edric Vane", role: "Blacksmith", tint: "#9aa4b0",
      now: "tinkerer-female-00", nowNote: "The Tinkerer hero's art, and a woman.",
      hook: "The Collector's plate he forged with one seam left in it on purpose.",
      prompt: "Edric Vane, broad quiet blacksmith in his fifties, close-cropped grey beard, burn-scarred forearms, scorched leather apron over a soot-grey tunic, an iron levy brand on one wrist, holding a curved piece of pale rustless Halcyon armour plate etched with faint glyphs at chest height, a single hairline seam running through it, forge hammer in his other hand at his side, mana embers glowing pale blue in a hand brazier on his belt, steel grey accent, facing the viewer, face well lit, nothing raised above his head"
    },
    {
      speaker: "alchemist", stem: "sen-arakawa", name: "Sen Arakawa", role: "Alchemist", tint: "#7fbf6a",
      now: "alchemist-female-00", nowNote: "The Alchemist hero's art.",
      hook: "Writes things down mid-conversation, studying your hands.",
      prompt: "Sen Arakawa, curious young shrine alchemist woman in her thirties, keen fond eyes, round spectacles, dark hair pinned up with a pencil, indigo shrine coat with a red sash and paper lantern charms, rows of small vials of glowing green tincture and a jar of pale blue waystone dust on her bandolier, open notebook in one hand and pencil in the other at chest height, mid-note, herb green accent, facing the viewer, face well lit, nothing raised above her head"
    },
    {
      speaker: "aetherist", stem: "quint-halder", name: "Quint Halder", role: "Manasmith", tint: "#7590c8",
      now: "aetherist-00", nowNote: "The only advisor art no hero draws, but a young woman in Choir white and cyan, the order he walked out on.",
      hook: "Twenty years in the Choir's shard mines, walked out; trusts receipts.",
      prompt: "Quint Halder, wiry sceptical ex-miner in his fifties, dry narrow-eyed look, stubble, grey dust-caked work coat with a darker patch where a white and cyan order badge was torn off, jeweller's loupe pushed up on his brow, holding a shallow brass sifting pan of glowing blue mana dust at chest height with a few cut crystal shards in it, a bundle of paper receipts on a spike at his belt, slate blue accent, facing the viewer, face well lit, nothing raised above his head"
    },
    {
      speaker: "enchantress", stem: "isolde-wray", name: "Isolde Wray", role: "Enchantress", tint: "#b07ad8",
      now: "lightweaver-female-00", nowNote: "The Lightweaver hero's art.",
      hook: "Reads Halcyon's script aloud, stops halfway through a word.",
      prompt: "Isolde Wray, precise young marsh rune-binder woman in her late twenties, level questioning gaze, dark blue fen robes patched with scraps of pale Halcyon cloth printed with faint glyphs, old Ark boarding tags strung at her waist, holding a pale rustless Halcyon plate inscribed with glyphs at chest height, one finger on a glyph that glows violet, a rune stylus in her other hand, violet accent, facing the viewer, face well lit, nothing raised above her head"
    }
  ],
  steps: [
    "Owner (GG-T2235): generate each prompt in Midjourney, pick one per advisor, save it as Art/Portraits/<stem>-source.png.",
    "Agent (GG-T2236): cut the background with Convergence.Studio/tools/remove_bg.py and centre the figure on the 1024×1024 transparent canvas as Resources/Portraits/<stem>-00.png (BIBLE §12.1.2).",
    "Agent: bake Resources/Thumbs/<stem>-00.png with python tools/make_thumbs.py (the default head crop, since no class draws these files).",
    "Agent: point the speaker's Portrait in dialogues.json at the stem. Speaker ids never change."
  ]
};
