// The public site's behaviour. Loaded in <head> without defer so the "js" class is on <html>
// before the first paint (the reveal styles hang on it); everything else waits for the DOM.
// The page reads fine without this file: every effect here only adds to it.
// A file, not an inline script: the public site's Content-Security-Policy allows 'self' only.

document.documentElement.classList.add("js");

const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
const persianDigits = "۰۱۲۳۴۵۶۷۸۹";
const toPersian = (n) => String(n).replace(/\d/g, (d) => persianDigits[d]);
const twoDigits = (n) => toPersian(String(n).padStart(2, "0"));

document.addEventListener("DOMContentLoaded", () => {
  openNow();
  heroLight();
  smoke(document.querySelector('[data-smoke="back"]'), "back");
  smoke(document.querySelector('[data-smoke="front"]'), "front");
  slider();
  backdrops();
  reveal();
  manifesto();
  features();
  slots();
  prices();
  shop();
  tour();
  coaches();
  galleryCounter();
  townMap();
  topbar();
  dock();
  enamad();
});

// ---------- Behind a whole photo ----------
// The hero's slides and the tour's photos are shown whole (site.css, "contain"), so a screen of
// another shape leaves room around them. That room shows the same photo, blurred: each frame gets
// the file the browser actually chose, again whenever it chooses another (a phone turned round).

function backdrops() {
  for (const img of document.querySelectorAll(".slide img, .tour__photo img")) {
    const frame = img.closest(".slide, .tour__photo");
    const set = () => {
      if (img.currentSrc) frame.style.setProperty("--backdrop", `url("${img.currentSrc}")`);
      // The photo's shape, so site.css can find its edges inside the frame and soften them
      if (img.naturalHeight) frame.style.setProperty("--ar", img.naturalWidth / img.naturalHeight);
    };
    img.addEventListener("load", set);
    if (img.complete) set();
  }
}

// One scroll listener for everything that follows the scroll, run at most once per frame.
const scrollJobs = [];
let scrollQueued = false;
function onScroll(job) {
  scrollJobs.push(job);
  job();
}
window.addEventListener(
  "scroll",
  () => {
    if (scrollQueued) return;
    scrollQueued = true;
    requestAnimationFrame(() => {
      scrollQueued = false;
      scrollJobs.forEach((job) => job());
    });
  },
  { passive: true },
);

// Runs `start`/`stop` as an element comes on and off screen, or the tab is hidden.
function whileVisible(element, start, stop) {
  let onScreen = false;
  const update = () => (onScreen && !document.hidden ? start() : stop());
  new IntersectionObserver(([entry]) => {
    onScreen = entry.isIntersecting;
    update();
  }).observe(element);
  document.addEventListener("visibilitychange", update);
}

// ---------- Open now ----------
// The gym is open every day of the year, official holidays included, 7:00 to 22:30; on Fridays it
// opens at 12:00 (the Owner, 2026-11-04). The system itself has no opening hours
// (docs/BUSINESS_RULES.md §7): these are the page's alone. Tehran's time, whatever the visitor's
// own clock says.

const OPENS = 7 * 60;
const OPENS_FRIDAY = 12 * 60;
const CLOSES = 22 * 60 + 30;

function nowInTehran() {
  const parts = new Intl.DateTimeFormat("en-GB", {
    timeZone: "Asia/Tehran",
    weekday: "short",
    hour: "2-digit",
    minute: "2-digit",
    hourCycle: "h23",
  }).formatToParts(new Date());
  const value = (type) => parts.find((p) => p.type === type).value;
  return {
    minutes: Number(value("hour")) * 60 + Number(value("minute")),
    weekday: value("weekday"), // "Fri", "Thu", ...
  };
}

function openNow() {
  const statuses = document.querySelectorAll("[data-status]");
  const now = document.querySelector("[data-now]");
  const band = document.querySelector("[data-open-band]");

  function update() {
    let minutes, weekday;
    try {
      ({ minutes, weekday } = nowInTehran());
    } catch {
      return; // A browser without time zones: the page simply shows the hours, no status.
    }

    const opens = weekday === "Fri" ? OPENS_FRIDAY : OPENS;
    const open = minutes >= opens && minutes < CLOSES;
    // Before today's opening the next one is today's; after closing it is tomorrow's, and
    // tomorrow is a Friday when today is a Thursday.
    const tomorrow = minutes >= CLOSES;
    const next = !tomorrow ? opens : weekday === "Thu" ? OPENS_FRIDAY : OPENS;
    const from = next === OPENS_FRIDAY ? "۱۲ ظهر" : "۷ صبح";
    const text = open
      ? "الان باز است · تا ۱۰:۳۰ شب"
      : `الان بسته است · ${tomorrow ? "فردا " : ""}از ${from} باز می‌شود`;

    if (band) band.classList.toggle("is-friday", weekday === "Fri");

    for (const status of statuses) {
      status.classList.toggle("is-closed", !open);
      status.querySelector("[data-status-text]").textContent = text;
      status.hidden = false;
    }

    if (now) {
      now.style.setProperty("--now", String(minutes / (24 * 60)));
      now.hidden = false;
    }
  }

  update();
  setInterval(update, 60_000);
}

// ---------- The hero's light and depth ----------
// The pointer (or finger) moves a bronze light across the background, the ghost word and the
// carved name, and shifts every layer by its own depth. Left alone, the light drifts by itself.

function heroLight() {
  const hero = document.querySelector("[data-hero]");
  if (!hero || reduceMotion) return;
  const lit = [...hero.querySelectorAll("[data-torch], .hero__ghost")];

  let target = { x: 0.6, y: 0.4 };
  const light = { x: 0.6, y: 0.4 };
  let lastTouched = -Infinity;
  let frame = 0;

  function aim(clientX, clientY) {
    const box = hero.getBoundingClientRect();
    target = { x: (clientX - box.left) / box.width, y: (clientY - box.top) / box.height };
    lastTouched = performance.now();
  }

  hero.addEventListener("pointermove", (e) => aim(e.clientX, e.clientY), { passive: true });
  hero.addEventListener("touchmove", (e) => aim(e.touches[0].clientX, e.touches[0].clientY), {
    passive: true,
  });

  function tick(time) {
    if (time - lastTouched > 1800) {
      target = {
        x: 0.5 + 0.42 * Math.sin(time / 3100),
        y: 0.45 + 0.25 * Math.sin(time / 2100),
      };
    }

    light.x += (target.x - light.x) * 0.06;
    light.y += (target.y - light.y) * 0.06;

    const heroBox = hero.getBoundingClientRect();
    hero.style.setProperty("--hx", `${(light.x * 100).toFixed(2)}%`);
    hero.style.setProperty("--hy", `${(light.y * 100).toFixed(2)}%`);
    hero.style.setProperty("--px", ((light.x - 0.5) * 2).toFixed(3));
    hero.style.setProperty("--py", ((light.y - 0.5) * 2).toFixed(3));

    // Each lit element gets the same light in its own coordinates.
    const clientX = heroBox.left + light.x * heroBox.width;
    const clientY = heroBox.top + light.y * heroBox.height;
    for (const element of lit) {
      const box = element.getBoundingClientRect();
      element.style.setProperty(
        "--lx",
        `${(((clientX - box.left) / box.width) * 100).toFixed(2)}%`,
      );
      element.style.setProperty(
        "--ly",
        `${(((clientY - box.top) / box.height) * 100).toFixed(2)}%`,
      );
    }

    frame = requestAnimationFrame(tick);
  }

  whileVisible(
    hero,
    () => {
      cancelAnimationFrame(frame);
      frame = requestAnimationFrame(tick);
    },
    () => cancelAnimationFrame(frame),
  );
}

