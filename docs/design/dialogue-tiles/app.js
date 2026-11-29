/* Tile dialogue design page (GG-T2229): plays each scene on the three aspect buckets in design px, with the tile,
   plate and speaker-change motion of DESIGN_SYSTEM §3.2, plus the who-gets-a-tile, motion and owner tables.
   Reads window.TILE_DATA (data.js). */
(function () {
  "use strict";
  var D = window.TILE_DATA, K = D.kit;
  var state = { scene: D.scenes[0].id, step: 0, prev: -1, warm: false, guides: true, calm: false };

  function el(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text != null) e.textContent = text;
    return e;
  }
  function px(e, css) { for (var k in css) e.style[k] = typeof css[k] === "number" ? css[k] + "px" : css[k]; return e; }
  function scene() { return D.scenes.filter(function (s) { return s.id === state.scene; })[0]; }
  function sp(id) { return D.speakers[id]; }
  function hasFace(s) { return !!(s && (s.art || s.emblem)); }

  // §3.2: the talker's tile, lit; on a Commander line the last faced speaker's tile, dimmed; otherwise none.
  function tileAt(sc, i) {
    if (i < 0) return null;
    var who = sc.steps[i].who, s = sp(who);
    if (hasFace(s)) return { who: who, lit: true };
    if (!s.commander) return null;
    for (var j = i - 1; j >= 0; j--) if (hasFace(sp(sc.steps[j].who))) return { who: sc.steps[j].who, lit: false };
    return null;
  }
  // The plate on each side: the latest speaker there up to step i; lit for the talker.
  function platesAt(sc, i) {
    var out = [null, null];
    for (var j = 0; j <= i; j++) { var w = sc.steps[j].who; out[sc.sides[w]] = w; }
    return out;
  }

  function tileEl(who, cls) {
    var s = sp(who), t = el("div", "tile " + (cls || ""));
    if (s.art) {
      var img = el("img"); img.alt = s.name + " thumbnail"; img.src = s.art;
      img.onerror = function () { img.remove(); emblem(t, s); };
      t.appendChild(img);
    } else emblem(t, s);
    return t;
  }
  function emblem(t, s) {
    var e = el("div", "emb"), sq = el("span", null, s.emblem || s.name.charAt(0));
    sq.style.setProperty("--tint", s.tint); e.appendChild(sq); t.appendChild(e);
  }

  function screen(b, sc, scale) {
    var H = K.boxH, step = sc.steps[state.step];
    var dev = px(el("div", "device"), { width: Math.round(b.deviceW * scale), height: Math.round(b.deviceH * scale) });
    var sx = px(el("div", "scaler" + (state.warm ? " warm" : "") + (state.guides ? "" : " hideguides") + (state.calm ? " calm" : "")),
      { width: b.deviceW, height: b.deviceH, transform: "scale(" + scale + ")" });
    var inner = px(el("div", "dev-inner"), { width: b.deviceW, height: b.deviceH });
    inner.appendChild(el("div", "backdrop"));
    var box = px(el("div", "box"), { left: b.padX, top: b.padY, width: K.stageW, height: H });

    box.appendChild(px(el("div", "dtitle g", sc.title), { top: b.safeTop + 48 }));
    box.appendChild(px(el("div", "skip g", "Skip"), { top: b.safeTop + 24 }));

    var win = px(el("div", "win g"), { bottom: b.safeBottom + K.boxBottom });
    win.addEventListener("click", advance);
    var plates = platesAt(sc, state.step), talkSide = sc.sides[step.who];
    plates.forEach(function (who, side) {
      if (!who) return;
      win.appendChild(el("div", "plate " + (side ? "r" : "l") + (side === talkSide ? " lit" : ""), sp(who).name));
    });

    var cur = tileAt(sc, state.step), was = state.prev >= 0 ? tileAt(sc, state.prev) : null;
    var side = cur ? sc.sides[cur.who] : 0, dir = side ? "r" : "l";
    var content = el("div", "content " + (side ? "right" : "left"));
    var moving = state.prev !== state.step;
    if (cur) {
      var cls = cur.lit ? "" : "dim";
      if (moving) {
        if (!was || was.who !== cur.who) cls += " in-" + dir;
        else if (was.lit !== cur.lit) cls += cur.lit ? " to-lit" : " to-dim";
      }
      content.appendChild(tileEl(cur.who, cls));
    }
    if (moving && was && (!cur || was.who !== cur.who)) {
      var wside = sc.sides[was.who] ? "r" : "l";
      var ghost = tileEl(was.who, "ghost out-" + wside + (was.lit ? "" : " dim"));
      ghost.style[wside === "r" ? "right" : "left"] = "0px";
      content.appendChild(ghost);
    }

    var col = el("div", "col");
    var textW = K.stageW - 2 * K.gutter - 6 - 2 * K.padX - (cur ? K.tile + K.tileGap : 0);
    if (step.choices) {
      step.choices.forEach(function (c, i) { col.appendChild(px(el("div", "choice" + (i === 0 ? " primary" : ""), c), { height: b.target })); });
    } else {
      col.appendChild(el("div", "line", step.text));
      col.appendChild(el("div", "next", state.step === sc.steps.length - 1 ? "Done" : "Next"));
    }
    col.appendChild(el("div", "mline", "text column " + textW + " px" + (cur ? " beside a " + K.tile + " tile" : ", no tile")));
    content.appendChild(col);
    win.appendChild(content);
    box.appendChild(win);

    var zoneTop = Math.round(b.safeTop + (H - b.safeTop - b.safeBottom) * (1 - K.thumbZone));
    var zone = px(el("div", "zone"), { top: zoneTop }); zone.appendChild(el("span", null, "thumb zone y " + zoneTop));
    box.appendChild(zone);
    box.appendChild(el("div", "box-edge"));
    inner.appendChild(box);
    sx.appendChild(inner);
    dev.appendChild(sx);
    return dev;
  }

  function advance() {
    var sc = scene();
    state.prev = state.step;
    state.step = (state.step + 1) % sc.steps.length;
    if (state.step === 0) state.prev = -1;
    var st = sc.steps[state.step], t = tileAt(sc, state.step), w = state.prev >= 0 ? tileAt(sc, state.prev) : null;
    var what = !t ? "no tile: the line takes the whole box"
      : !w || w.who !== t.who ? sp(t.who).name + "'s tile slides in from the " + (sc.sides[t.who] ? "right" : "left") + (w ? "; " + sp(w.who).name + "'s leaves" : "")
      : w.lit !== t.lit ? sp(t.who).name + "'s tile " + (t.lit ? "lights" : "dims") + " in place"
      : "same speaker: nothing moves";
    document.getElementById("status").innerHTML = "<b>" + (st.choices ? "choices" : "line " + (state.step + 1)) + "</b> " + sp(st.who).name + ": " + what + ".";
    render();
    state.prev = state.step;
  }

  function controls() {
    var sbox = document.getElementById("scenes");
    D.scenes.forEach(function (s) {
      var b = el("button", "btn", s.title); b.type = "button"; b.dataset.s = s.id; b.title = s.from;
      b.addEventListener("click", function () { state.scene = s.id; state.step = 0; state.prev = -1; document.getElementById("status").textContent = s.from; render(); state.prev = 0; });
      sbox.appendChild(b);
    });
    var obox = document.getElementById("opts");
    [["calm", "Reduce Motion"], ["warm", "§8 warm palette"], ["guides", "Guides"]].forEach(function (o) {
      var b = el("button", "btn", o[1]); b.type = "button"; b.dataset.o = o[0];
      b.addEventListener("click", function () { state[o[0]] = !state[o[0]]; state.prev = state.step; render(); });
      obox.appendChild(b);
    });
  }

  function render() {
    var sc = scene();
    document.querySelectorAll("#scenes .btn").forEach(function (b) { b.classList.toggle("on", b.dataset.s === state.scene); });
    document.querySelectorAll("#opts .btn").forEach(function (b) { b.classList.toggle("on", !!state[b.dataset.o]); });
    var host = document.getElementById("buckets");
    var avail = Math.max(240, host.clientWidth || 900);
    host.replaceChildren();
    D.buckets.forEach(function (b) {
      var wrap = el("div", "bucket");
      wrap.appendChild(el("h3", null, b.name));
      wrap.appendChild(screen(b, sc, Math.min(0.24, (avail - 2) / b.deviceW)));
      wrap.appendChild(el("p", null, b.shape + " · choice " + b.target + " px. " + b.note));
      host.appendChild(wrap);
    });
  }

  function table(id, head, rows) {
    var t = document.getElementById(id);
    t.innerHTML = "<thead><tr>" + head.map(function (h) { return "<th>" + h + "</th>"; }).join("") + "</tr></thead>";
    var tb = el("tbody");
    rows.forEach(function (r) { var tr = el("tr"); r.forEach(function (c) { tr.appendChild(el("td", null, c)); }); tb.appendChild(tr); });
    t.appendChild(tb);
  }

  function tables() {
    table("who-table", ["Speaker", "Tile", "Plate"], [
      ["A caravan advisor or hero with art", "Their baked thumbnail, 200 px, on their side; lit while talking", "Their name, lit while talking"],
      ["A caravan keeper with no art yet", "Their station emblem on the pane, same frame and size", "Their name"],
      ["The Commander (GG-T2189)", "Never. On their line the other speaker's tile stays, dimmed", "Commander.Name, right side, lit while talking and while choosing"],
      ["Anyone else with no art (a nameless NPC, a $ token that binds nothing)", "None; the line takes the whole box", "Their name, if they have one"]
    ]);
    table("motion-table", ["Change", "Tile", "Duration"], [
      ["Same speaker, next line", "Nothing moves; only the text is replaced", "n/a"],
      ["Same speaker, new expression (another Portrait id)", "Cross-fade in place", "Timing.Quick 0.15 s"],
      ["A new talker", "Old tile fades out sliding 40 px toward its edge; new tile fades in from 40 px outside its own edge, Ease.Out; battle.slide at 0.45 as today", "out Timing.Quick, in Timing.Standard 0.25 s"],
      ["To a Commander line or the choices", "The tile stays and dims to listener: tint 0.42, scale 0.93, frame to rail", "Timing.Standard"],
      ["Back from the Commander", "The tile lights in place", "Timing.Standard"],
      ["Plates", "Trade lit and dim as today (GG-T225)", "Timing.Standard (replaces SwapSeconds 0.2)"],
      ["Reduce Motion", "Fades only: no slide, no scale, no ThumbWobble", "same"]
    ]);
    var f = document.getElementById("flags");
    D.flags.forEach(function (x) {
      var card = el("div", "card flag");
      card.appendChild(el("h3", null, x.q));
      card.appendChild(el("p", null, x.rec));
      card.appendChild(el("p", "alt", "Alternative: " + x.alt));
      f.appendChild(card);
    });
  }

  controls();
  tables();
  render();
  state.prev = state.step;
  var rt = 0;
  window.addEventListener("resize", function () { clearTimeout(rt); rt = setTimeout(function () { state.prev = state.step; render(); }, 120); });
})();
