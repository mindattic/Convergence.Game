/* War council design page (GG-T2209): the road strip, one card per advisor in join order, the council's stances,
   the rules and the Innkeeper decision. Reads window.COUNCIL_DATA (data.js). */
(function () {
  "use strict";
  var D = window.COUNCIL_DATA;
  var state = { view: "full" };

  function el(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text != null) e.textContent = text;
    return e;
  }
  function tinted(e, tint) { e.style.setProperty("--tint", tint); return e; }

  function road() {
    var host = document.getElementById("road");
    var people = D.cast.concat([D.keeper]);
    D.stages.forEach(function (s) {
      var who = people.filter(function (p) { return p.stage === s.at; })[0];
      var li = el("li", "stop" + (who ? "" : " empty"));
      li.appendChild(el("span", "at", (s.at === "Prologue" ? "" : "Stage " + s.at + " · ") + s.label));
      if (who) {
        tinted(li, who.tint);
        li.appendChild(el("span", "who" + (who === D.keeper ? " keeper" : ""), who.name));
        li.appendChild(el("span", "at", who.role));
      } else {
        li.appendChild(el("span", "who", "(no vendor)"));
      }
      host.appendChild(li);
    });
  }

  function views() {
    var host = document.getElementById("views");
    [["full", "Everything"], ["compact", "Who, why, stance"]].forEach(function (v) {
      var b = el("button", "btn" + (state.view === v[0] ? " on" : ""), v[1]);
      b.type = "button";
      b.addEventListener("click", function () {
        state.view = v[0];
        host.querySelectorAll(".btn").forEach(function (x) { x.classList.toggle("on", x === b); });
        document.getElementById("cast").classList.toggle("compact", state.view === "compact");
      });
      host.appendChild(b);
    });
  }

  function item(dl, label, text, cls) {
    var wrap = el("div", cls || "");
    wrap.appendChild(el("dt", null, label));
    wrap.appendChild(el("dd", null, text));
    dl.appendChild(wrap);
  }

  function cast() {
    var host = document.getElementById("cast");
    D.cast.forEach(function (p, i) {
      var card = tinted(el("article", "member"), p.tint);
      var head = el("div", "head");
      head.appendChild(el("span", "num", String(i + 1)));
      var t = el("div");
      t.appendChild(el("h3", null, p.name));
      t.appendChild(el("div", "role", p.role + " · " + p.trade));
      head.appendChild(t);
      card.appendChild(head);

      var dl = el("dl");
      item(dl, "Joins", p.joins + " (" + p.beat + ")");
      item(dl, "Why on this road", p.why);
      item(dl, "Knows", p.knows, "full");
      item(dl, "Won't say", p.wontSay + " " + p.payoff, "full secret");
      item(dl, "Stance: " + p.stance, p.stanceLine);
      item(dl, "Voice", p.voice, "full");
      card.appendChild(dl);
      card.appendChild(el("p", "quote", "“" + p.line + "”"));
      card.appendChild(el("div", "link", p.link));
      host.appendChild(card);
    });
  }

  function stances() {
    var host = document.getElementById("stances");
    D.cast.forEach(function (p) {
      var s = tinted(el("div", "stance"), p.tint);
      s.appendChild(el("b", null, p.stance));
      s.appendChild(el("span", null, p.name + ": " + p.stanceLine));
      host.appendChild(s);
    });
  }

  function rules() {
    var host = document.getElementById("rules");
    D.rules.forEach(function (r) { host.appendChild(el("li", null, r)); });
  }

  function keeper() {
    var k = D.keeper, host = document.getElementById("keeper");
    host.appendChild(el("h3", null, k.name + ", the " + k.role));
    host.appendChild(el("p", null, k.joins + " " + k.why));
    host.appendChild(el("p", null, "Knows: " + k.knows));
    host.appendChild(el("p", null, "Won't say: " + k.wontSay));
    host.appendChild(el("p", null, "Voice: " + k.voice + " “" + k.line + "”"));
    [["Proposed", k.proposal], ["Or", k.alt]].forEach(function (o) {
      var d = el("div", "opt");
      d.appendChild(el("b", null, o[0] + ": "));
      d.appendChild(document.createTextNode(o[1]));
      host.appendChild(d);
    });
  }

  road(); views(); cast(); stances(); rules(); keeper();
})();