// ---------- Smoke ----------
// Drawn, not a picture: a few soft puffs, each made once from overlapping bronze-grey
// gradients, drift upwards, turn slowly, fade in and out, and lean with the pointer. The back
// layer sits behind the athlete, the front layer over his legs.

function puffSprite(seed) {
  const size = 256;
  const canvas = document.createElement("canvas");
  canvas.width = canvas.height = size;
  const ctx = canvas.getContext("2d");
  let s = seed;
  const random = () => ((s = (s * 16807) % 2147483647) - 1) / 2147483646;

  // Many small clumps, denser at the centre, give the puff a texture instead of a smooth blob.
  for (let i = 0; i < 110; i++) {
    const angle = random() * Math.PI * 2;
    const distance = (random() + random() + random()) * 30;
    const x = size / 2 + Math.cos(angle) * distance;
    const y = size / 2 + Math.sin(angle) * distance * 0.7;
    const r = 8 + random() * 30;
    const g = ctx.createRadialGradient(x, y, 0, x, y, r);
    g.addColorStop(0, "rgba(222, 198, 162, 0.10)");
    g.addColorStop(0.5, "rgba(190, 162, 124, 0.04)");
    g.addColorStop(1, "rgba(160, 132, 98, 0)");
    ctx.fillStyle = g;
    ctx.fillRect(x - r, y - r, r * 2, r * 2);
  }
  return canvas;
}

function smoke(canvas, layer) {
  if (!canvas) return;
  const hero = canvas.closest("[data-hero]");
  const ctx = canvas.getContext("2d");
  const sprites = [puffSprite(7), puffSprite(42), puffSprite(1405)];
  const front = layer === "front";
  let width = 0;
  let height = 0;
  let puffs = [];
  let frame = 0;
  let last = 0;

  function spawn(fresh) {
    const ttl = 14000 + Math.random() * 12000;
    const base = Math.max(width, height) * (front ? 0.36 : 0.3);
    return {
      x: Math.random() * width,
      y: front ? height * (0.55 + Math.random() * 0.6) : height * (0.4 + Math.random() * 0.75),
      size: base * (0.6 + Math.random() * 0.7),
      vx: (Math.random() - 0.5) * 18,
      vy: -(5 + Math.random() * (front ? 10 : 16)),
      angle: Math.random() * Math.PI * 2,
      spin: (Math.random() - 0.5) * 0.12,
      age: fresh ? 0 : Math.random() * ttl,
      ttl,
      alpha: (front ? 0.85 : 0.7) * (0.5 + Math.random() * 0.5),
      sprite: sprites[Math.floor(Math.random() * sprites.length)],
    };
  }

  function resize() {
    const ratio = Math.min(window.devicePixelRatio || 1, 1.5);
    const box = canvas.getBoundingClientRect();
    width = box.width;
    height = box.height;
    canvas.width = Math.round(width * ratio);
    canvas.height = Math.round(height * ratio);
    ctx.setTransform(ratio, 0, 0, ratio, 0, 0);
    const count = width < 700 ? (front ? 9 : 10) : front ? 15 : 18;
    puffs = Array.from({ length: count }, () => spawn(false));
  }

  function draw(dt) {
    ctx.clearRect(0, 0, width, height);
    const wind = Number(hero.style.getPropertyValue("--px")) || 0;
    for (let i = 0; i < puffs.length; i++) {
      const p = puffs[i];
      p.age += dt;
      if (p.age > p.ttl) {
        puffs[i] = spawn(true);
        continue;
      }
      const seconds = dt / 1000;
      p.x += (p.vx + wind * 14) * seconds;
      p.y += p.vy * seconds;
      p.angle += p.spin * seconds;

      const life = p.age / p.ttl;
      ctx.globalAlpha = p.alpha * Math.sin(Math.PI * life);
      ctx.save();
      ctx.translate(p.x, p.y);
      ctx.rotate(p.angle);
      ctx.drawImage(p.sprite, -p.size / 2, -p.size / 2, p.size, p.size);
      ctx.restore();
    }
    ctx.globalAlpha = 1;
  }

  function tick(time) {
    const dt = last ? Math.min(time - last, 50) : 16;
    last = time;
    draw(dt);
    frame = requestAnimationFrame(tick);
  }

  resize();
  new ResizeObserver(resize).observe(canvas);

  if (reduceMotion) {
    draw(0);
    return;
  }

  whileVisible(
    hero,
    () => {
      cancelAnimationFrame(frame);
      last = 0;
      frame = requestAnimationFrame(tick);
    },
    () => cancelAnimationFrame(frame),
  );
}

// ---------- The hero's slides ----------
// A new athlete every four seconds, with arrows and swiping. In a right-to-left page "next"
// points left and comes from the left, so a swipe to the right goes forward.

function slider() {
  const hero = document.querySelector("[data-hero]");
  if (!hero) return;
  const slides = [...hero.querySelectorAll("[data-slide]")];
  const lines = [...hero.querySelectorAll("[data-line]")];
  const counter = hero.querySelector("[data-slide-index]");
  const progress = hero.querySelector("[data-progress]");
  const interval = 4000;
  let current = 0;
  let timer = 0;
  let playing = false;

  function show(index) {
    current = (index + slides.length) % slides.length;
    slides.forEach((slide, i) => slide.classList.toggle("is-active", i === current));
    lines.forEach((line, i) => line.classList.toggle("is-active", i === current));
    counter.textContent = twoDigits(current + 1);
    schedule();
  }

  function schedule() {
    clearTimeout(timer);
    progress.classList.remove("is-running");
    if (!playing || reduceMotion) return;
    void progress.offsetWidth; // restart the bar's animation
    progress.classList.add("is-running");
    timer = setTimeout(() => show(current + 1), interval);
  }

  hero.querySelector("[data-next]").addEventListener("click", () => show(current + 1));
  hero.querySelector("[data-prev]").addEventListener("click", () => show(current - 1));

  let touchX = null;
  hero.addEventListener("touchstart", (e) => (touchX = e.touches[0].clientX), { passive: true });
  hero.addEventListener(
    "touchend",
    (e) => {
      if (touchX === null) return;
      const dx = e.changedTouches[0].clientX - touchX;
      touchX = null;
      if (Math.abs(dx) > 50) show(current + (dx > 0 ? 1 : -1));
    },
    { passive: true },
  );

  whileVisible(
    hero,
    () => {
      playing = true;
      schedule();
    },
    () => {
      playing = false;
      schedule();
    },
  );
}

