/* Vendor menu design page (GG-T2221): renders each vendor's menu on the three aspect buckets in design px, with
   select-then-confirm rows, plus the row, cap and owner-decision tables. Reads window.VENDOR_DATA (data.js). */
(function () {
  "use strict";
  var D = window.VENDOR_DATA, K = D.kit;
  var state = { vendor: D.vendors[0].id, talk: "seen", sel: null, warm: false, guides: true, toast: null };
  var PAL = { gold: "#FFD959", manapunk: "#7590C8" };

  function el(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text != null) e.textContent = text;
    return e;
  }
  function px(e, css) { for (var k in css) e.style[k] = typeof css[k] === "number" ? css[k] + "px" : css[k]; return e; }
  function vendor() { return D.vendors.filter(function (v) { return v.id === state.vendor; })[0]; }

  function rowsOf(v) {
    return v.rows.map(function (r) {
      var k = D.rowKinds[r.kind] || {};
      var row = { kind: r.kind, label: r.label || k.label, caption: r.caption, color: r.kind === "service" ? v.tint : PAL[k.palette] || PAL.manapunk, flag: r.flag };
      if (r.kind === "talk") { row.badge = state.talk === "new" ? "New" : null; row.disabled = state.talk === "none"; }
      return row;
    });
  }
  function menuHeight(n, t) { return 2 * K.padY + n * t + (n - 1) * K.rowGap; }

  var SVGNS = "http://www.w3.org/2000/svg";
  function svg(viewBox, inner) {
    var s = document.createElementNS(SVGNS, "svg");
    s.setAttribute("viewBox", viewBox);
    s.innerHTML = inner;
    return s;
  }
  function silhouette(tint) {
    return svg("0 0 600 1400",
      '<defs><linearGradient id="sg" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="' + tint + '" stop-opacity=".55"/><stop offset="1" stop-color="' + tint + '" stop-opacity=".15"/></linearGradient></defs>' +
      '<path d="M300 90c70 0 120 58 120 135s-50 150-120 150-120-73-120-150S230 90 300 90z" fill="url(#sg)" stroke="' + tint + '" stroke-opacity=".6" stroke-width="6"/>' +
      '<path d="M250 370h100l12 60c110 20 170 90 190 200l40 770H8l40-770c20-110 80-180 190-200z" fill="url(#sg)" stroke="' + tint + '" stroke-opacity=".6" stroke-width="6"/>');
  }
  function backArrow() {
    return svg("0 0 64 64", '<path d="M6 32 30 10v13h28v18H30v13z" fill="#E6E6EE" stroke="#0C0C16" stroke-width="3" stroke-linejoin="round"/>');
  }

  function screen(b, v, scale) {
    var rows = rowsOf(v), n = rows.length, t = b.target, H = K.boxH;
    var dev = px(el("div", "device"), { width: Math.round(b.deviceW * scale), height: Math.round(b.deviceH * scale) });
    var sc = px(el("div", "scaler" + (state.warm ? " warm" : "") + (state.guides ? "" : " hideguides")), { width: b.deviceW, height: b.deviceH, transform: "scale(" + scale + ")" });
    var inner = px(el("div", "dev-inner"), { width: b.deviceW, height: b.deviceH });
    inner.style.setProperty("--tint", v.tint);
    inner.appendChild(el("div", "backdrop"));
    var box = px(el("div", "box"), { left: b.padX, top: b.padY, width: K.stageW, height: H });

    var menuBottom = H - b.safeBottom - K.gutter, mh = menuHeight(n, t), menuTop = menuBottom - mh;
    var headTop = b.safeTop, portTop = headTop + K.header - 20, portH = H - portTop;

    var port = px(el("div", "portrait"), { top: portTop, height: portH, width: Math.round(portH * 0.56) });
    if (v.portrait) {
      var img = el("img"); img.alt = v.title + " portrait"; img.src = v.portrait;
      img.onerror = function () { port.replaceChildren(silhouette(v.tint)); };
      port.appendChild(img);
    } else port.appendChild(silhouette(v.tint));
    box.appendChild(port);
    box.appendChild(px(el("div", "fade"), { height: H - menuTop + 360 }));

    var hdr = px(el("div", "hdr g"), { top: headTop });
    var back = el("div", "back"); back.appendChild(backArrow()); hdr.appendChild(back);
    var ttl = el("div", "ttl"); ttl.appendChild(el("div", "name", v.title));
    if (v.subtitle) ttl.appendChild(el("div", "subt", v.subtitle));
    hdr.appendChild(ttl);
    hdr.appendChild(el("div", "gold", "1,250 G"));
    box.appendChild(hdr);

    var speech = px(el("div", "win speech g"), { bottom: H - menuTop + K.gap });
    speech.appendChild(el("div", "plate", v.title));
    var sel = state.sel != null ? rows[state.sel] : null;
    speech.appendChild(el("div", "line" + (sel ? "" : " slot"), sel ? sel.caption : "Greeting bark from Prose: bark:shop/" + v.id + "/greet"));
    box.appendChild(speech);

    var menu = px(el("div", "win menu g"), { top: menuTop, height: mh });
    rows.forEach(function (r, i) {
      var row = px(el("div", "row" + (state.sel === i ? " sel" : "") + (r.disabled ? " dis" : "")), { height: t });
      var ico = el("div", "ico"), sq = el("span", null, r.label.charAt(0));
      sq.style.setProperty("--ic", r.color); ico.appendChild(sq); row.appendChild(ico);
      row.appendChild(el("div", "lab", r.label));
      if (r.badge) row.appendChild(el("span", "badge", r.badge));
      row.addEventListener("pointerdown", function () { row.classList.add("pressed"); });
      row.addEventListener("pointerleave", function () { row.classList.remove("pressed"); });
      row.addEventListener("click", function () { tap(i, r); });
      menu.appendChild(row);
    });
    box.appendChild(menu);

    var zoneTop = Math.round(b.safeTop + (H - b.safeTop - b.safeBottom) * (1 - K.thumbZone));
    var zone = px(el("div", "zone"), { top: zoneTop }); zone.appendChild(el("span", null, "thumb zone y " + zoneTop));
    box.appendChild(zone);
    if (state.toast) box.appendChild(px(el("div", "toast g show", state.toast), { top: headTop + K.header + K.gap }));
    box.appendChild(el("div", "box-edge"));

    inner.appendChild(box);
    sc.appendChild(inner);
    dev.appendChild(sc);
    return dev;
  }

  var toastTimer = 0;
  function toast(text) {
    state.toast = text;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(function () { state.toast = null; render(); }, 1800);
  }
  function tap(i, r) {
    var st = document.getElementById("status");
    if (r.disabled) { toast("Nothing new to say."); st.innerHTML = "Disabled row: no select, toast the reason."; render(); return; }
    if (state.sel !== i) { state.sel = i; st.innerHTML = "<b>ui.select</b> " + r.label + ": pressed in; the vendor's line shows its caption."; }
    else {
      state.sel = null;
      st.innerHTML = "<b>ui.confirm</b> " + r.label + (r.kind === "exit" ? ": Router.Back() to camp." : ": pushes the " + r.label + " screen, portrait kept behind under the veil.");
      toast(r.kind === "exit" ? "Back to camp" : "Opens " + r.label);
    }
    render();
  }

  function controls() {
    var vbox = document.getElementById("vendors");
    D.vendors.forEach(function (v) {
      var b = el("button", "btn", v.title); b.type = "button"; b.dataset.v = v.id;
      b.addEventListener("click", function () {
        state.vendor = v.id; state.sel = null;
        var talk = v.rows.filter(function (r) { return r.kind === "talk"; })[0];
        state.talk = (talk && talk.talkState) || "seen";
        document.getElementById("status").textContent = "";
        render();
      });
      vbox.appendChild(b);
    });
    var tbox = document.getElementById("talk");
    [["seen", "Seen topic"], ["new", "Unseen topic (New)"], ["none", "No topic (dimmed)"]].forEach(function (o) {
      var b = el("button", "btn", o[1]); b.type = "button"; b.dataset.t = o[0];
      b.addEventListener("click", function () { state.talk = o[0]; render(); });
      tbox.appendChild(b);
    });
    var obox = document.getElementById("opts");
    var warm = el("button", "btn", "§8 warm palette"); warm.type = "button";
    warm.addEventListener("click", function () { state.warm = !state.warm; render(); });
    var guides = el("button", "btn", "Guides"); guides.type = "button";
    guides.addEventListener("click", function () { state.guides = !state.guides; render(); });
    obox.appendChild(warm); obox.appendChild(guides);
    obox._warm = warm; obox._guides = guides;
  }

  function render() {
    var v = vendor();
    document.querySelectorAll("#vendors .btn").forEach(function (b) { b.classList.toggle("on", b.dataset.v === state.vendor); });
    document.querySelectorAll("#talk .btn").forEach(function (b) { b.classList.toggle("on", b.dataset.t === state.talk); });
    var o = document.getElementById("opts"); o._warm.classList.toggle("on", state.warm); o._guides.classList.toggle("on", state.guides);

    var host = document.getElementById("buckets");
    var avail = Math.max(240, host.clientWidth || 900);
    host.replaceChildren();
    D.buckets.forEach(function (b) {
      var scale = Math.min(0.24, (avail - 2) / b.deviceW);
      var wrap = el("div", "bucket");
      wrap.appendChild(el("h3", null, b.name));
      wrap.appendChild(screen(b, v, scale));
      wrap.appendChild(el("p", null, b.shape + " · row " + b.target + " px. " + b.note));
      host.appendChild(wrap);
    });
  }

  function tables() {
    var t = document.getElementById("rows-table");
    t.innerHTML = "<thead><tr><th>Vendor</th><th>Screen today</th><th>Rows</th><th>Decision</th></tr></thead>";
    var tb = el("tbody");
    D.vendors.forEach(function (v) {
      var tr = el("tr");
      tr.appendChild(el("td", null, v.title));
      var td = el("td"); td.appendChild(el("code", null, v.screen)); td.appendChild(el("div", "m", v.today)); tr.appendChild(td);
      tr.appendChild(el("td", null, v.rows.map(function (r) { return (r.label || D.rowKinds[r.kind].label) + (r.flag ? " (new)" : ""); }).join(" / ")));
      tr.appendChild(el("td", null, v.decision));
      tb.appendChild(tr);
    });
    t.appendChild(tb);

    var c = document.getElementById("cap-table");
    c.innerHTML = "<thead><tr><th>Shape</th><th>Row (px)</th><th>Room in the zone</th><th>5 rows</th><th>6 rows</th></tr></thead>";
    var cb = el("tbody");
    D.capCheck.forEach(function (s) {
      var room = s.boxH - s.safeBottom - K.gutter - s.zoneTop, five = menuHeight(5, s.target), six = menuHeight(6, s.target);
      var tr = el("tr");
      tr.appendChild(el("td", null, s.shape));
      tr.appendChild(el("td", "mono", String(s.target)));
      tr.appendChild(el("td", "mono", String(room)));
      tr.appendChild(el("td", "mono " + (five <= room ? "ok" : "no"), five + (five <= room ? " fits" : " over")));
      tr.appendChild(el("td", "mono " + (six <= room ? "ok" : "no"), six + (six <= room ? " fits" : " over")));
      cb.appendChild(tr);
    });
    c.appendChild(cb);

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
  var rt = 0;
  window.addEventListener("resize", function () { clearTimeout(rt); rt = setTimeout(render, 120); });
})();
