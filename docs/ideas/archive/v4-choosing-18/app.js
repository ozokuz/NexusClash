"use strict";

const factions = window.FACTIONS;
const byId = new Map(factions.map((f) => [f.id, f]));
const main = document.getElementById("main");
const statusLine = document.getElementById("status");
const TARGET = 18;
const STORE = "nexusclash-kept-factions";
const DECIDED = new Set(["clankers", "elarans"]);
const FILTERS = {
  all: ["All", () => true],
  kept: ["Kept", (f) => DECIDED.has(f.id) || kept.has(f.id)],
  starred: ["Suggested 18", (f) => f.starred],
  low: ["Easiest to build", (f) => f.tech === "Low"],
};

let filter = "all";
let wallScroll = 0;
const RENAMED = { sylvaen: "sylvaren" };
let kept = loadKept();

function loadKept() {
  try {
    const saved = JSON.parse(localStorage.getItem(STORE));
    if (Array.isArray(saved)) return new Set(saved.map((id) => RENAMED[id] ?? id).filter((id) => byId.has(id)));
  } catch { /* Storage is blocked or damaged: start from the certain three. */ }
  return new Set(["tailwrights", "sylvaren", "underkarn"]);
}

function toggleKept(id) {
  if (!kept.delete(id)) kept.add(id);
  try { localStorage.setItem(STORE, JSON.stringify([...kept])); } catch { /* Kept until the page closes. */ }
  statusLine.textContent = countText();
}

const countText = () => `${kept.size} of ${TARGET} kept`;
const escape = (s) => s.replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c]);
const capital = (s) => s.replace(/^(\**)([a-z])/, (_, stars, c) => stars + c.toUpperCase());
const rich = (s) => escape(capital(s))
  .replace(/\*\*(.+?)\*\*/g, "<b>$1</b>")
  .replace(/\*(.+?)\*/g, "<b>$1</b>")
  .replace(/\[(.+?)\]\(.+?\)/g, "$1");
const sentences = (s) => s.split(/(?<=[.!?]\**)\s+(?=[*A-Z])/);
const picture = (img, alt = "") => `<img src="${img.src}" width="${img.w}" height="${img.h}" alt="${escape(alt)}">`;

function keepButton(f) {
  const on = kept.has(f.id);
  return `<button class="keep" data-keep="${f.id}" aria-pressed="${on}" aria-label="Keep ${escape(f.name)}">${on ? "Kept" : "Keep"}</button>`;
}

function tile(f) {
  return `<li class="tile" style="--c:${f.colour}">
    <div class="figure">${picture(f.heroes[0].img)}</div>
    <div class="words">
      <h2><a href="#${f.id}">${escape(f.name)}</a></h2>
      <p class="people">${escape(f.people)}</p>
      ${f.short ? `<p class="short">${escape(f.short)}</p>` : ""}
      ${DECIDED.has(f.id) ? `<p class="already">Already decided</p>` : keepButton(f)}
    </div></li>`;
}

function showWall() {
  document.title = "NexusClash factions";
  const shown = factions.filter(FILTERS[filter][1]);
  main.innerHTML = `
    <header class="top"><h1>Choose ${TARGET} factions</h1>
      <p>The Clankers and Elarans are in. Open any of the other ${factions.length - 2} to meet its Heroes, and keep the ones you like.</p></header>
    <div class="bar"><div class="filters" role="group" aria-label="Show">
      ${Object.entries(FILTERS).map(([k, [label]]) => `<button data-filter="${k}" aria-pressed="${k === filter}">${label}</button>`).join("")}
    </div><span class="count">${countText()}</span><button class="copy" data-copy>Copy my list</button></div>
    <ul class="wall">${shown.map(tile).join("")}</ul>`;
  document.documentElement.style.scrollBehavior = "auto";
  window.scrollTo(0, wallScroll);
  document.documentElement.style.scrollBehavior = "";
}