// ---------- Reveal on scroll ----------

function reveal() {
  const items = document.querySelectorAll("[data-reveal]");
  if (!("IntersectionObserver" in window)) {
    items.forEach((item) => item.classList.add("is-in"));
    return;
  }

  const observer = new IntersectionObserver(
    (entries) => {
      for (const entry of entries) {
        if (!entry.isIntersecting) continue;
        entry.target.classList.add("is-in");
        observer.unobserve(entry.target);
      }
    },
    { threshold: 0.15 },
  );
  items.forEach((item) => observer.observe(item));
}

// ---------- The line lights up word by word as it scrolls past ----------

function manifesto() {
  const block = document.querySelector("[data-manifesto]");
  if (!block) return;

  const words = block.textContent.trim().split(/\s+/);
  block.textContent = "";
  const spans = words.map((word) => {
    const span = document.createElement("span");
    span.className = "w";
    span.textContent = word;
    block.append(span, " ");
    return span;
  });

  if (reduceMotion) return;

  onScroll(() => {
    const box = block.getBoundingClientRect();
    const height = window.innerHeight;
    const progress = (height * 0.85 - box.top) / (box.height + height * 0.3);
    const lit = Math.round(Math.min(1, Math.max(0, progress)) * spans.length);
    spans.forEach((span, i) => span.classList.toggle("is-lit", i < lit));
  });
}

// ---------- The four points' signs move only while they are on screen ----------

function features() {
  const row = document.querySelector("[data-features]");
  if (!row) return;
  whileVisible(
    row,
    () => row.classList.add("is-playing"),
    () => row.classList.remove("is-playing"),
  );
}

// ---------- Numbers that land like the reels of a lock ----------
// Each Persian digit becomes a reel of ۰..۹ twice over; on screen, it spins once and stops on
// its digit. Screen readers get the plain number.

function slots() {
  const numbers = document.querySelectorAll("[data-slot]");
  if (!numbers.length) return;

  const reels = [];
  for (const number of numbers) {
    const text = number.textContent;
    number.textContent = "";

    const spoken = document.createElement("span");
    spoken.className = "sr-only";
    spoken.textContent = text;

    const shown = document.createElement("span");
    shown.setAttribute("aria-hidden", "true");

    let index = 0;
    for (const char of text) {
      const digit = persianDigits.indexOf(char);
      if (digit === -1) {
        shown.append(char);
        continue;
      }

      const reel = document.createElement("span");
      reel.className = "reel";
      const strip = document.createElement("span");
      strip.className = "reel__strip";
      for (let i = 0; i < 20; i++) {
        const face = document.createElement("span");
        face.textContent = persianDigits[i % 10];
        strip.append(face);
      }
      strip.style.transitionDelay = `${index * 140}ms`;
      reel.append(strip);
      shown.append(reel);

      reels.push({ strip, stop: digit + 10, number });
      index++;
    }

    number.append(spoken, shown);
  }

  function land(number) {
    for (const reel of reels) {
      if (reel.number === number) reel.strip.style.transform = `translateY(${-1.1 * reel.stop}em)`;
    }
  }

  if (reduceMotion || !("IntersectionObserver" in window)) {
    numbers.forEach(land);
    return;
  }

  const observer = new IntersectionObserver(
    (entries) => {
      for (const entry of entries) {
        if (!entry.isIntersecting) continue;
        land(entry.target);
        observer.unobserve(entry.target);
      }
    },
    { threshold: 0.6 },
  );
  numbers.forEach((number) => observer.observe(number));
}

// ---------- The prices ----------
// The price of a session comes from the panel's settings through the API (roadmap 17.1), so a
// change there is on the page at once: at every opening and at every return to it. Every
// [data-price-of] holds a number of sessions and gets what they cost; the lines that show money
// stay hidden until then, and for good when there is no answer or no price is set.

const toman = (amount) => `${Number(amount).toLocaleString("fa-IR")} تومان`;

function prices() {
  const part = document.querySelector("[data-prices]");
  if (!part || !window.fetch) return;

  const missingLine = part.querySelector("[data-price-missing]");
  let shown = false;

  // A price already on the page stays when a later question gets no answer.
  const missing = () => {
    if (missingLine && !shown) missingLine.hidden = false;
  };

  // Never from the browser's own copy: the panel's price is the page's at once.
  const ask = () =>
    fetch("/api/site/prices", { headers: { Accept: "application/json" }, cache: "no-store" })
      .then((response) => (response.ok ? response.json() : null))
      .then((answer) => {
        const session = Number(answer?.sessionPrice);
        if (!(session > 0)) return missing();
        shown = true;
        for (const place of part.querySelectorAll("[data-price-of]")) {
          place.textContent = toman(session * Number(place.dataset.priceOf));
        }
        for (const line of part.querySelectorAll("[data-price-line]")) line.hidden = false;
        if (missingLine) missingLine.hidden = true;
      })
      .catch(missing);

  ask();
  // A page left open in a tab asks again when its reader comes back to it.
  document.addEventListener("visibilitychange", () => {
    if (document.visibilityState === "visible") ask();
  });
}

// ---------- The shop's newest products ----------
// From the API too (roadmap 16.4): the online shop's newest six
// products take the place of the six shelves, each a link to its page under /shop/. The page does
// not wait for them and does not need them: with the API down, or the shop empty, the shelves stay.
// Names are written as text, never as HTML: they are typed by the shop admin.

function shop() {
  const section = document.querySelector("[data-shop]");
  const goods = section?.querySelector("[data-shop-goods]");
  if (!goods || !window.fetch) return;

  function element(tag, className, text) {
    const node = document.createElement(tag);
    node.className = className;
    if (text !== undefined) node.textContent = text;
    return node;
  }

  function good(product) {
    const item = element("li", product.inStock ? "good" : "good is-out");
    const link = document.createElement("a");
    link.href = `/shop/product/${encodeURIComponent(product.id)}`;

    const photo = element("div", "good__photo");
    if (product.mainPhotoId) {
      const img = document.createElement("img");
      img.src = `/api/site/shop/photos/${encodeURIComponent(product.mainPhotoId)}/small`;
      img.alt = "";
      img.loading = "lazy";
      photo.append(img);
    } else {
      const logo = element("span", "logo");
      logo.setAttribute("aria-hidden", "true");
      photo.append(logo);
    }
    if (!product.inStock) photo.append(element("span", "good__out", "ناموجود"));

    // The lowest price, with «از» when the product's variants differ; its page lists them all.
    const price = Number(product.minPrice) === Number(product.maxPrice) ? "" : "از ";
    const text = element("div", "good__text");
    text.append(
      element("h3", "good__name", product.name),
      element("p", "good__price", price + toman(product.minPrice)),
    );

    link.append(photo, text);
    item.append(link);
    return item;
  }

  fetch("/api/site/shop/showcase", { headers: { Accept: "application/json" } })
    .then((response) => (response.ok ? response.json() : null))
    .then((showcase) => {
      const products = Array.isArray(showcase?.products) ? showcase.products.slice(0, 6) : [];
      if (!products.length) return;
      goods.append(...products.map(good));
      section.querySelector("[data-shop-shelves]").hidden = true;
      goods.hidden = false;
      section.querySelector("[data-shop-more]").hidden = false;
    })
    .catch(() => {}); // No answer: the shelves stay.
}

