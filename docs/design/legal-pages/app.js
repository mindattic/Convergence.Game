// Shows one page at a time from the address's #privacy, #terms or #support (privacy when there is none), so each store
// link lands on its own page; works from file:// and without a server. With scripts off every page shows in turn.
(function () {
  var ids = ["privacy", "terms", "support"];
  document.documentElement.className = "js";
  function show() {
    var id = location.hash.slice(1);
    if (ids.indexOf(id) < 0) id = ids[0];
    ids.forEach(function (p) {
      document.getElementById(p).classList.toggle("current", p === id);
      document.getElementById(p + "-tab").setAttribute("aria-selected", p === id ? "true" : "false");
    });
    var title = document.querySelector("#" + id + " h1");
    if (title) document.title = title.textContent;
    window.scrollTo(0, 0);
  }
  window.addEventListener("hashchange", show);
  show();
})();