/* A low-poly backdrop: a jittered grid of triangles, the same every time for a faction. */
function facets(id) {
  let seed = [...id].reduce((n, c) => (n * 31 + c.charCodeAt(0)) >>> 0, 7);
  const random = () => (seed = (seed * 1664525 + 1013904223) >>> 0) / 2 ** 32;
  const cols = 9, rows = 5;
  const at = [];
  for (let y = 0; y <= rows; y++) for (let x = 0; x <= cols; x++) {
    const jx = x % cols ? (random() - .5) * .7 : 0, jy = y % rows ? (random() - .5) * .7 : 0;
    at.push([(x + jx) * 100, (y + jy) * 100]);
  }
  let out = "";
  for (let y = 0; y < rows; y++) for (let x = 0; x < cols; x++) {
    const [a, b, c, d] = [0, 1, cols + 1, cols + 2].map((o) => at[y * (cols + 1) + x + o]);
    const pair = (x + y) % 2 ? [[a, b, c], [b, d, c]] : [[a, b, d], [a, d, c]];
    for (const t of pair) {
      const cx = (t[0][0] + t[1][0] + t[2][0]) / 3, cy = (t[0][1] + t[1][1] + t[2][1]) / 3;
      // Lighter behind the models, darker behind the title so white text stays readable.
      const light = Math.max(0, 1 - Math.hypot((cx - 620) / 330, (cy - 270) / 260)) * .3;
      const shade = random() * .13;
      const fill = light > .02 ? `rgb(255 255 255 / ${(light + shade * .6).toFixed(3)})` : `rgb(0 0 0 / ${(shade + .04).toFixed(3)})`;
      out += `<path d="M${t.map((p) => p.map(Math.round).join(" ")).join("L")}Z" fill="${fill}"/>`;
    }
  }
  return `<svg viewBox="0 0 900 500" preserveAspectRatio="none" aria-hidden="true">${out}</svg>`;
}

function abilities(list) {
  return `<ul class="abilities">${list.map((a) => `<li><img class="${a.slot.endsWith("P") ? "passive" : "castable"}" src="${a.icon}" alt=""><div>
      <h4>${escape(a.name)}${a.slot.endsWith("P") ? " <span>always on</span>" : ""}</h4><p>${rich(a.text)}</p></div></li>`).join("")}</ul>`;
}

function hero(h) {
  const support = h.abilities.filter((a) => a.slot.startsWith("S"));
  return `<article class="hero"><div class="who">${picture(h.img)}<div><h3>${escape(h.name)}</h3><p>${rich(h.about)}</p></div></div>
    ${abilities(h.abilities.filter((a) => !support.includes(a)))}
    ${support.length ? `<div class="support"><h4>Support</h4>${abilities(support)}</div>` : ""}
    <div class="home">${picture(h.home.img)}<div><h4>${escape(h.home.name)}</h4><p>${rich(h.home.text)}</p></div></div></article>`;
}

function ruleSection(f) {
  if (!f.rule) return "";
  const [lead, ...rest] = sentences(f.rule);
  return `<section class="section rule"><h2>How it plays</h2><p class="rule-lead">${rich(lead)}</p>
    ${rest.length ? `<ul class="points">${rest.map((s) => `<li>${rich(s)}</li>`).join("")}</ul>` : ""}
    ${f.notes.map((n) => `<p class="note">${rich(n)}</p>`).join("")}</section>`;
}

function factSection(f) {
  const facts = f.facts.map((x) => `<div><h3>${escape(x.name)}</h3>${sentences(x.text).map((s) => `<p>${rich(s)}</p>`).join("")}</div>`);
  if (f.tech) facts.push(`<div><h3>New tech</h3><p>${f.tech === "Low" ? "Low. Mostly data and small rules." : "Medium. Needs one new system, but works with today’s pathfinding and Map."}</p></div>`);
  if (f.overlaps.length) facts.push(`<div><h3>Too close to</h3>${f.overlaps.map((o) =>
    `<p>${o.with.map((id) => `<a href="#${id}">${escape(byId.get(id).name)}</a>`).join(", ")}. ${rich(o.why)}</p>`).join("")}</div>`);
  return facts.length ? `<section class="section"><h2>The details</h2><div class="facts">${facts.join("")}</div></section>` : "";
}