// ---------- The hall as a walk, driven by the scroll ----------
// The walk from the door, as straight legs with rounded corners; it never crosses itself.
// A third number marks a stop: the index of its name in .tour__names (and of its photo, its
// tick, the plan's data-steps and the spot's data-step). The other points are bends.

const walk = [
  [24, 195, 0], // the door
  [100, 195],
  [100, 238, 1], // massage
  [215, 238],
  [215, 140, 2], // barber
  [240, 140],
  [240, 183],
  [330, 183, 3], // cafe, past the inner door
  [330, 160, 4], // shop
  [388, 160],
  [388, 64, 5], // body analysis
  [388, 30, 6], // lockers
  [404, 30],
  [404, 165],
  [470, 165, 7], // cardio
  [470, 316],
  [560, 316, 8], // bodybuilding, its two spots
  [655, 316],
  [655, 100],
  [775, 100, 9],
  [995, 100],
  [995, 180, 10], // the figure stage, on the wall
  [890, 180],
  [890, 269, 11], // calisthenics, the upper half of the old CrossFit room
  [890, 355, 12], // crossfit, the lower half
];

const lerp = (a, b, t) => a + (b - a) * t;
const clamp01 = (t) => Math.min(Math.max(t, 0), 1);
const smoothstep = (t) => t * t * (3 - 2 * t);

// Straight legs through the points, each corner rounded with a radius of up to `radius`.
function roundedPath(points, radius = 14) {
  let d = `M${points[0][0]} ${points[0][1]}`;
  for (let i = 1; i < points.length - 1; i++) {
    const [a, p, b] = [points[i - 1], points[i], points[i + 1]];
    const legIn = Math.hypot(p[0] - a[0], p[1] - a[1]);
    const legOut = Math.hypot(b[0] - p[0], b[1] - p[1]);
    const r = Math.min(radius, legIn / 2, legOut / 2);
    const from = [p[0] - ((p[0] - a[0]) / legIn) * r, p[1] - ((p[1] - a[1]) / legIn) * r];
    const to = [p[0] + ((b[0] - p[0]) / legOut) * r, p[1] + ((b[1] - p[1]) / legOut) * r];
    d += ` L${from[0]} ${from[1]} Q${p[0]} ${p[1]} ${to[0]} ${to[1]}`;
  }
  const end = points[points.length - 1];
  return `${d} L${end[0]} ${end[1]}`;
}

function tour() {
  const tour = document.querySelector("[data-tour]");
  if (!tour) return;
  const stage = tour.querySelector(".tour__stage");
  const route = tour.querySelector("[data-route]");
  const walker = tour.querySelector("[data-walker]");
  const count = tour.querySelector("[data-tour-count]");
  const photos = [...tour.querySelectorAll(".tour__photo")];
  const names = [...tour.querySelectorAll(".tour__names > li")];
  const ticks = [...tour.querySelectorAll(".tour__ticks button")];
  const zones = [...tour.querySelectorAll("[data-steps]")];
  const stepsOf = (zone) => zone.dataset.steps.split(" ").map(Number);
  const spots = [...tour.querySelectorAll("[data-step]")];
  const plan = tour.querySelector(".tour__map");
  const last = walk.filter((point) => point[2] !== undefined).length - 1;

  // The line, and how far along it each stop lies: the length of the line up to that stop.
  const along = [0];
  walk.forEach((point, k) => {
    if (k === 0 || point[2] === undefined) return;
    route.setAttribute("d", roundedPath(walk.slice(0, k + 1)));
    along.push(route.getTotalLength());
  });
  const d = roundedPath(walk);
  route.setAttribute("d", d);
  tour.querySelector("[data-route-track]").setAttribute("d", d);
  const length = route.getTotalLength();
  route.style.strokeDasharray = `${length} ${length}`;

  let shown = -1;
  function show(index) {
    if (index === shown) return;
    shown = index;
    const mark = (el, i) => {
      el.classList.toggle("is-active", i === index);
      el.classList.toggle("is-past", i < index);
    };
    photos.forEach(mark);
    names.forEach(mark);
    ticks.forEach((tick, i) => {
      mark(tick, i);
      if (i === index) tick.setAttribute("aria-current", "step");
      else tick.removeAttribute("aria-current");
    });
    zones.forEach((zone) => {
      const steps = stepsOf(zone);
      zone.classList.toggle("is-active", steps.includes(index));
      zone.classList.toggle("is-past", Math.max(...steps) < index);
    });
    spots.forEach((spot) => mark(spot, Number(spot.dataset.step)));
    count.textContent = twoDigits(index);
  }

  const travel = () => tour.offsetHeight - stage.offsetHeight;

  function update() {
    const progress = clamp01(-tour.getBoundingClientRect().top / travel()) * last;
    const i = Math.min(Math.floor(progress), last - 1);
    const f = progress - i;
    // The walker rests at each stop for the first and last quarter of the way between two.
    const t = smoothstep(clamp01((f - 0.25) / 0.5));

    const distance = lerp(along[i], along[i + 1], t);
    route.style.strokeDashoffset = length - distance;
    const p = route.getPointAtLength(distance);
    walker.setAttribute("transform", `translate(${p.x} ${p.y}) scale(1.6)`);

    stage.classList.toggle("is-walking", progress > 0.05);
    show(f < 0.5 ? i : i + 1);
  }

  // A room on the plan or a tick under it scrolls the page to that stop.
  function go(index) {
    const top = window.scrollY + tour.getBoundingClientRect().top + (index / last) * travel();
    window.scrollTo({ top, behavior: reduceMotion ? "auto" : "smooth" });
  }
  ticks.forEach((tick, i) => tick.addEventListener("click", () => go(i)));

  // A room with several stops goes to the spot nearest the click; from the keyboard, each
  // Enter goes to the room's next spot.
  function nearestStep(steps, e) {
    const at = new DOMPoint(e.clientX, e.clientY).matrixTransform(plan.getScreenCTM().inverse());
    const distance = (step) => {
      const spot = spots.find((s) => Number(s.dataset.step) === step);
      return Math.hypot(spot.cx.baseVal.value - at.x, spot.cy.baseVal.value - at.y);
    };
    return steps.reduce((best, step) => (distance(step) < distance(best) ? step : best));
  }
  zones.forEach((zone) => {
    const steps = stepsOf(zone);
    zone.addEventListener("click", (e) => go(steps.length > 1 ? nearestStep(steps, e) : steps[0]));
    zone.addEventListener("keydown", (e) => {
      if (e.key !== "Enter" && e.key !== " ") return;
      e.preventDefault();
      const here = steps.indexOf(shown);
      go(steps[(here + 1) % steps.length]);
    });
  });

  tour.classList.add("is-live");
  onScroll(update);
  window.addEventListener("resize", update);
}

