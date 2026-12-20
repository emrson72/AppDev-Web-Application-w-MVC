// SignSakay - small helpers. Every page also works without JavaScript.
const $ = (id) => document.getElementById(id);
const reduceMotion = window.matchMedia && matchMedia("(prefers-reduced-motion: reduce)").matches;

// 1) Loading screen (Home, once per visit): the Philippines and a jeepney driving a dashed route
(function () {
  const el = $("splash");
  const ready = () => document.body.classList.add("ready");
  if (!el) { ready(); return; }
  let seen = false;
  try { seen = !!sessionStorage.getItem("signsakay-splash"); sessionStorage.setItem("signsakay-splash", "1"); } catch { /* ignore */ }
  if (seen || /[?&]nosplash/.test(location.search) || !window.PH_MAP) { el.remove(); ready(); return; }

  const M = window.PH_MAP, svg = $("splash-map");
  svg.setAttribute("viewBox", `0 0 ${M.W} ${M.H}`);
  const tripD = "M" + M.trip.map((p) => p.join(",")).join(" L");
  svg.innerHTML = Object.values(M.islands).map((d) => `<path class="isle" d="${d}"/>`).join("") +
    `<path class="trip" id="trip-path" d="${tripD}"/>` +
    `<circle class="city" cx="${M.manila[0]}" cy="${M.manila[1]}" r="4"/><text class="city-lbl" x="${M.manila[0] - 50}" y="${M.manila[1] + 4}">Manila</text>` +
    `<g id="jeep"><rect x="-13" y="-9" width="26" height="12" rx="3" fill="#ffd23f" stroke="#c8102e" stroke-width="1.6"/>` +
    `<rect x="-9" y="-6" width="6" height="4" fill="#1d2433"/><rect x="-1" y="-6" width="6" height="4" fill="#1d2433"/>` +
    `<circle cx="-7" cy="4" r="3" fill="#1d2433"/><circle cx="7" cy="4" r="3" fill="#1d2433"/></g>`;
  const path = $("trip-path"), jeep = $("jeep"), len = path.getTotalLength();
  const msgs = ["Loading the jeepney routes…", "Reading the signboards…", "Getting the map ready…", "Ready"];
  const total = reduceMotion ? 300 : 2600;
  let start = null, finished = false;
  function end() {
    if (finished) return;
    finished = true;
    el.classList.add("done");
    ready();
    setTimeout(() => el.remove(), 600);
  }
  $("splash-skip").onclick = end;
  el.addEventListener("click", (e) => { if (e.target === el) end(); });
  function frame(t) {
    if (finished) return;
    if (start === null) start = t;
    const k = Math.min(1, (t - start) / total);
    const p = path.getPointAtLength(len * k), q = path.getPointAtLength(Math.min(len, len * k + 1));
    jeep.setAttribute("transform", `translate(${p.x},${p.y}) scale(${q.x < p.x ? -1.5 : 1.5},1.5)`);
    $("splash-bar").style.width = Math.round(k * 100) + "%";
    $("splash-msg").textContent = msgs[Math.min(msgs.length - 1, Math.floor(k * msgs.length))];
    if (k >= 1) return setTimeout(end, 250);
    requestAnimationFrame(frame);
  }
  requestAnimationFrame(frame);
})();

// 2) Home hero: the same signboard, GREEN from one side of the road and RED from the other
(function () {
  const text = $("hero-text"), stamp = $("hero-stamp");
  if (!text || !stamp || reduceMotion) return;
  const frames = [["PUNTA - QUIAPO", "GREEN · BOARD", false], ["PUNTA - QUIAPO", "RED · WRONG WAY", true],
                  ["BACLARAN VIA TAFT", "GREEN · BOARD", false], ["STA. MESA", "RED · ASK FIRST", true]];
  let i = 0;
  setInterval(() => {
    i = (i + 1) % frames.length;
    const [t, s, red] = frames[i];
    text.textContent = t; stamp.textContent = s; stamp.classList.toggle("red", red);
  }, 2600);
})();

// 3) Check page: picking a place reloads the page (signboards to look for + map); swap; live signboard preview; GPS.
(function () {
  const form = $("trip-form");
  if (!form) return;
  form.querySelectorAll("[data-autosubmit]").forEach((s) => s.addEventListener("change", () => form.submit()));
  $("swap").addEventListener("click", () => {
    const f = form.elements.from, t = form.elements.to, a = f.value;
    f.value = t.value; t.value = a;
    form.submit();
  });

  const sign = $("sign"), placard = $("placard");
  if (sign && placard) {
    const show = () => {
      const v = sign.value.trim();
      placard.classList.toggle("empty", !v);
      placard.querySelector("span").textContent = v ? v.toUpperCase() : "TYPE THE SIGNBOARD";
    };
    sign.addEventListener("input", show);
    show();
  }

  // "Use my location": the nearest place becomes the starting point. The position is not stored.
  const gps = $("gps-btn"), msg = $("gps-msg");
  const say = (text) => { msg.innerHTML = `<div class="notice error">${text}</div>`; };
  gps.addEventListener("click", () => {
    if (!("geolocation" in navigator) || !window.isSecureContext) {
      say("Your browser only shares your location on a secure (https) page. Please choose your starting point from the list.");
      return;
    }
    gps.disabled = true;
    msg.innerHTML = `<div class="notice">Finding where you are…</div>`;
    navigator.geolocation.getCurrentPosition(async (pos) => {
      gps.disabled = false;
      try {
        const res = await fetch(gps.dataset.url, { method: "POST", headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ lat: pos.coords.latitude, lng: pos.coords.longitude }) });
        const d = await res.json();
        if (!d.found) { say(d.message); return; }
        form.elements.from.value = d.id;
        form.submit();
      } catch { say("Something went wrong. Please try again."); }
    }, () => { gps.disabled = false; say("We could not detect your location. Please choose your starting point from the list."); },
    { enableHighAccuracy: true, timeout: 10000, maximumAge: 60000 });
  });
})();

// 4) Admin route form: ordered list of stops (add / move / remove)
(function () {
  const list = $("path-editor");
  if (!list) return;
  const template = $("path-row");
  function wire(li) {
    li.querySelector("[data-up]").onclick = () => li.previousElementSibling && list.insertBefore(li, li.previousElementSibling);
    li.querySelector("[data-down]").onclick = () => li.nextElementSibling && list.insertBefore(li.nextElementSibling, li);
    li.querySelector("[data-remove]").onclick = () => li.remove();
  }
  list.querySelectorAll("li").forEach(wire);
  $("add-place").onclick = () => {
    const li = template.content.firstElementChild.cloneNode(true);
    list.appendChild(li);
    wire(li);
  };
})();
