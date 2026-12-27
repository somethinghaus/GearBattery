// GearBattery page: the hero's popup story (the mouse runs down past the 15% alert and the tray icon
// turns orange) and the device picker in the app frame. Nothing else moves; reduced motion shows the end.

const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;

// ---------------------------------------------------------------- hero: 17% -> 14%, then the alert
const scene = document.querySelector('[data-gb-loop]');
if (scene) {
  const row = scene.querySelector('[data-gb-tick]');
  const pct = row.querySelector('[data-gb-pct]'), detail = row.querySelector('[data-gb-detail]'), bar = row.querySelector('[data-gb-bar]');
  const pause = document.querySelector('[data-gb-pause]');
  const steps = [[17, '~3 h 50 left'], [16, '~3 h 35 left'], [15, '~3 h 20 left'], [14, '~3 h 10 left']];
  const alertBelow = 15;
  const show = i => {
    const [lv, txt] = steps[i];
    pct.textContent = lv + '%'; detail.textContent = txt; bar.style.width = lv + '%';
    const risk = lv < alertBelow;
    row.classList.toggle('gb-row--risk', risk);
    scene.toggleAttribute('data-gb-risk', risk);
  };
  const STEP = 600, HOLD = 2200, ROUNDS = 3;
  let i = 0, round = 0, timer = 0, paused = false;
  const tick = () => {
    i++;
    if (i >= steps.length) { round++; if (round >= ROUNDS) { done(); return; } i = 0; }
    show(i);
    timer = setTimeout(tick, i === steps.length - 1 ? HOLD : STEP);
  };
  const done = () => { show(steps.length - 1); clearTimeout(timer); if (pause) pause.hidden = true; };
  const icon = p => `<svg viewBox="0 0 14 14" aria-hidden="true">${p ? '<path d="M4 2l8 5-8 5z"/>' : '<path d="M3 2h3v10H3zM8 2h3v10H8z"/>'}</svg>`;
  if (reduced) done();
  else {
    show(0);
    // start once the hero has entered, and only while it is on screen
    let started = false;
    new IntersectionObserver(es => es.forEach(e => {
      if (e.isIntersecting && !started && !paused) { started = true; timer = setTimeout(tick, 1200); }
    })).observe(scene);
    pause?.addEventListener('click', () => {
      paused = !paused;
      pause.setAttribute('aria-label', paused ? 'Play' : 'Pause');
      pause.innerHTML = icon(paused);
      if (paused) clearTimeout(timer); else timer = setTimeout(tick, STEP);
    });
  }
}

// ---------------------------------------------------------------- app frame: pick a device, Settings follows
const list = document.querySelector('[data-gb-list]');
if (list) {
  const devices = [
    { model: 'PRO X SUPERLIGHT 2', glyph: 'mouse', photo: 'sl2', status: 'Connected · 62%', alert: 'Same as general (15%)' },
    { model: 'Arctis Nova 5', glyph: 'headset', status: 'Connected · 41%', alert: 'Same as general (15%)' },
    { model: 'PRO X TKL LIGHTSPEED', glyph: 'keyboard', status: 'Connected · 3%', alert: 'Below 20%' },
    { model: 'DeathAdder V4 Pro', glyph: 'mouse', photo: 'dav4', status: 'Connected · 100%', alert: 'Same as general (15%)' },
  ];
  const q = s => document.querySelector(s);
  const model = q('[data-gb-model]'), status = q('[data-gb-status]'), glyph = q('[data-gb-glyph] use'), alertEl = q('[data-gb-alert]');
  list.querySelectorAll('[data-gb-pick]').forEach(btn => btn.addEventListener('click', () => {
    const d = devices[+btn.dataset.gbPick];
    list.querySelectorAll('[data-gb-pick]').forEach(b => { b.classList.toggle('is-on', b === btn); b.setAttribute('aria-pressed', b === btn); });
    model.textContent = d.model; status.textContent = d.status; alertEl.textContent = d.alert;
    glyph.setAttribute('href', '#g-' + d.glyph);
    q('[data-gb-tile]').classList.toggle('gb-tile--photo', !!d.photo);
    q('[data-gb-glyph]').toggleAttribute('hidden', !!d.photo);
    const photo = q('[data-gb-photo]'); photo.hidden = !d.photo;
    if (d.photo) photo.src = 'img/gear/' + d.photo + '.png';
  }));
}