// ---------- The trainers: a deck of cards on a stage ----------
// The card in front is the chosen one; a tap on it turns it over, a tap on a card beside it
// brings that one to the front. Arrows, the keyboard and a swipe go round the deck.
// The cards in the page are what it shows without an answer; the panel's trainers take their place.

function coaches() {
  const section = document.querySelector("[data-coaches]");
  if (!section) return;
  const deck = section.querySelector(".coaches__deck");
  const next = section.querySelector("[data-coach-next]");
  const previous = section.querySelector("[data-coach-prev]");
  let cards = [];
  let current = 0;

  function place() {
    const n = cards.length;
    cards.forEach((card, i) => {
      let offset = (i - current + n) % n;
      if (offset > n / 2) offset -= n; // the short way round: one side or the other
      // Two trainers are as far either way: the first stands on the right of the second.
      if (offset === n / 2 && i < current) offset = -offset;
      card.style.setProperty("--o", offset);
      card.style.setProperty("--a", Math.abs(offset));
      card.classList.toggle("is-active", offset === 0);
      if (offset !== 0) card.classList.remove("is-flipped");
    });
  }

  function go(index) {
    current = (index + cards.length) % cards.length;
    place();
  }

  let swiped = false;
  function wire(card) {
    card.addEventListener("click", (e) => {
      // The «انتخاب این مربی» link on the back leaves the page; the card does not flip under it.
      if (e.target.closest("a")) return;
      if (swiped) return;
      const i = cards.indexOf(card);
      if (i === current) card.classList.toggle("is-flipped");
      else go(i);
    });
    card.addEventListener("keydown", (e) => {
      if (e.key !== "Enter" && e.key !== " ") return;
      if (e.target.closest("a")) return; // Enter on the link follows it
      e.preventDefault();
      card.click();
    });
    tilt(card);
  }

  // The card in front tilts toward the pointer and the light slides over its metal.
  function tilt(card) {
    if (reduceMotion || !window.matchMedia("(hover: hover)").matches) return;
    card.addEventListener("pointermove", (e) => {
      if (!card.classList.contains("is-active")) return;
      const box = card.getBoundingClientRect();
      const x = (e.clientX - box.left) / box.width;
      const y = (e.clientY - box.top) / box.height;
      card.style.setProperty("--ty", `${(x - 0.5) * 16}deg`);
      card.style.setProperty("--tx", `${(0.5 - y) * 12}deg`);
      card.style.setProperty("--sx", `${x * 100}%`);
      card.style.setProperty("--sy", `${y * 100}%`);
      card.classList.add("is-tilting");
    });
    card.addEventListener("pointerleave", () => {
      card.style.setProperty("--ty", "0deg");
      card.style.setProperty("--tx", "0deg");
      card.classList.remove("is-tilting");
    });
  }

  /** These cards are the deck now, the one numbered `front` before the others. */
  function show(deckCards, front) {
    cards = deckCards;
    cards.forEach(wire);
    next.hidden = previous.hidden = cards.length < 2;
    go(front);
  }

  // Right to left: the next trainer is on the left.
  next.addEventListener("click", () => go(current + 1));
  previous.addEventListener("click", () => go(current - 1));
  section.addEventListener("keydown", (e) => {
    if (e.key === "ArrowLeft") go(current + 1);
    if (e.key === "ArrowRight") go(current - 1);
  });

  let startX = null;
  deck.addEventListener("pointerdown", (e) => {
    startX = e.clientX;
    swiped = false;
  });
  deck.addEventListener("pointerup", (e) => {
    if (startX === null) return;
    const dx = e.clientX - startX;
    startX = null;
    if (Math.abs(dx) < 40) return;
    swiped = true; // the click that follows this swipe is not a tap
    go(current + (dx > 0 ? 1 : -1));
  });

  show([...deck.querySelectorAll("[data-coach]")], 0);

  panelTrainers((trainers) => {
    // Whoever the visitor was looking at stays in front.
    const front = trainers.findIndex((t) => t.trainerId === cards[current].dataset.trainer);
    const made = trainers.map(trainerCard);
    deck.replaceChildren(...made);
    show(made, Math.max(front, 0));
  });
}

// ---------- The trainers: what the panel says of them ----------
// «مربیان» of the panel through the API (roadmap 14.1), as the prices: asked at every opening and at
// every return to the page. Without an answer, or with nobody to show, the page keeps its cards.

function panelTrainers(show) {
  if (!window.fetch) return;
  let shown = "";

  const ask = () =>
    fetch("/api/site/trainers", { headers: { Accept: "application/json" }, cache: "no-store" })
      .then((response) => (response.ok ? response.text() : ""))
      .then((answer) => {
        // The same answer again: a card someone is reading is not turned back.
        if (answer === "" || answer === shown) return;
        const trainers = JSON.parse(answer);
        if (trainers.length === 0) return;
        shown = answer;
        show(trainers);
      })
      .catch(() => {});

  ask();
  document.addEventListener("visibilitychange", () => {
    if (document.visibilityState === "visible") ask();
  });
}

