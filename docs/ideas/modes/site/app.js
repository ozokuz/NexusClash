{
if (!window.IDEAS) {
  document.getElementById("main").innerHTML = '<p class="wait">data.js has no ideas in it. In a fresh checkout, run "git lfs pull" to download it.</p>';
  throw new Error("data.js is missing or is still a Git LFS pointer");
}
const { pages, factions, apart, icons, tree } = window.IDEAS;
const base = document.documentElement.dataset.base || "";
// The packed copy keeps its pictures in window.ART, see build.py.
const made = {};
const src = path => {
  const code = window.ART?.[path];
  if (!code) return base + esc(path);
  return made[path] ||= URL.createObjectURL(new Blob([Uint8Array.from(atob(code), c => c.charCodeAt(0))], { type: path.endsWith(".svg") ? "image/svg+xml" : "image/webp" }));
};
const main = document.getElementById("main");
const $ = (s, el = document) => el.querySelector(s);
const $$ = (s, el = document) => [...el.querySelectorAll(s)];
const esc = s => String(s).replace(/[&<>"]/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c]);
const slug = s => s.normalize("NFKD").replace(/[^\x00-\x7f]/g, "").toLowerCase().replace(/'/g, "").replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, "");
const plain = html => html.replace(/<[^>]+>/g, "").replace(/&amp;/g, "&").replace(/&lt;/g, "<").replace(/&gt;/g, ">");

const CHAPTERS = [
  ["basics", "Rules", "#4a4a52"],
  ["short-economy", "Short Economy", "#80631f"],
  ["long-combined", "Long Combined", "#7b4431"],
  ["environments", "Worlds", "#44603a"],
  ["production-chains", "Production", "#435159"],
  ["research", "Research", "#34507a"],
  ["map-events", "Map events", "#713548"],
  ["glades", "Glades", "#235553"],
  ["factions", "Factions", "#524468"],
];
const colourOf = Object.fromEntries(CHAPTERS.map(([id, , c]) => [id, c]));
const page = id => pages.find(p => p.id === id);
const chapters = CHAPTERS.filter(([id]) => id === "factions" ? factions.length : page(id));

/* ---- Marks: keep, maybe, cut. Only in this browser. ---- */
let marks = {};
const loadMarks = () => { try { marks = JSON.parse(localStorage.getItem("nexusclash-marks")) || {}; } catch { /* private window */ } };
loadMarks();
const saveMarks = () => { try { localStorage.setItem("nexusclash-marks", JSON.stringify(marks)); } catch { /* fine */ } countMarks(); };
const markButtons = (id, title) => `<div class="marks" role="group" aria-label="Your verdict on ${esc(title)}">${["Keep", "Maybe", "Cut"].map(m =>
  `<button type="button" data-mark="${m}" data-id="${id}" aria-pressed="${marks[id] === m}">${m}</button>`).join("")}</div>`;

/* ---- Blocks ---- */
const img = (b, extra = "") => `<img src="${src(b.src)}" alt="${esc(b.alt)}" ${b.w ? `width="${b.w}" height="${b.h}"` : ""} loading="lazy" ${extra}>`;
const isIcon = b => b.src.endsWith(".svg");
const goodIcon = name => icons[slug(name)] ? `<img src="${src(icons[slug(name)])}" alt="" width="32" height="32" loading="lazy">` : `<span class="noicon" aria-hidden="true">${esc(name[0])}</span>`;
const good = g => `<span class="good">${goodIcon(g.good)}<span>${g.n && g.n !== "1" ? `<b>${g.n}</b> ` : ""}${esc(g.good)}</span></span>`;
const chain = rows => `<ul class="chain">${rows.map(r => `<li><span class="side">${r.in.map(good).join('<i class="plus">+</i>')}</span><span class="by">${esc(r.by)}</span><span class="side">${r.out.map(good).join('<i class="plus">+</i>')}</span></li>`).join("")}</ul>`;
const choices = html => {
  const parts = html.split(/;?\s*(?=<i>[^<]+:<\/i>)/).filter(Boolean);
  return parts.length > 1 && parts.filter(p => p.startsWith("<i>")).length > 1 ? `<ul class="choices">${parts.map(p => `<li>${p.replace(/;\s*$/, "")}</li>`).join("")}</ul>` : html;
};
const list = b => {
  if (b.items.length && b.items.every(i => i.label)) return `<dl>${b.items.map(i => `<div><dt>${i.label}</dt><dd>${choices(i.html)}${sub(i)}</dd></div>`).join("")}</dl>`;
  const tag = b.ordered ? "ol" : "ul";
  return `<${tag} class="plain">${b.items.map(i => `<li>${i.label ? `<b>${i.label}:</b> ` : ""}${i.html}${sub(i)}</li>`).join("")}</${tag}>`;
};
const sub = i => i.sub ? `<ul class="plain">${i.sub.map(s => `<li>${s}</li>`).join("")}</ul>` : "";
const table = b => `<div class="scroll"><table><thead><tr>${b.head.map(h => `<th scope="col">${h}</th>`).join("")}</tr></thead><tbody>${b.rows.map(r => `<tr>${r.map((c, i) => i ? `<td>${c}</td>` : `<th scope="row">${c}</th>`).join("")}</tr>`).join("")}</tbody></table></div>`;
const block = b => ({
  p: () => `<p>${b.html}</p>`, list: () => list(b), table: () => table(b), quote: () => `<blockquote>${b.html}</blockquote>`,
  chain: () => b.rows.length > 14 ? web(b.rows) : chain(b.rows),
  img: () => isIcon(b) ? `<figure class="icon">${img(b)}</figure>` : `<figure class="${b.wide ? "wide" : "plate"}">${img(b)}${b.alt ? `<figcaption>${esc(b.alt)}</figcaption>` : ""}</figure>`,
})[b.t]();
const blocks = bs => bs.map(block).join("");

const entry = (e, note = "") => {
  const pic = e.blocks.find(b => b.t === "img"), rest = e.blocks.filter(b => b !== pic);
  const kind = !pic ? "bare" : isIcon(pic) ? "small" : pic.wide ? "big" : "pictured";
  return `<article class="entry ${kind}" id="${e.id}">${pic ? block(pic) : ""}<div class="words"><div class="head"><h3>${esc(e.title)}</h3>${markButtons(e.id, e.title)}</div>${note}${blocks(rest)}</div></article>`;
};

/* ---- The web of all recipes. Columns are how many steps a Good is from raw. ---- */
const web = rows => {
  const made = new Set(rows.flatMap(r => r.out.map(o => o.good)));
  const RAW = ["Wood", "Ore", "Crystal", "Stone", "Clay", "Coal", "Berries", "Meat", "Herbs", "Water", "Ice", "Salt", "Sulphur", "Gas", "Petrified Wood"];
  const all = [...new Set(rows.flatMap(r => [...r.in, ...r.out].map(x => x.good)))];
  const depth = Object.fromEntries(all.map(g => [g, RAW.includes(g) || !made.has(g) ? 0 : Infinity]));
  // Repeat until nothing gets closer to raw, so recipes that feed each other don't depend on their order.
  for (let moved = true; moved;) {
    moved = false;
    for (const r of rows) for (const o of r.out) {
      const d = 1 + Math.max(...r.in.map(i => depth[i.good]));
      if (d < depth[o.good]) { depth[o.good] = d; moved = true; }
    }
  }
  all.forEach(g => { if (depth[g] === Infinity) depth[g] = 1; });
  const cols = [];
  all.forEach(g => (cols[depth[g]] ||= []).push(g));
  const names = ["Gathered", "One step", "Two steps", "Three steps", "Four steps", "Five steps", "Six steps"];
  return `<div class="web" data-web="${esc(JSON.stringify(rows))}"><p class="hint">Choose a Good to see everything that goes into it and everything it is used for.</p><div class="scroll"><div class="lanes"><svg aria-hidden="true"></svg>${cols.map((c, i) => c ? `<div class="lane"><h4>${names[i] || i + " steps"}</h4>${c.map(g => `<button type="button" data-good="${esc(g)}" aria-pressed="false">${goodIcon(g)}<span>${esc(g)}</span></button>`).join("")}</div>` : "").join("")}</div></div><div class="recipes" aria-live="polite"></div></div>`;
};
const wireWeb = el => {
  const rows = JSON.parse(el.dataset.web), lanes = $(".lanes", el), svg = $("svg", lanes), out = $(".recipes", el);
  const at = Object.fromEntries($$("button", lanes).map(b => [b.dataset.good, b]));
  const links = rows.flatMap(r => r.in.flatMap(i => r.out.map(o => [i.good, o.good])));
  let chosen = null;
  const reach = (start, from, to) => { const seen = new Set([start]), todo = [start]; while (todo.length) { const g = todo.pop(); for (const l of links) if (l[from] === g && !seen.has(l[to])) { seen.add(l[to]); todo.push(l[to]); } } return seen; };
  const draw = () => {
    const up = chosen && reach(chosen, 1, 0), down = chosen && new Set(links.filter(l => l[0] === chosen).map(l => l[1]));
    svg.setAttribute("width", lanes.scrollWidth); svg.setAttribute("height", lanes.scrollHeight);
    svg.innerHTML = links.map(([a, b]) => {
      const p = at[a], q = at[b]; if (!p || !q) return "";
      const x1 = p.offsetLeft + p.offsetWidth, y1 = p.offsetTop + p.offsetHeight / 2, x2 = q.offsetLeft, y2 = q.offsetTop + q.offsetHeight / 2, m = Math.max(24, (x2 - x1) / 2);
      const on = chosen && (up.has(a) && up.has(b) ? "in" : a === chosen ? "out" : "off");
      return `<path class="${on || ""}" d="M${x1} ${y1}C${x1 + m} ${y1} ${x2 - m} ${y2} ${x2} ${y2}"/>`;
    }).join("");
    for (const [g, b] of Object.entries(at)) { b.className = !chosen || g === chosen ? "" : up.has(g) ? "in" : down.has(g) ? "out" : "off"; b.setAttribute("aria-pressed", g === chosen); }
    const makes = rows.filter(r => r.out.some(o => o.good === chosen)), uses = rows.filter(r => r.in.some(o => o.good === chosen));
    out.innerHTML = !chosen ? "" : `<div><h4>${makes.length ? "Made by" : "Gathered"}</h4>${makes.length ? chain(makes) : `<p>${esc(chosen)} comes straight from the Map.</p>`}</div><div><h4>Used in</h4>${uses.length ? chain(uses) : "<p>No recipe. It is used as it is.</p>"}</div>`;
  };
  lanes.addEventListener("click", e => { const b = e.target.closest("button"); if (b) { chosen = chosen === b.dataset.good ? null : b.dataset.good; draw(); } });
  const watch = new ResizeObserver(draw); watch.observe(lanes);
};

/* ---- The technology tree ---- */
const techTree = () => {
  const branches = [...new Set(tree.map(t => t.branch))];
  return `<section class="group" id="research-tree"><h2>The tree</h2><p class="intro">Choose a technology to see what it needs, what it opens and what it closes. Every one is described further down.</p>
    <div class="tabs" role="group" aria-label="Branch">${["All", ...branches].map((b, i) => `<button type="button" data-branch="${esc(b)}" aria-pressed="${!i}">${esc(b)}</button>`).join("")}</div>
    <div class="scroll"><div class="tree"><svg aria-hidden="true"></svg><div class="tiers">${["I, Outpost", "II, Settlement", "III, Town", "IV, Capital"].map(t => `<h4>${t}</h4>`).join("")}</div>${branches.map(b => `<div class="branch" data-branch="${esc(b)}"><h3>${esc(b)}</h3>${[1, 2, 3, 4].map(n => `<div class="cell">${tree.filter(t => t.branch === b && t.tier === n).map(t => `<button type="button" data-tech="${esc(t.name)}" aria-pressed="false">${t.icon ? `<img src="${src(t.icon)}" alt="" width="36" height="36">` : ""}<span>${esc(t.name)}</span></button>`).join("")}</div>`).join("")}</div>`).join("")}</div></div>
    <div class="told" aria-live="polite"></div></section>`;
};
const wireTree = el => {
  const box = $(".tree", el), svg = $("svg", box), told = $(".told", el), by = Object.fromEntries(tree.map(t => [t.name, t]));
  const at = Object.fromEntries($$("button", box).map(b => [b.dataset.tech, b]));
  let chosen = null;
  const all = (t, set = new Set()) => { for (const n of by[t]?.needs || []) if (!set.has(n)) { set.add(n); all(n, set); } return set; };
  const spot = b => { const p = b.getBoundingClientRect(), o = box.getBoundingClientRect(); return { l: p.left - o.left, r: p.right - o.left, t: p.top - o.top, b: p.bottom - o.top, y: (p.top + p.bottom) / 2 - o.top, x: (p.left + p.right) / 2 - o.left }; };
  const draw = () => {
    const up = chosen && all(chosen), opens = chosen && tree.filter(t => t.needs.includes(chosen)).map(t => t.name), closed = chosen ? by[chosen].forks : [];
    svg.setAttribute("width", box.scrollWidth); svg.setAttribute("height", box.scrollHeight);
    const shown = n => at[n] && at[n].offsetParent;
    svg.innerHTML = tree.flatMap(t => [
      ...t.needs.filter(n => shown(n) && shown(t.name)).map(n => {
        const p = spot(at[n]), q = spot(at[t.name]), same = by[n].tier === t.tier;
        const on = chosen && (t.name === chosen && up.has(n) || up.has(t.name) && up.has(n) ? "in" : n === chosen ? "out" : "off");
        const cross = by[n].branch !== t.branch ? " cross" : "";
        return same ? `<path class="${on || ""}${cross}" d="M${p.l + 14} ${p.y < q.y ? p.b : p.t}V${p.y < q.y ? q.t : q.b}"/>` : `<path class="${on || ""}${cross}" d="M${p.r} ${p.y}C${p.r + 40} ${p.y} ${q.l - 40} ${q.y} ${q.l} ${q.y}"/>`;
      }),
      ...t.forks.filter(f => f > t.name && shown(f) && shown(t.name)).map(f => { const p = spot(at[t.name]), q = spot(at[f]); return `<path class="fork ${chosen && t.name !== chosen && f !== chosen ? "off" : ""}" d="M${p.x} ${p.y < q.y ? p.b : p.t}L${q.x} ${p.y < q.y ? q.t : q.b}"/>`; }),
    ]).join("");
    for (const [n, b] of Object.entries(at)) { b.className = !chosen || n === chosen ? "" : up.has(n) ? "in" : opens.includes(n) ? "out" : closed.includes(n) ? "closed" : "off"; b.setAttribute("aria-pressed", n === chosen); }
    const t = by[chosen];
    told.innerHTML = t ? `<h3>${esc(t.name)}</h3><p>${t.does}</p><p class="ties">${t.needs.length ? `Needs ${t.needs.map(esc).join(" and ")}. ` : "Needs nothing first. "}${opens.length ? `Opens ${opens.map(esc).join(", ")}. ` : ""}${closed.length ? `Closes ${closed.map(esc).join(", ")}. ` : ""}<a href="#${t.id}">Read all of it</a></p>` : "";
  };
  box.addEventListener("click", e => { const b = e.target.closest("button"); if (b) { chosen = chosen === b.dataset.tech ? null : b.dataset.tech; draw(); } });
  $(".tabs", el).addEventListener("click", e => {
    const b = e.target.closest("button"); if (!b) return;
    $$(".tabs button", el).forEach(x => x.setAttribute("aria-pressed", x === b));
    $$(".branch", box).forEach(x => x.hidden = b.dataset.branch !== "All" && x.dataset.branch !== b.dataset.branch);
    draw();
  });
  const watch = new ResizeObserver(draw); watch.observe(box);
};

/* ---- Views ---- */
const pictures = p => p.groups.flatMap(g => [g, ...g.entries]).flatMap(e => e.blocks.filter(b => b.t === "img" && !isIcon(b)));
const HEROES = { "short-economy": "auction_night", "long-combined": "supply_raid", factions: "ratline_on_the_whistle", environments: "forest_world" };
const allPictures = [...pages.flatMap(pictures), ...[...factions, ...apart].flatMap(f => f.blocks.filter(b => b.t === "img"))];
const hero = id => {
  const chosen = HEROES[id] && allPictures.find(b => b.src.endsWith(`/${HEROES[id]}.webp`));
  if (chosen) return chosen;
  if (id === "factions") return factions.flatMap(f => f.blocks).find(b => b.t === "img" && b.wide) || factions[0].blocks.find(b => b.t === "img");
  const pics = pictures(page(id));
  return pics.find(b => b.wide) || pics[0];
};
const stage = (id, title, lead, pic) => `<header class="stage" style="--c:${colourOf[id]}"><div class="in"><div><h1>${esc(title)}</h1>${lead}</div>${pic ? `<div class="scene">${img(pic, 'fetchpriority="high"').replace(' loading="lazy"', "")}</div>` : ""}</div></header>`;

const chapterView = p => {
  const heroPic = hero(p.id);
  const side = p.groups.map(g => `<li><a href="#${g.id}">${esc(g.title)}</a>${g.entries.length ? `<ul>${g.entries.map(e => `<li><a href="#${e.id}">${esc(e.title)}</a></li>`).join("")}</ul>` : ""}</li>`).join("");
  return stage(p.id, p.title, blocks(p.lead.filter(b => b.t !== "img")), heroPic) + `<div class="body" style="--c:${colourOf[p.id]}"><nav class="aside" aria-label="On this page"><details open><summary>On this page</summary><ul>${p.id === "research" && tree.length ? '<li><a href="#research-tree">The tree</a></li>' : ""}${side}</ul></details></nav><div class="content">${p.id === "research" && tree.length ? techTree() : ""}${p.groups.map(g => {
    const small = g.entries.length > 3 && g.entries.every(e => e.blocks.some(b => b.t === "img" && isIcon(b)));
    return `<section class="group" id="${g.id}"><h2>${esc(g.title)}</h2><div class="intro">${blocks(g.blocks.filter(b => b.src !== heroPic?.src || b.t !== "img"))}</div><div class="${small ? "cards" : "entries"}">${g.entries.map(e => entry(e)).join("")}</div></section>`;
  }).join("")}</div></div>`;
};

const facPic = f => f.blocks.find(b => b.t === "img" && !b.wide) || f.blocks.find(b => b.t === "img");
const factionsView = () => stage("factions", "42 economies", "<p>How every Faction earns, hauls, researches and cheats when the match is about more than fighting. Each has its own chain of Goods, six technologies and one Scheme.</p>", hero("factions")) +
  `<div class="wallbox" style="--c:${colourOf.factions}"><div class="wall">${factions.map(f => { const pic = facPic(f); return `<a class="tile" style="--c:${f.colour}" href="#${f.id}"><span class="figure">${pic ? img({ ...pic, alt: "" }) : ""}</span><span class="name">${esc(f.title)}</span><span class="people">${esc(f.people)}</span><span class="rule">${esc(f.rule)}</span></a>`; }).join("")}</div>
  <section class="group" id="factions-scenes"><h2>Four of them at work</h2><div class="scenes">${apart.flatMap(a => a.blocks).filter(b => b.t === "img").map(block).join("")}</div></section>
  <section class="group" id="factions-compared"><h2>Side by side</h2>${apart.filter(a => !/question|^factions$/i.test(a.title)).map(a => blocks(a.blocks.filter(b => b.t !== "img"))).join("")}</section>
  ${apart.some(a => /question/i.test(a.title)) ? `<section class="group" id="factions-questions"><h2>Open questions</h2>${apart.filter(a => /question/i.test(a.title)).map(a => blocks(a.blocks)).join("")}</section>` : ""}</div>`;

const worldsFor = name => {
  const env = page("environments"); if (!env) return "";
  const lines = { "Good for": [], "Hard for": [] };
  for (const g of env.groups) for (const e of g.entries) for (const b of e.blocks) if (b.t === "list") for (const i of b.items) if (lines[i.label] && plain(i.html).includes(name)) lines[i.label].push(`<a href="#${e.id}">${esc(e.title)}</a>`);
  const say = (k, t) => lines[k].length ? `<div><dt>${t}</dt><dd>${lines[k].join(", ")}</dd></div>` : "";
  return lines["Good for"].length + lines["Hard for"].length ? `<dl class="worlds">${say("Good for", "At home on")}${say("Hard for", "Struggles on")}</dl>` : "";
};
const factionView = f => {
  const n = factions.indexOf(f), prev = factions[(n + factions.length - 1) % factions.length], next = factions[(n + 1) % factions.length];
  const pic = facPic(f), rest = f.blocks.filter(b => b !== pic), lead = rest.find(b => b.t === "p");
  return `<div class="faction" style="--c:${f.colour}"><header class="stage"><div class="in"><div><p class="back"><a href="#factions">All Factions</a></p><h1>${esc(f.title)}</h1><p class="people">${esc(f.people)}. ${esc(f.rule)}.</p>${lead ? block(lead) : ""}${markButtons(f.id, f.title)}</div>${pic ? `<div class="scene">${img(pic)}</div>` : ""}</div></header>
    <div class="content solo">${rest.filter(b => b !== lead).map(b => b.t === "chain" ? `<h2>Its own chain</h2>${chain(b.rows)}` : b.t === "table" ? `<h2>Six technologies</h2>${techCards(b)}` : block(b)).join("")}${worldsFor(f.title)}</div>
    <nav class="next" aria-label="Other Factions"><a href="#${prev.id}" style="--c:${prev.colour}">Back to<strong>${esc(prev.title)}</strong></a><a href="#${next.id}" style="--c:${next.colour}">On to<strong>${esc(next.title)}</strong></a></nav></div>`;
};
const techCards = b => {
  const col = k => b.head.findIndex(h => plain(h).toLowerCase().startsWith(k)), [t, br, ti, d, bt] = ["tech", "branch", "tier", "does", "break"].map(col);
  return `<ul class="techs">${b.rows.map(r => `<li><span class="tier">${r[ti]}</span><h3>${plain(r[t])}</h3><p class="people">${r[br]}</p><p>${r[d]}</p><p class="break"><b>Breakthrough:</b> ${r[bt]}</p></li>`).join("")}</ul>`;
};

const startView = () => {
  const door = (id, line) => { const p = page(id); if (!p) return ""; const pic = hero(id); return `<a class="door" style="--c:${colourOf[id]}" href="#${id}"><span class="scene">${pic ? img(pic).replace(' loading="lazy"', "") : ""}</span><span class="say"><strong>${esc(p.title)}</strong><span>${line}</span></span></a>`; };
  const count = p => p.groups.reduce((n, g) => n + g.entries.length, 0);
  const about = {
    environments: "Ten worlds, their Storms, and who wants to live there.", "production-chains": "From a felled tree to a Nexus Core, with every step in between.",
    research: "A tree with forks, where every choice closes another.", "map-events": "Things that happen in public and must be answered.",
    glades: "Hidden places, and what they ask before they give.", factions: "42 ways to earn a living, and 252 technologies between them.",
  };
  const questions = [...pages.map(p => [p.title, p.id, p.groups.find(g => /question/i.test(g.title))]), ["Factions", "factions", { blocks: apart.filter(a => /question/i.test(a.title)).flatMap(a => a.blocks) }]].filter(q => q[2]?.blocks.length);
  return `<h1 class="hidden">NexusClash: ideas for Short Economy and Long Combined</h1><div class="doors">${door("short-economy", "Twenty-five minutes, one market, no fighting. Buy your rivals before they buy you.")}${door("long-combined", "Two hours, real roads, real hunger. Build a colony that survives the weather and the neighbours.")}</div>
    <div class="lower"><p class="opening">These are ideas, not decisions. Nothing here is built. The <a href="#basics">shared rules</a> explain the terms every page uses. Mark an idea Keep, Maybe or Cut as you read, then copy the list from <a href="#picks">your marks</a>.</p>
    <ul class="rooms">${chapters.filter(([id]) => about[id]).map(([id, name, c]) => { const pic = hero(id); return `<li><a style="--c:${c}" href="#${id}"><span class="scene">${pic ? img({ ...pic, alt: "" }) : ""}</span><strong>${name}</strong><span>${about[id]}</span><small>${id === "factions" ? factions.length + " Factions" : count(page(id)) + " entries"}</small></a></li>`; }).join("")}</ul>
    ${window.PICKS.length ? `<section class="picks"><h2>If you only read ten things</h2><ol>${window.PICKS.map(([id, why]) => { const e = find(id); return e ? `<li><a href="#${id}">${esc(e.title)}</a><span>${esc(why)}</span></li>` : ""; }).join("")}</ol></section>` : ""}
    ${questions.length ? `<section class="asks" id="questions"><h2>Questions for you</h2><p>Each comes with a suggested answer, so silence is fine too.</p>${questions.map(([t, id, g]) => `<details><summary>${esc(t)}</summary>${blocks(g.blocks)}</details>`).join("")}</section>` : ""}</div>`;
};
const everything = [...pages.flatMap(p => p.groups.flatMap(g => [...(g.blocks.length || g.entries.length ? [{ ...g, page: p.title, isGroup: true }] : []), ...g.entries.map(e => ({ ...e, page: p.title }))])), ...factions.map(f => ({ ...f, page: "Factions" }))];
const find = id => everything.find(e => e.id === id) || pages.find(p => p.id === id);

const picksView = () => {
  const got = everything.filter(e => marks[e.id]);
  const text = ["Keep", "Maybe", "Cut"].map(m => { const x = got.filter(e => marks[e.id] === m); return x.length ? `${m}:\n${x.map(e => `- ${e.title} (${e.page})`).join("\n")}` : ""; }).filter(Boolean).join("\n\n");
  return `<div class="content solo marked"><h1>Your marks</h1>${got.length ? `<p>Kept in this browser only. Copy the list and paste it to Claude to continue from it.</p><button type="button" class="copy">Copy the list</button><pre id="marktext">${esc(text)}</pre>` : "<p>Nothing marked yet. Every idea has Keep, Maybe and Cut buttons next to its name.</p>"}</div>`;
};

/* ---- Routing ---- */
let shown = null;
const narrow = matchMedia("(max-width: 900px)");
const go = () => {
  const id = decodeURIComponent(location.hash.slice(1)) || "start";
  if (id === "main" && shown) return;
  const f = factions.find(x => x.id === id);
  const p = [...pages].sort((a, b) => b.id.length - a.id.length).find(x => id === x.id || id.startsWith(x.id + "-"));
  const view = f ? f.id : p ? p.id : id === "picks" ? "picks" : id.startsWith("factions") ? "factions" : "start";
  if (view !== shown || view === "picks") {
    shown = view;
    main.innerHTML = f ? factionView(f) : p ? chapterView(p) : view === "picks" ? picksView() : view === "factions" ? factionsView() : startView();
    $$(".web", main).forEach(wireWeb);
    if ($("#research-tree")) wireTree($("#research-tree"));
    if (narrow.matches) $(".aside details", main)?.removeAttribute("open");
    const chapter = f ? "factions" : view;
    $$("#chapters a").forEach(a => a.getAttribute("href") === "#" + chapter ? a.setAttribute("aria-current", "page") : a.removeAttribute("aria-current"));
    $("#chapters [aria-current]")?.scrollIntoView({ block: "nearest", inline: "center" });
    spy();
  }
  const target = document.getElementById(id);
  if (target && id !== view) target.scrollIntoView(); else scrollTo(0, 0);
  document.title = `${(f || p)?.title ? (f || p).title + ", " : ""}NexusClash mode ideas`;
};
let watcher = null;
const spy = () => {
  watcher?.disconnect();
  const links = Object.fromEntries($$(".aside a").map(a => [a.getAttribute("href").slice(1), a]));
  if (!Object.keys(links).length) return;
  watcher = new IntersectionObserver(es => es.forEach(e => {
    if (!e.isIntersecting || !links[e.target.id]) return;
    $$(".aside a.here").forEach(a => a.classList.remove("here"));
    links[e.target.id].classList.add("here");
    const nav = $(".aside details"), a = links[e.target.id];
    if (nav.scrollHeight > nav.clientHeight) nav.scrollTop = a.offsetTop - nav.clientHeight / 2;
  }), { rootMargin: "-15% 0px -75% 0px" });
  $$(".group, .entry").forEach(x => watcher.observe(x));
};
const countMarks = () => { const n = Object.keys(marks).length; $("#chapters .mine").textContent = n ? `Your marks (${n})` : "Your marks"; };

$("#chapters").innerHTML = chapters.map(([id, name]) => `<a href="#${id}">${name}</a>`).join("") + '<a class="mine" href="#picks"></a>';
countMarks();

document.addEventListener("click", async e => {
  const b = e.target.closest("button[data-mark]");
  if (b) {
    const { id, mark } = b.dataset;
    loadMarks(); // another tab may have saved some since
    if (marks[id] === mark) delete marks[id]; else marks[id] = mark;
    $$("button", b.parentElement).forEach(x => x.setAttribute("aria-pressed", marks[id] === x.dataset.mark));
    saveMarks();
  }
  if (e.target.closest(".copy")) {
    try { await navigator.clipboard.writeText($("#marktext").textContent); e.target.textContent = "Copied"; }
    catch { getSelection().selectAllChildren($("#marktext")); e.target.textContent = "Selected, press Ctrl+C"; }
  }
  if (!e.target.closest(".find")) found.hidden = true;
});

const search = $("#search"), found = $("#found");
const texts = everything.map(e => ({ e, t: e.title.toLowerCase(), all: plain(JSON.stringify(e.blocks)).toLowerCase() }));
const seek = () => {
  const q = search.value.trim().toLowerCase();
  found.hidden = q.length < 2;
  if (found.hidden) return;
  const hits = texts.map(x => ({ e: x.e, s: x.t.startsWith(q) ? 3 : x.t.includes(q) ? 2 : x.all.includes(q) ? 1 : 0 })).filter(x => x.s).sort((a, b) => b.s - a.s).slice(0, 40);
  found.innerHTML = hits.length ? hits.map(({ e }) => `<a href="#${e.id}"><b>${esc(e.title)}</b><span>${esc(e.page)}</span></a>`).join("") : `<p>Nothing matches "${esc(search.value)}".</p>`;
};
search.addEventListener("input", seek);
search.addEventListener("focus", seek);
found.addEventListener("click", e => { if (e.target.closest("a")) found.hidden = true; });
document.addEventListener("keydown", e => {
  if (e.key === "Escape") found.hidden = true;
  if (e.key === "/" && !/INPUT|TEXTAREA/.test(document.activeElement.tagName)) { e.preventDefault(); search.focus(); }
});
addEventListener("hashchange", go);
addEventListener("storage", () => {
  loadMarks();
  countMarks();
  $$("button[data-mark]").forEach(b => b.setAttribute("aria-pressed", marks[b.dataset.id] === b.dataset.mark));
  if (shown === "picks") go();
});
narrow.addEventListener("change", () => $(".aside details", main)?.toggleAttribute("open", !narrow.matches));
go();
}