function showFaction(f) {
  document.title = `${f.name} | NexusClash factions`;
  const i = factions.indexOf(f);
  const step = (n) => factions[(i + n + factions.length) % factions.length];
  const link = (g, label) => `<a href="#${g.id}" style="--n:${g.colour}">${picture(g.heroes[0].img)}<span>${label}<strong>${escape(g.name)}</strong></span></a>`;
  const cast = [
    { ...f.heroes[0], lead: true }, ...f.props, f.heroes[1],
  ];
  main.innerHTML = `<div class="faction" style="--c:${f.colour}">
    <header class="stage">${facets(f.id)}
      <nav class="nav" aria-label="Factions"><a href="#">All factions</a><span class="count">${countText()}</span></nav>
      <div class="cast"><div class="title"><h1 style="--len:${Math.max(...f.name.split(" ").map((w) => w.length))}">${escape(f.name)}</h1><p class="people">${escape(f.people)}</p>
        <p class="tagline">${f.tagline ? rich(f.tagline) : "Already decided. These are ideas for its two Heroes."}</p>
        ${DECIDED.has(f.id) ? "" : keepButton(f)}</div>
      <div class="models">${cast.map((m) => `<figure${m.lead ? ' class="lead"' : ""}>${picture(m.img)}<figcaption>${escape(m.name)}</figcaption></figure>`).join("")}</div></div>
    </header>
    ${ruleSection(f)}
    <section class="section"><h2>Heroes</h2><div class="heroes">${f.heroes.map(hero).join("")}</div></section>
    ${factSection(f)}
    ${f.versions.length ? `<section class="section"><h2>Other versions</h2><div class="facts">${f.versions.map((v) => `<div><h3>${escape(v.name)}</h3>${sentences(v.text).map((s) => `<p>${rich(s)}</p>`).join("")}</div>`).join("")}</div></section>` : ""}
    <nav class="next" aria-label="Previous and next faction">${link(step(-1), "Previous")}${link(step(1), "Next")}</nav></div>`;
  document.documentElement.style.scrollBehavior = "auto";
  window.scrollTo(0, 0);
  document.documentElement.style.scrollBehavior = "";
}

let current = null;
function route(event) {
  const id = location.hash.slice(1);
  if (id === "main" && main.childElementCount) return; // The skip link.
  const next = byId.get(id) ?? null;
  current = next;
  next ? showFaction(next) : showWall();
  if (event) main.focus({ preventScroll: true });
}

document.addEventListener("click", async (event) => {
  const button = event.target.closest("button");
  // Remember the place on the wall before a tile opens.
  if (!current && event.target.closest(".tile a")) wallScroll = window.scrollY;
  if (!button) return;
  if (button.dataset.keep) {
    toggleKept(button.dataset.keep);
    const on = kept.has(button.dataset.keep);
    button.setAttribute("aria-pressed", on);
    button.textContent = on ? "Kept" : "Keep";
    document.querySelectorAll(".count").forEach((c) => { c.textContent = countText(); });
  } else if (button.dataset.filter) {
    filter = button.dataset.filter;
    wallScroll = Math.min(window.scrollY, document.querySelector(".top").offsetHeight);
    showWall();
    document.querySelector(`[data-filter="${filter}"]`).focus({ preventScroll: true });
  } else if ("copy" in button.dataset) {
    const list = factions.filter((f) => kept.has(f.id)).map((f) => f.name).join("\n");
    let done = true;
    try { await navigator.clipboard.writeText(list); } catch { done = false; }
    if (done) button.textContent = "Copied"; else window.prompt("Copy your list:", list.replaceAll("\n", ", "));
    setTimeout(() => { button.textContent = "Copy my list"; }, 1600);
  }
});

document.addEventListener("keydown", (event) => {
  if (!current || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
  const n = { ArrowLeft: -1, ArrowRight: 1 }[event.key];
  if (n) location.hash = factions[(factions.indexOf(current) + n + factions.length) % factions.length].id;
  if (event.key === "Escape") location.hash = "";
});

window.addEventListener("hashchange", route);
route();
