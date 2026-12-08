// GG-T2094: renders window.LABEL_AUDIT (data.js, written by tools/labelaudit.py). Opens from disk; no network.
(function () {
  "use strict";
  var D = window.LABEL_AUDIT;
  var $ = function (id) { return document.getElementById(id); };
  function el(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text !== undefined && text !== null) e.textContent = text;
    return e;
  }
  function row(cells) {
    var tr = el("tr");
    cells.forEach(function (c) {
      var td = el("td", c.cls || "");
      if (c.node) td.appendChild(c.node); else td.textContent = c.text === undefined || c.text === null ? "" : c.text;
      tr.appendChild(td);
    });
    return tr;
  }
  function table(heads, rows) {
    var wrap = el("div", "tablewrap"), t = el("table"), th = el("thead"), tr = el("tr"), tb = el("tbody");
    heads.forEach(function (h) { tr.appendChild(el("th", h.cls || "", h.text)); });
    th.appendChild(tr); t.appendChild(th);
    rows.forEach(function (r) { tb.appendChild(r); });
    t.appendChild(tb); wrap.appendChild(t);
    return wrap;
  }
  if (!D) { $("stamp").textContent = "data.js is missing: run python tools/labelaudit.py"; return; }

  var ruleById = {};
  D.rules.forEach(function (r) { ruleById[r.id] = r; });
  var have = { text: true, classes: D.shapes.some(function (s) { return s.roles; }), icons: D.shapes.some(function (s) { return s.icons; }) };
  function shapesText(on) {
    if (on.length === D.shapes.filter(function (s) { return s.captured; }).length) return "every shape";
    return on.map(function (i) { return D.shapes[i].device; }).join(", ");
  }

  $("stamp").textContent = "Generated " + D.generated + " · " + D.totals.screens + " screens · " + D.totals.labels + " labels · "
    + D.totals.icons + " icons · " + D.totals.findings + " findings";

  var state = { rule: "", shape: "", text: "", only: true };

  D.rules.forEach(function (r) {
    var ran = have[r.needs];
    var b = el("button", "card " + r.severity + (r.count ? "" : " zero"));
    b.type = "button";
    b.dataset.rule = r.id;
    b.appendChild(el("b", "", r.id));
    b.appendChild(el("span", "num", ran ? String(r.count) : "not run"));
    b.appendChild(el("span", "", r.title));
    b.appendChild(el("small", "", r.ref + " · " + r.severity));
    b.addEventListener("click", function () {
      state.rule = state.rule === r.id ? "" : r.id;
      $("fRule").value = state.rule;
      render();
    });
    $("rules").appendChild(b);
  });

  D.shapes.forEach(function (s) {
    function pill(ok) { return { node: el("span", "pill " + (ok ? "yes" : "no"), ok ? "yes" : "no") }; }
    $("shapes").appendChild(row([
      { text: s.label }, { text: s.device, cls: "rule" }, { text: s.captured ? s.captured.replace("T", " ") : "not captured", cls: s.captured ? "" : "dim" },
      { text: s.screens, cls: "n" }, { text: s.labels, cls: "n" }, { text: s.findings, cls: "n" }, pill(s.roles), pill(s.icons)
    ]));
  });
  var lacking = D.shapes.filter(function (s) { return s.captured && !(s.roles && s.icons); }).length;
  $("shapeNote").textContent = lacking
    ? lacking + " of " + D.shapes.length + " shapes were captured before the dump carried label classes, whole strings and icons, so the casing-by-role, marquee and icon checks have not run for them and their icon lists are empty. Recapture with: python tools/labelaudit.py --capture"
    : "Every shape carries label classes and icons.";

  function option(sel, value, text) { var o = el("option", "", text); o.value = value; sel.appendChild(o); }
  option($("fRule"), "", "Every check");
  D.rules.forEach(function (r) { option($("fRule"), r.id, r.id + "  " + r.title + " (" + r.count + ")"); });
  option($("fShape"), "", "Every shape");
  D.shapes.forEach(function (s, i) { if (s.captured) option($("fShape"), String(i), s.device); });

  $("fRule").addEventListener("change", function (e) { state.rule = e.target.value; render(); });
  $("fShape").addEventListener("change", function (e) { state.shape = e.target.value; render(); });
  $("fText").addEventListener("input", function (e) { state.text = e.target.value.trim().toLowerCase(); render(); });
  $("fOnly").addEventListener("change", function (e) { state.only = e.target.checked; render(); });

  function onShape(item) { return state.shape === "" || item.on.indexOf(Number(state.shape)) >= 0; }
  function hit(s) { return !state.text || String(s || "").toLowerCase().indexOf(state.text) >= 0; }

  function render() {
    Array.prototype.forEach.call(document.querySelectorAll("#rules .card"), function (c) {
      c.classList.toggle("on", c.dataset.rule === state.rule);
    });
    var host = $("screens");
    host.textContent = "";
    var shown = 0, total = 0;
    D.screens.forEach(function (sc) {
      var nameHit = hit(sc.id);
      var finds = sc.findings.filter(function (f) {
        return onShape(f) && (!state.rule || f.rule === state.rule) && (nameHit || hit(f.subject) || hit(f.detail));
      });
      var labels = sc.labels.filter(function (l) {
        return onShape(l) && (!state.rule || l.rules.indexOf(state.rule) >= 0) && (nameHit || hit(l.t));
      });
      var icons = sc.icons.filter(function (i) { return onShape(i) && !state.rule && (nameHit || hit(i.src) || hit(i.label)); });
      if (state.only || state.rule) { if (!finds.length) return; }
      else if (!finds.length && !labels.length && !icons.length) return;
      shown++; total += finds.length;

      var d = el("details", "screen"), sum = el("summary");
      sum.appendChild(el("b", "", sc.id));
      sum.appendChild(el("span", finds.length ? "" : "dim", finds.length + (finds.length === 1 ? " finding" : " findings")));
      sum.appendChild(el("span", "dim", labels.length + " labels · " + icons.length + " icons" + (sc.pages > 1 ? " · " + sc.pages + " pages" : "")));
      d.appendChild(sum);
      d.addEventListener("toggle", function () {
        if (!d.open || d.dataset.built) return;
        d.dataset.built = "1";
        var body = el("div", "body");
        var shots = el("div", "shots");
        Object.keys(sc.shots).forEach(function (i) {
          if (state.shape !== "" && i !== state.shape) return;
          var a = el("a", "", D.shapes[i].device); a.href = sc.shots[i]; a.target = "_blank"; a.rel = "noopener";
          shots.appendChild(a);
        });
        if (shots.childNodes.length) { body.appendChild(el("h3", "", "Screenshots")); body.appendChild(shots); }
        if (finds.length) {
          body.appendChild(el("h3", "", "Findings"));
          body.appendChild(table([{ text: "Check" }, { text: "Label or icon" }, { text: "What" }, { text: "Shapes" }], finds.map(function (f) {
            return row([{ node: el("span", "pill " + ruleById[f.rule].severity, f.rule) }, { text: f.subject }, { text: f.detail }, { text: shapesText(f.on), cls: "on-shapes" }]);
          })));
        }
        if (labels.length) {
          body.appendChild(el("h3", "", "Labels"));
          body.appendChild(table([{ text: "Label" }, { text: "Role" }, { text: "Size, px", cls: "n" }, { text: "Checks" }, { text: "Shapes" }], labels.map(function (l) {
            var size = l.min === null ? "" : l.min === l.max ? String(l.min) : l.min + " to " + l.max;
            return row([{ text: l.t }, { text: l.role || "", cls: "dim" }, { text: size, cls: "n" }, { text: l.rules.join(", "), cls: "rule" }, { text: shapesText(l.on), cls: "on-shapes" }]);
          })));
        }
        if (icons.length) {
          body.appendChild(el("h3", "", "Icons"));
          body.appendChild(table([{ text: "Icon" }, { text: "Beside" }, { text: "Size, px", cls: "n" }, { text: "Shapes" }], icons.map(function (i) {
            return row([{ text: i.src, cls: "rule" }, { text: i.label }, { text: (i.size || []).join(" x "), cls: "n" }, { text: shapesText(i.on), cls: "on-shapes" }]);
          })));
        }
        d.appendChild(body);
      });
      host.appendChild(d);
    });
    $("count").textContent = shown + " of " + D.screens.length + " screens · " + total + " findings shown";
  }
  render();
})();
