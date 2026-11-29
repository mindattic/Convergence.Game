/* Advisor portrait page (GG-T2234): one card per advisor with today's borrowed art, the hook, the ready-to-paste
   prompt (house suffix appended) and the file names. Reads window.PORTRAIT_DATA (data.js). */
(function () {
  "use strict";
  var D = window.PORTRAIT_DATA;

  function el(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text != null) e.textContent = text;
    return e;
  }

  function item(dl, label, text, mono) {
    var wrap = el("div");
    wrap.appendChild(el("dt", null, label));
    wrap.appendChild(el("dd", mono ? "mono" : null, text));
    dl.appendChild(wrap);
  }

  function copy(text, btn) {
    function done(ok) {
      btn.textContent = ok ? "Copied" : "Select and copy";
      setTimeout(function () { btn.textContent = "Copy prompt"; }, 1600);
    }
    try {
      navigator.clipboard.writeText(text).then(function () { done(true); }, function () { done(false); });
    } catch (e) { done(false); }
  }

  function cast() {
    var host = document.getElementById("cast");
    D.cast.forEach(function (p) {
      var card = el("article", "member");
      card.style.setProperty("--tint", p.tint);

      var head = el("div", "head");
      var img = el("img", "now");
      img.src = D.thumbs + p.now + ".png";
      img.alt = "Today: " + p.now;
      img.width = 96; img.height = 96;
      head.appendChild(img);
      var t = el("div");
      t.appendChild(el("h3", null, p.name));
      t.appendChild(el("div", "role", p.role + " · speaker " + p.speaker));
      t.appendChild(el("div", "role", "Today: " + p.now + ". " + p.nowNote));
      head.appendChild(t);
      card.appendChild(head);

      var dl = el("dl");
      item(dl, "Hook", p.hook);
      item(dl, "Save the pick as", "Art/Portraits/" + p.stem + "-source.png", true);
      item(dl, "Game files", "Portraits/" + p.stem + "-00.png · Thumbs/" + p.stem + "-00.png", true);
      card.appendChild(dl);

      var full = p.prompt + ", " + D.suffix;
      card.appendChild(el("pre", "prompt", full));
      var btn = el("button", "btn", "Copy prompt");
      btn.type = "button";
      btn.addEventListener("click", function () { copy(full, btn); });
      card.appendChild(btn);
      host.appendChild(card);
    });
  }

  function steps() {
    var host = document.getElementById("steps");
    D.steps.forEach(function (s) { host.appendChild(el("li", null, s)); });
  }

  cast(); steps();
})();