/** An element with a class and, as text and never as HTML, what the Owner typed. */
function make(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

/** A `<dl>` of the rows that have something to say; `null` when none has. */
function rows(className, entries) {
  const filled = entries.filter(([, values]) => values.length > 0);
  if (filled.length === 0) return null;

  const list = make("dl", className);
  for (const [label, values] of filled) {
    const row = make("div");
    row.append(make("dt", "", label), ...values.map((value) => make("dd", "", value)));
    list.append(row);
  }
  return list;
}

/** One trainer's card, the same as those in the page; what is empty is left out (§15). */
function trainerCard(trainer, index) {
  const card = make("article", "coach");
  card.tabIndex = 0;
  card.setAttribute("aria-label", trainer.fullName);
  card.dataset.coach = "";
  card.dataset.trainer = trainer.trainerId;

  const photo = make("figure", "coach__photo");
  const img = make("img");
  img.alt = "";
  img.loading = "lazy";
  img.width = trainer.photo.width;
  img.height = trainer.photo.height;
  img.src = `/api/site/coaching/trainers/photos/${encodeURIComponent(trainer.photo.id)}/large`;
  photo.append(img);

  const front = make("div", "coach__face coach__front");
  front.append(
    photo,
    make("p", "coach__num", twoDigits(index + 1)),
    make("h3", "coach__name", trainer.fullName),
  );
  if (trainer.title) front.append(make("p", "coach__role", trainer.title));
  if (trainer.specialty) {
    const firstLine = trainer.specialty.split("\n")[0];
    front.append(make("p", "coach__role coach__role--short", `تخصص: ${firstLine}`));
  }
  const stats = rows("coach__stats", [
    ["سال سابقه", trainer.experienceYears ? [toPersian(trainer.experienceYears)] : []],
    ["شاگرد فعال", trainer.activeStudents > 0 ? [toPersian(trainer.activeStudents)] : []],
  ]);
  if (stats) front.append(stats);
  const sheen = make("span", "coach__sheen");
  sheen.setAttribute("aria-hidden", "true");
  front.append(sheen);

  const back = make("div", "coach__face coach__back");
  const about = rows("coach__about", [
    ["تخصص", trainer.specialty ? [trainer.specialty] : []],
    ["مدرک‌ها", trainer.certificates ? [trainer.certificates] : []],
    ["حضور در باشگاه", weekHours(trainer.hours)],
  ]);
  if (about) back.append(about);
  // This trainer's own page in the app (Caddy's /app/trainers/{id}), signing in or up first.
  const choose = make("a", "btn btn--bronze btn--small coach__choose", "انتخاب این مربی");
  choose.href = `/app/trainers/${encodeURIComponent(trainer.trainerId)}`;
  back.append(choose);

  const both = make("div", "coach__card");
  both.append(front, back);
  card.append(both);
  return card;
}

const dayNames = {
  Saturday: "شنبه",
  Sunday: "یکشنبه",
  Monday: "دوشنبه",
  Tuesday: "سه‌شنبه",
  Wednesday: "چهارشنبه",
  Thursday: "پنجشنبه",
  Friday: "جمعه",
};

/** Days the gym speaks of by one name, in the week's order. */
const daySets = {
  "Saturday Monday Wednesday": "روزهای زوج",
  "Sunday Tuesday Thursday": "روزهای فرد",
  "Saturday Sunday Monday Tuesday Wednesday Thursday": "شنبه تا پنجشنبه",
  "Saturday Sunday Monday Tuesday Wednesday Thursday Friday": "هر روز",
};

/** «شنبه، دوشنبه و پنجشنبه». By hand: an older iPhone has no Intl.ListFormat. */
const listed = (words) =>
  words.length < 2
    ? words.join("")
    : `${words.slice(0, -1).join("، ")} و ${words[words.length - 1]}`;

/** «روزهای زوج: ۱۰ تا ۱۲ و ۱۷ تا ۲۰»: a line for the days that have the same hours. */
function weekHours(hours) {
  const daysOf = new Map();
  for (const { day, stretches } of hours) {
    const times = listed(stretches.map(({ start, end }) => `${clock(start)} تا ${clock(end)}`));
    daysOf.set(times, [...(daysOf.get(times) ?? []), day]);
  }
  return [...daysOf].map(
    ([times, days]) =>
      `${daySets[days.join(" ")] ?? listed(days.map((day) => dayNames[day]))}: ${times}`,
  );
}

/** "17:00:00" is «۱۷» and "21:30:00" is «۲۱:۳۰». */
function clock(time) {
  const [hour, minute] = time.split(":");
  return toPersian(minute === "00" ? Number(hour) : `${Number(hour)}:${minute}`);
}

// ---------- Photo counter on the phone's swipeable gallery ----------

function galleryCounter() {
  const gallery = document.querySelector("[data-gallery]");
  const counter = document.querySelector("[data-gallery-index]");
  if (!gallery || !counter || !("IntersectionObserver" in window)) return;

  const items = [...gallery.children];
  const observer = new IntersectionObserver(
    (entries) => {
      for (const entry of entries) {
        if (entry.isIntersecting) counter.textContent = twoDigits(items.indexOf(entry.target) + 1);
      }
    },
    { root: gallery, threshold: 0.6 },
  );
  items.forEach((item) => observer.observe(item));
}

// ---------- The streets around the gym, in 3D ----------
// Traced from Neshan on 2026-10-25, in that screenshot's pixels: x runs east, y south. The
// streets near the gym are the real ones; the houses, and the streets past the traced ones, are
// filler that fades out at the edges. Drawn in isometric view from the south-east, so the gym's
// door on ۱۸ متری فرهنگیان faces the reader.

const town = {
  edge: [-320, -320, 1700, 1260],
  // North–south streets as x from–to, east–west ones as y from–to. Lit: on the way to the door;
  // the name is written on the street at `label` along it.
  northSouth: [
    { from: -159, to: -141 },
    { from: 148, to: 168 }, // ۱۸ متری شرقی دانشگاه
    { from: 1118, to: 1146, lit: true, name: "عصر انقلاب", label: 520 },
    { from: 1471, to: 1489 },
  ],
  eastWest: [
    { from: -159, to: -141 },
    { from: 112, to: 140, name: "شهید کاظمی", label: 820 },
    { from: 613, to: 647, lit: true, name: "۱۸ متری فرهنگیان", label: 920 },
    { from: 760, to: 784 }, // ده متری چهارم راه و ترابری
    { from: 990, to: 1008 },
  ],
  // Streets that end before the next one, as [x0, y0, x1, y1]
  deadEnds: [
    [625, -141, 637, 112], // خرداد
    [168, 510, 458, 524],
  ],
  // The sports complex the gym stands in, its houses along the west side
  complex: [440, 148, 1110, 606],
  // The gym: a shed, its ridge running north–south and its door on the south wall
  gym: { x0: 685, y0: 457, x1: 770, y1: 585, wall: 44, ridge: 66, door: 28 },
};

function townMap() {
  const svg = document.querySelector(".town");
  const layer = svg?.querySelector("[data-town]");
  if (!layer) return;

  const cos30 = Math.cos(Math.PI / 6);
  const round = (n) => Math.round(n * 10) / 10;
  const at = (x, y, z = 0) => [round((x - y) * cos30), round((x + y) / 2 - z)];
  const points = (...corners) => corners.map((c) => at(...c).join(",")).join(" ");
  const noise = (n) => {
    const s = Math.sin(n * 127.1) * 43758.5453;
    return s - Math.floor(s);
  };

  function add(parent, tag, attributes) {
    const element = document.createElementNS("http://www.w3.org/2000/svg", tag);
    for (const [name, value] of Object.entries(attributes)) element.setAttribute(name, value);
    parent.append(element);
    return element;
  }

  // The view: halfway between the gym's ridge and the corner of the two lit streets, so the
  // gym and عصر انقلاب are both clear of the faded edges
  const { gym } = town;
  const middle = [(gym.x0 + gym.x1) / 2, (gym.y0 + gym.y1) / 2];
  const avenue = town.northSouth.find((s) => s.lit);
  const street = town.eastWest.find((s) => s.lit);
  const ax = (avenue.from + avenue.to) / 2;
  const sy = (street.from + street.to) / 2;
  const ridge = at(...middle, gym.ridge);
  const corner = at(ax, sy);
  const [cx, cy] = [(ridge[0] + corner[0]) / 2, (ridge[1] + corner[1]) / 2];
  const view = { x: cx - 600, y: cy - 400, width: 1200, height: 790 };
  svg.setAttribute("viewBox", `${view.x} ${view.y} ${view.width} ${view.height}`);
  const door = at(middle[0], gym.y1);
  const lit = svg.querySelector("#town-lit");
  lit.setAttribute("cx", door[0]);
  lit.setAttribute("cy", door[1]);

  const flat = ([x0, y0, x1, y1]) => points([x0, y0], [x1, y0], [x1, y1], [x0, y1]);
  const [left, top, right, bottom] = town.edge;
  add(layer, "polygon", { class: "town__ground", points: flat(town.edge) });

  // Streets, the lit ones last so they sit over the crossings
  const streets = [
    ...town.northSouth.map((s) => ({ ...s, rect: [s.from, top, s.to, bottom] })),
    ...town.eastWest.map((s) => ({ ...s, rect: [left, s.from, right, s.to] })),
    ...town.deadEnds.map((rect) => ({ rect })),
  ].sort((a, b) => Number(Boolean(a.lit)) - Number(Boolean(b.lit)));
  for (const road of streets) {
    const kind = road.lit ? "town__road town__road--lit" : "town__road";
    add(layer, "polygon", { class: kind, points: flat(road.rect) });
  }
  add(layer, "polygon", { class: "town__park", points: flat(town.complex) });

  // The way in: down عصر انقلاب or along فرهنگیان, then up to the door
  const routes = [
    [at(ax, top), at(ax, sy), at(middle[0], sy), door],
    [at(left, sy), at(middle[0], sy), door],
  ];
  for (const route of routes) {
    const d = roundedPath(route, 40);
    add(layer, "path", { class: "town__beam", d });
    add(layer, "path", { class: "town__flow", d, pathLength: 100 });
  }
  add(layer, "ellipse", {
    cx: door[0],
    cy: door[1] + 6,
    rx: 70,
    ry: 35,
    fill: "url(#town-glow)",
  });

  // The blocks between the streets, each cut into houses. The ones behind the complex are drawn
  // before it and the ones in front after, so nothing in front is hidden.
  const lines = (list, from, to) => [from, ...list.flatMap((s) => [s.from, s.to]), to];
  const xs = lines(town.northSouth, left, right);
  const ys = lines(town.eastWest, top, bottom);
  const [px0, py0, px1, py1] = town.complex;
  const behind = [];
  const before = [];
  for (let i = 0; i < xs.length; i += 2) {
    for (let j = 0; j < ys.length; j += 2) {
      let block = [xs[i], ys[j], xs[i + 1], ys[j + 1]];
      if (block[0] < px0 && block[2] > px1 && block[1] < py0 && block[3] > py1) {
        block = [block[0], block[1], px0, block[3]];
      }
      for (const piece of cut(block)) {
        for (const house of houses(piece, i * 31 + j * 17)) {
          (house[2] <= px1 && house[3] <= py1 ? behind : before).push(house);
        }
      }
    }
  }

  // A block split in two where a dead end runs right across it
  function cut([x0, y0, x1, y1]) {
    for (const [dx0, dy0, dx1, dy1] of town.deadEnds) {
      if (dy0 <= y0 && dy1 >= y1 && dx0 > x0 && dx1 < x1) {
        return [...cut([x0, y0, dx0, y1]), ...cut([dx1, y0, x1, y1])];
      }
      if (dx0 <= x0 && dx1 >= x1 && dy0 > y0 && dy1 < y1) {
        return [...cut([x0, y0, x1, dy0]), ...cut([x0, dy1, x1, y1])];
      }
    }
    return [[x0, y0, x1, y1]];
  }

  // Houses about 110 long along the block's long side, two rows in a deep block, back from the
  // street; low, so none hides the gym. Those off the picture are skipped.
  function houses([x0, y0, x1, y1], seed) {
    const inset = 8;
    const gap = 10;
    [x0, y0, x1, y1] = [x0 + inset, y0 + inset, x1 - inset, y1 - inset];
    const wide = x1 - x0 >= y1 - y0;
    const long = wide ? x1 - x0 : y1 - y0;
    const deep = wide ? y1 - y0 : x1 - x0;
    const count = Math.max(1, Math.round(long / 110));
    const rows = deep > 150 ? 2 : 1;
    const step = (long + gap) / count;
    const row = (deep + gap) / rows;
    const result = [];
    for (let n = 0; n < count; n++) {
      for (let r = 0; r < rows; r++) {
        const a = n * step;
        const b = r * row;
        const house = wide
          ? [x0 + a, y0 + b, x0 + a + step - gap, y0 + b + row - gap]
          : [x0 + b, y0 + a, x0 + b + row - gap, y0 + a + step - gap];
        house.push(8 + 14 * noise(seed + n * 7 + r * 13));
        if (onPicture(house)) result.push(house);
      }
    }
    return result;
  }

  function onPicture([x0, y0, x1, y1, h]) {
    const sx = [at(x0, y1)[0], at(x1, y0)[0]];
    const sy = [at(x0, y0, h)[1], at(x1, y1)[1]];
    return (
      sx[1] > view.x &&
      sx[0] < view.x + view.width &&
      sy[1] > view.y &&
      sy[0] < view.y + view.height
    );
  }

  // Front corner furthest back first: houses never overlap, so that is enough
  const byDepth = (a, b) => a[2] + a[3] - (b[2] + b[3]);
  const solids = add(layer, "g", {});
  behind.sort(byDepth).forEach((house) => box(solids, house));

  // Trees in the complex, kept off the gym and the yard before its door. Those west or north of
  // the gym stand behind it, the others in front.
  const trees = [];
  for (let x = px0 + 30; x < px1 - 10; x += 44) {
    for (let y = py0 + 24; y < py1 - 10; y += 44) {
      const seed = x * 3 + y;
      if (noise(seed) < 0.45) continue;
      const tree = [x + 28 * (noise(seed + 1) - 0.5), y + 28 * (noise(seed + 2) - 0.5)];
      const near =
        tree[0] > gym.x0 - 26 && tree[0] < gym.x1 + 26 && tree[1] > gym.y0 - 26 && tree[1] < py1;
      if (!near) trees.push(tree);
    }
  }
  const behindGym = ([x, y]) => x < gym.x1 && y < gym.y1;
  const treeDepth = (a, b) => a[0] + a[1] - (b[0] + b[1]);
  trees.filter(behindGym).sort(treeDepth).forEach(tree);
  shed();
  trees
    .filter((t) => !behindGym(t))
    .sort(treeDepth)
    .forEach(tree);

  before.sort(byDepth).forEach((house) => box(solids, house));

  // The names, lying on the street: along x the text runs south-east, along y north-east. Drawn
  // over the houses, so the roofs in front never hide them.
  for (const s of town.eastWest.filter((s) => s.name)) {
    const [x, y] = at(s.label, (s.from + s.to) / 2 + 5);
    label(s, `matrix(${cos30} 0.5 ${-cos30} 0.5 ${x} ${y})`);
  }
  for (const s of town.northSouth.filter((s) => s.name)) {
    const [x, y] = at((s.from + s.to) / 2 + 5, s.label);
    label(s, `matrix(${cos30} -0.5 ${cos30} 0.5 ${x} ${y})`);
  }
  function label(s, transform) {
    const kind = s.lit ? "town__label town__label--lit" : "town__label";
    add(layer, "text", { class: kind, transform }).textContent = s.name;
  }

  function box(parent, [x0, y0, x1, y1, h]) {
    add(parent, "polygon", {
      class: "town__south",
      points: points([x0, y1, 0], [x1, y1, 0], [x1, y1, h], [x0, y1, h]),
    });
    add(parent, "polygon", {
      class: "town__east",
      points: points([x1, y0, 0], [x1, y1, 0], [x1, y1, h], [x1, y0, h]),
    });
    add(parent, "polygon", {
      class: "town__top",
      points: points([x0, y0, h], [x1, y0, h], [x1, y1, h], [x0, y1, h]),
    });
  }

  function tree([x, y]) {
    const [bx, by] = at(x, y);
    const [tx, ty] = at(x, y, 12);
    add(solids, "line", { class: "town__trunk", x1: bx, y1: by, x2: tx, y2: ty });
    add(solids, "circle", { class: "town__tree", cx: tx, cy: ty - 3, r: 8 });
  }

  function shed() {
    const { x0, y0, x1, y1, wall, ridge } = gym;
    const xm = middle[0];
    const g = add(solids, "g", { class: "town__rise" });
    add(g, "polygon", {
      class: "town__gym-roof",
      points: points([x0, y0, wall], [xm, y0, ridge], [xm, y1, ridge], [x0, y1, wall]),
    });
    add(g, "polygon", {
      class: "town__gym-roof town__gym-roof--east",
      points: points([xm, y0, ridge], [x1, y0, wall], [x1, y1, wall], [xm, y1, ridge]),
    });
    add(g, "polygon", {
      class: "town__gym-side",
      points: points([x1, y0, 0], [x1, y1, 0], [x1, y1, wall], [x1, y0, wall]),
    });
    add(g, "polygon", {
      class: "town__gym-front",
      points: points([x0, y1, 0], [x1, y1, 0], [x1, y1, wall], [xm, y1, ridge], [x0, y1, wall]),
    });

    // The sheets: down the side wall, across both slopes, up the front under the gable
    const line = (a, b) => `M${at(...a)}L${at(...b)}`;
    let sheets = "";
    for (let y = y0 + 8; y < y1; y += 8) {
      sheets += line([x1, y, 0], [x1, y, wall]);
      sheets += line([x0, y, wall], [xm, y, ridge]) + line([xm, y, ridge], [x1, y, wall]);
    }
    const half = (x1 - x0) / 2;
    for (let x = x0 + 7; x < x1; x += 7) {
      const height = wall + (ridge - wall) * (1 - Math.abs(x - xm) / half);
      sheets += line([x, y1, 0], [x, y1, height]);
    }
    add(g, "path", { class: "town__sheets", d: sheets });
    add(g, "path", { class: "town__ridge", d: line([xm, y0, ridge], [xm, y1, ridge]) });

    // The shutter door, lit from inside
    const [d0, d1] = [xm - 14, xm + 14];
    add(g, "polygon", {
      class: "town__door",
      points: points([d0, y1, 0], [d1, y1, 0], [d1, y1, gym.door], [d0, y1, gym.door]),
    });
    let shutter = "";
    for (let z = 4; z < gym.door; z += 4) shutter += line([d0, y1, z], [d1, y1, z]);
    add(g, "path", { class: "town__shutter", d: shutter });
  }

  const [pinX, pinY] = at(...middle, gym.ridge + 8);
  svg.querySelector("[data-town-pin]").setAttribute("transform", `translate(${pinX} ${pinY})`);
}

// ---------- The top bar turns solid once the page moves ----------

function topbar() {
  const bar = document.querySelector(".topbar");
  if (!bar) return;
  onScroll(() => bar.classList.toggle("is-scrolled", window.scrollY > 40));
  menu(bar);
}

// ---------- The phone's menu: the three-line button opens and closes it ----------
// A link, the button again, a tap beside the drawer or Escape closes it. While it is open the
// page under it stays put.

function menu(bar) {
  const button = bar.querySelector("[data-menu-button]");
  const nav = bar.querySelector(".topnav");
  if (!button || !nav) return;

  function toggle(open) {
    bar.classList.toggle("is-open", open);
    document.documentElement.classList.toggle("menu-open", open);
    button.setAttribute("aria-expanded", String(open));
    button.setAttribute("aria-label", open ? "بستن منو" : "منو");
  }

  button.addEventListener("click", () => toggle(!bar.classList.contains("is-open")));
  nav.addEventListener("click", (e) => {
    if (e.target.closest("a")) toggle(false);
  });
  bar.querySelector("[data-menu-shade]")?.addEventListener("click", () => toggle(false));
  document.addEventListener("keydown", (e) => {
    if (e.key === "Escape" && bar.classList.contains("is-open")) {
      toggle(false);
      button.focus();
    }
  });
  // Turned to a computer's width while open: nothing is left to close it
  window.matchMedia("(min-width: 900px)").addEventListener("change", () => toggle(false));
}

// ---------- The phone's bottom bar appears once the hero is behind ----------

function dock() {
  const bar = document.querySelector("[data-dock]");
  const hero = document.querySelector("[data-hero]");
  if (!bar || !hero) return;
  new IntersectionObserver(([entry]) => bar.classList.toggle("is-on", !entry.isIntersecting), {
    threshold: 0.1,
  }).observe(hero);
}

// ---------- The eNamad's mark: its white plate comes with the picture ----------
// The picture is on the eNamad's own host and may be late or missing (they say up to a day after
// the mark is put on a site); without this an empty white square would stand in its place.

function enamad() {
  const mark = document.querySelector("[data-enamad]");
  if (!mark) return;
  const img = mark.querySelector("img");
  const show = () => mark.classList.toggle("is-in", img.naturalWidth > 0);
  img.addEventListener("load", show);
  if (img.complete) show();
}
