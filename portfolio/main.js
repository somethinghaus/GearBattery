(function () {
  // Normal / At risk switch on the construction plate.
  var drawing = document.getElementById("construction");
  var buttons = document.querySelectorAll(".toggle button");
  buttons.forEach(function (b) {
    b.addEventListener("click", function () {
      var risk = b.dataset.state === "risk";
      drawing.classList.toggle("risk", risk);
      buttons.forEach(function (o) { o.setAttribute("aria-pressed", String(o === b)); });
    });
  });

  if (!("IntersectionObserver" in window)) return;

  // The construction draws itself once, the first time it scrolls into view.
  // Content is visible by default; the animation only runs from an already-visible state.
  var drawn = new IntersectionObserver(function (entries) {
    entries.forEach(function (e) {
      if (e.isIntersecting) { drawing.classList.add("play"); drawn.disconnect(); }
    });
  }, { threshold: 0.35 });
  if (drawing.getBoundingClientRect().top > window.innerHeight) drawn.observe(drawing);

  // Chapter lamps: the current chapter lights up in the top bar.
  var links = {};
  document.querySelectorAll(".lamps a").forEach(function (a) { links[a.getAttribute("href").slice(1)] = a; });
  var current = null;
  var spy = new IntersectionObserver(function (entries) {
    entries.forEach(function (e) {
      if (!e.isIntersecting) return;
      var id = e.target.id;
      if (current === id) return;
      if (current && links[current]) links[current].removeAttribute("aria-current");
      if (links[id]) links[id].setAttribute("aria-current", "true");
      current = id;
    });
  }, { rootMargin: "-45% 0px -50% 0px" });
  document.querySelectorAll("section.chapter").forEach(function (s) { spy.observe(s); });
})();
