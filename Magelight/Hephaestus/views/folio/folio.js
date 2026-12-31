// Hephaestus Reimagined for Magelight UI.
//
// Papyrus -> page (Magelight.Call). The names start with "hep" because Papyrus does not keep the case of a string
// another script has already used, and JavaScript names are case sensitive.
//   hepSetLearned("total|done|learned words|started words|unseen:index,index,...")   30 recipes per word
//   hepShowTab("folio" | "recipes" | "study" | "settings")
//   hepBeginProgress(""), hepAddProgress("i:read:needed;..."), hepEndProgress("")
//   hepBeginStudy("" | "off"), hepAddStudy("name|tempering text|recipe index"), hepEndStudy("count")
//   hepSetSettings("hasShowOther|showOther|scan percent|study on")
// Where the player moves a schematic is kept in this page's localStorage: per install, shared by every save.
// Page -> Papyrus: hepClose(""), hepTab(name), hepSetting("showOther=1" | "showOther=0"), hepRescan("")
// Escape is left to Magelight: it ends UI mode, and the script hides the page.
(function () {
  "use strict";
  var FALLBACK = "drawings/Generic/Default.png";
  var LABELS = {
    Dagger: "Daggers", Sword: "Swords", WarAxe: "War axes", Mace: "Maces", Greatsword: "Greatswords",
    Battleaxe: "Battleaxes", Warhammer: "Warhammers", Bow: "Bows", Crossbow: "Crossbows", Staff: "Staves",
    Weapon: "Other weapons", Arrow: "Arrows", Cuirass: "Cuirasses", Gauntlets: "Gauntlets", Boots: "Boots",
    Helmet: "Helmets", Circlet: "Circlets", Shield: "Shields", Ring: "Rings", Necklace: "Necklaces",
    Armor: "Other armor", Food: "Food", House: "House plans",
    Shoulders: "Shoulders", Arms: "Arm pieces", Legs: "Leg pieces", Skirts: "Skirts & pants", Underwear: "Underwear",
    Belts: "Belts", Torso: "Torso & harnesses", Capes: "Capes & cloaks", Masks: "Masks", Neck: "Neck pieces",
    Tails: "Tails", Accessories: "Accessories", Earrings: "Earrings", Unclassified: "Unclassified"
  };
  var GROUPS = {
    Dagger: "Weapons", Sword: "Weapons", WarAxe: "Weapons", Mace: "Weapons", Greatsword: "Weapons",
    Battleaxe: "Weapons", Warhammer: "Weapons", Bow: "Weapons", Crossbow: "Weapons", Staff: "Weapons",
    Weapon: "Weapons", Arrow: "Weapons",
    Cuirass: "Armor", Gauntlets: "Armor", Boots: "Armor", Armor: "Armor",
    Helmet: "Helmets", Circlet: "Helmets", Shield: "Shields", Ring: "Jewelry", Necklace: "Jewelry",
    Earrings: "Jewelry", Food: "Food", House: "House plans",
    // modular pieces on the extra slots, named by the patcher
    Shoulders: "Add-on pieces", Arms: "Add-on pieces", Legs: "Add-on pieces", Skirts: "Add-on pieces",
    Underwear: "Add-on pieces", Belts: "Add-on pieces", Torso: "Add-on pieces", Capes: "Add-on pieces",
    Masks: "Add-on pieces", Neck: "Add-on pieces", Tails: "Add-on pieces", Accessories: "Add-on pieces",
    Unclassified: "Unclassified"
  };
  var GROUP_ORDER = ["Weapons", "Armor", "Add-on pieces", "Helmets", "Shields", "Jewelry", "Food", "House plans", "Unclassified"];
  var BATCH = 120;           // cards are added as you scroll; thousands at once would stall the game's browser
  var plates = window.HEP_PLATES || [];
  var total = 0, scanning = false, tab = "folio";
  var learned = [], started = [], isLearned = {};
  var recentRank = {};       // index -> 0 for the last learned
  var unseen = {};           // index -> true: learned since the portfolio was last opened
  var progress = {};         // index -> [done, needed], in schematics or in hours of study
  var inHours = false;       // recipes are learned by study
  var pick = { sort: "new", set: "", type: "", status: "progress", group: "" };
  var drawn = 0;
  var shown = [], current = -1;
  var temperLevels = window.HEP_TEMPER || null;   // item name -> Smithing level; only when the patch requires levels
  var TEMPER_FLOOR = 14;                          // the game itself improves nothing below this Smithing skill
  var ladder = window.HEP_LADDER || "Smithing";   // what the levels count: the skill, or a skill tree's own level
  var skillLadder = ladder === "Smithing";
  if (temperLevels) pick.sort = "level";

  var $ = function (id) { return document.getElementById(id); };
  var hep = function (name, arg) { if (typeof window[name] === "function") window[name](arg || ""); };
  function plate(i) { return plates[i] || ["Recipe " + i, "Armor", FALLBACK, "Generic", "?"]; }
  var moves = {};            // item id -> the kind the player chose
  try { moves = JSON.parse(window.localStorage.getItem("hepMoves")) || {}; } catch (e) { moves = {}; }
  function idOf(i) { var p = plate(i); return p[5] || p[4] + "|" + p[0]; }
  function typeOf(i) { return moves[idOf(i)] || plate(i)[1]; }
  function groupOf(i) { return GROUPS[typeOf(i)] || "Unclassified"; }
  var dirty = false, scrollAt = 0;
  function label(t) { return LABELS[t] || t; }
  function byName(a, b) { return plate(a)[0].localeCompare(plate(b)[0]); }
  function rank(i) { return i in recentRank ? recentRank[i] : 100000; }
  function byNewest(a, b) { return rank(a) - rank(b) || byName(a, b); }
  function levelOf(i) { return +plate(i)[6] || 0; }
  function craftText(level) { return level ? ladder + " " + level : "no level needed"; }
  function temperText(level) {
    if (skillLadder) return "Smithing " + level;
    return (level ? ladder + " " + level + ", and " : "") + "Smithing " + TEMPER_FLOOR;
  }
  function byLevel(a, b) {
    return GROUP_ORDER.indexOf(groupOf(a)) - GROUP_ORDER.indexOf(groupOf(b)) ||
      label(typeOf(a)).localeCompare(label(typeOf(b))) || levelOf(a) - levelOf(b) || byName(a, b);
  }
  function heading(i) { return label(typeOf(i)) + " \u00b7 " + craftText(levelOf(i)); }
  // null when the item cannot be tempered
  function temperOf(name) {
    return temperLevels && Object.prototype.hasOwnProperty.call(temperLevels, name)
      ? (skillLadder ? Math.max(TEMPER_FLOOR, temperLevels[name]) : temperLevels[name]) : null;
  }

  function bits(text, limit) {
    var words = text ? text.split(",") : [], out = [];
    for (var w = 0; w < words.length; w++) {
      var v = parseInt(words[w], 10) || 0;
      for (var k = 0; k < 30 && v > 0; k++) {
        if (v % 2 === 1 && w * 30 + k < limit) out.push(w * 30 + k);
        v = Math.floor(v / 2);
      }
    }
    return out;
  }

  function el(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text != null) e.textContent = text;
    return e;
  }

  // a drawing removed after patching falls back to the plain page
  function setDrawing(img, i) {
    img.onerror = function () { img.onerror = null; img.src = FALLBACK; };
    // a moved schematic with no drawing of its own takes the drawing of its new kind, if there is one
    var p = plate(i);
    img.src = moves[idOf(i)] && p[3] === "Generic" ? "drawings/Generic/" + moves[idOf(i)] + ".png" : p[2];
    img.alt = plate(i)[0];
  }

  // a row of buttons that works as a single choice (<select> popups are not reliable in game)
  function choice(id, key, render) {
    $(id).addEventListener("click", function (e) {
      var b = e.target;
      if (b.tagName !== "BUTTON") return;
      pick[key] = b.dataset.v;
      var all = $(id).children;
      for (var k = 0; k < all.length; k++) all[k].className = all[k].dataset.v === pick[key] ? "on" : "";
      render();
    });
  }

  function showScanning() {
    var n = document.querySelectorAll(".scanning");
    for (var k = 0; k < n.length; k++) n[k].hidden = !scanning;
  }

  // ---------------------------------------------------------------- tabs

  window.hepShowTab = function (name) {
    name = String(name || "").toLowerCase();
    var button = $("tabs").querySelector('[data-tab="' + name + '"]');
    if (!button || button.hidden) name = "folio";
    tab = name;
    ["folio", "recipes", "study", "settings"].forEach(function (t) { $("tab-" + t).hidden = t !== name; });
    var b = $("tabs").children;
    for (var k = 0; k < b.length; k++) b[k].className = b[k].dataset.tab === name ? "on" : "";
    if (name === "folio") closePage();
    else hep("hepTab", name);                 // Papyrus sends this tab's data
    if (name === "recipes") renderRecipes();
    if (name === "settings") renderTotals();
  };
  $("tabs").addEventListener("click", function (e) {
    if (e.target.dataset && e.target.dataset.tab) window.hepShowTab(e.target.dataset.tab);
  });
  $("close").addEventListener("click", function () { hep("hepClose"); });

  // ---------------------------------------------------------------- what is learned

  window.hepSetLearned = function (payload) {
    var p = String(payload || "").split("|");
    total = parseInt(p[0], 10) || 0;
    scanning = p[1] !== "1";
    learned = bits(p[2], total);
    started = bits(p[3], total);
    isLearned = {};
    learned.forEach(function (i) { isLearned[i] = true; });
    var recent = String(p[4] || "0:").split(":");
    var fresh = parseInt(recent[0], 10) || 0;
    recentRank = {};
    unseen = {};
    (recent[1] || "").split(",").filter(Boolean).forEach(function (s, k) {
      recentRank[+s] = k;
      if (k < fresh) unseen[+s] = true;
    });
    if (total !== plates.length && window.console) {
      console.warn("Hephaestus: the game has " + total + " schematics but plates.js has " + plates.length +
        ". Run the patcher again so the names match.");
    }
    $("count").textContent = learned.length + " of " + total + " learned";
    showScanning();
    renderTypes();
    renderGrid();
    if (tab === "recipes") renderRecipes();
    if (tab === "settings") renderTotals();
  };

  // ---------------------------------------------------------------- Portfolio

  // top row: the groups you have something in; second row: the kinds inside the chosen group
  function renderTypes() {
    var sets = {}, kinds = {};
    learned.forEach(function (i) {
      var g = groupOf(i), t = typeOf(i);
      sets[g] = (sets[g] || 0) + 1;
      if (g === pick.set) kinds[t] = (kinds[t] || 0) + 1;
    });
    if (pick.set && !sets[pick.set]) pick.set = "";
    if (pick.type && !kinds[pick.type]) pick.type = "";
    function fill(box, rows, chosen) {
      box.innerHTML = "";
      rows.forEach(function (r) {
        var b = el("button", r[0] === chosen ? "on" : "", r[1]);
        b.type = "button";
        b.dataset.v = r[0];
        box.appendChild(b);
      });
    }
    fill($("sets"), [["", "All (" + learned.length + ")"]].concat(GROUP_ORDER.filter(function (g) { return sets[g]; })
      .map(function (g) { return [g, g + " (" + sets[g] + ")"]; })), pick.set);
    var names = Object.keys(kinds).sort(function (a, b) { return label(a).localeCompare(label(b)); });
    $("types").hidden = !pick.set || names.length < 2;
    fill($("types"), [["", "Everything here"]].concat(names.map(function (t) { return [t, label(t) + " (" + kinds[t] + ")"]; })), pick.type);
  }

  function addCards(upTo) {
    var grid = $("grid");
    for (; drawn < Math.min(upTo, shown.length); drawn++) {
      var i = shown[drawn];
      if (pick.sort === "level" && (drawn === 0 || heading(shown[drawn - 1]) !== heading(i)))
        grid.appendChild(el("h3", "heading", heading(i)));
      var card = el("button", "card");
      card.type = "button";
      card.dataset.i = i;
      var img = el("img");
      setDrawing(img, i);
      card.appendChild(img);
      card.appendChild(el("span", "title", plate(i)[0]));
      if (pick.sort !== "level" && levelOf(i)) {       // the grouped view says it in the heading
        card.className = "card with-level";
        card.appendChild(el("span", "level", craftText(levelOf(i))));
      }
      if (unseen[i]) card.appendChild(el("span", "badge", "New"));
      grid.appendChild(card);
    }
  }

  function renderGrid() {
    var q = $("search").value.trim().toLowerCase();
    shown = learned.filter(function (i) {
      var p = plate(i);
      return (!pick.set || groupOf(i) === pick.set) && (!pick.type || typeOf(i) === pick.type) &&
        (!q || p[0].toLowerCase().indexOf(q) !== -1);
    }).sort(pick.sort === "new" ? byNewest : pick.sort === "level" ? byLevel : byName);
    $("grid").innerHTML = "";
    $("grid").scrollTop = 0;
    drawn = 0;
    addCards(BATCH);
    $("empty").hidden = shown.length > 0;
    $("empty").textContent = learned.length === 0
      ? "Nothing here yet. Each pattern you learn, from schematics or study, is added to your portfolio."
      : "Nothing matches.";
  }

  $("grid").addEventListener("scroll", function () {
    var g = $("grid");
    if (g.scrollTop + g.clientHeight > g.scrollHeight - g.clientHeight) addCards(drawn + BATCH);
  });

  function openPage(i) {
    current = i;
    if (!$("gallery").hidden) scrollAt = $("grid").scrollTop;
    $("mover").hidden = true;
    var p = plate(i);
    $("name").textContent = p[0];
    $("meta").textContent = label(typeOf(i)) + (moves[idOf(i)] ? " (moved here by you)" : "");
    $("from").textContent = "From " + p[4] + (p[3] === "Generic" ? "" : " \u00b7 community drawing");
    var temper = temperOf(p[0]);
    $("needs").hidden = !temperLevels;
    $("needs").textContent = "To craft: " + craftText(levelOf(i)) +
      (temper === null ? "" : "\nTo temper: " + temperText(temper));
    setDrawing($("drawing"), i);
    $("gallery").hidden = true;
    $("page").hidden = false;
    $("back").focus();
  }

  function closePage() {
    if ($("page").hidden) return;
    $("page").hidden = true;
    $("mover").hidden = true;
    $("gallery").hidden = false;
    if (dirty) {                 // something was moved: rebuild, and stay where the player was
      dirty = false;
      var had = drawn;
      renderTypes();
      renderGrid();
      addCards(had);
      $("grid").scrollTop = scrollAt;
    }
    addCards(shown.indexOf(current) + 1);
    var card = $("grid").querySelector('[data-i="' + current + '"]');
    if (card) card.focus();
  }

  function turn(step) {
    var at = shown.indexOf(current);
    if (at < 0 || !shown.length) return;
    openPage(shown[(at + step + shown.length) % shown.length]);
  }

  // ---------------------------------------------------------------- moving a schematic

  function openMover() {
    var box = $("kinds");
    box.innerHTML = "";
    GROUP_ORDER.forEach(function (g) {
      var kinds = Object.keys(GROUPS).filter(function (t) { return GROUPS[t] === g; });
      if (!kinds.length) return;
      box.appendChild(el("h3", "", g));
      var row = el("div", "choice");
      kinds.forEach(function (t) {
        var b = el("button", t === typeOf(current) ? "on" : "", label(t));
        b.type = "button";
        b.dataset.v = t;
        row.appendChild(b);
      });
      box.appendChild(row);
    });
    $("unmove").hidden = !moves[idOf(current)];
    $("mover").hidden = false;
  }

  function moveTo(kind) {
    var id = idOf(current);
    if (kind && kind !== plate(current)[1]) moves[id] = kind;
    else delete moves[id];
    try { window.localStorage.setItem("hepMoves", JSON.stringify(moves)); } catch (e) { }
    dirty = true;
    openPage(current);
    $("move").focus();
  }

  $("move").addEventListener("click", openMover);
  $("kinds").addEventListener("click", function (e) { if (e.target.tagName === "BUTTON") moveTo(e.target.dataset.v); });
  $("unmove").addEventListener("click", function () { moveTo(""); });
  $("cancel").addEventListener("click", function () { $("mover").hidden = true; $("move").focus(); });

  $("grid").addEventListener("click", function (e) {
    var card = e.target.closest ? e.target.closest("button.card") : null;
    if (card) openPage(+card.dataset.i);
  });
  choice("sort", "sort", renderGrid);
  choice("sets", "set", function () { pick.type = ""; renderTypes(); renderGrid(); });
  choice("types", "type", renderGrid);
  $("search").addEventListener("input", renderGrid);
  $("back").addEventListener("click", closePage);
  $("prev").addEventListener("click", function () { turn(-1); });
  $("next").addEventListener("click", function () { turn(1); });

  document.addEventListener("keydown", function (e) {
    if (tab !== "folio" || e.target === $("search")) return;
    if (!$("mover").hidden) {
      if (e.key === "Backspace") { $("mover").hidden = true; $("move").focus(); e.preventDefault(); }
      return;
    }
    if (!$("page").hidden) {
      if (e.key === "ArrowLeft") { turn(-1); e.preventDefault(); }
      else if (e.key === "ArrowRight") { turn(1); e.preventDefault(); }
      else if (e.key === "Backspace") { closePage(); e.preventDefault(); }
      return;
    }
    var step = e.key === "ArrowLeft" ? -1 : e.key === "ArrowRight" ? 1 : 0;
    var cards = $("grid").querySelectorAll("button.card");   // headings sit between them
    if (!cards.length) return;
    var at = Array.prototype.indexOf.call(cards, document.activeElement);
    var vertical = e.key === "ArrowUp" ? -1 : e.key === "ArrowDown" ? 1 : 0;
    if (!step && !vertical) return;
    var to = at + step;
    if (vertical && at >= 0) {       // rows differ in length under headings, so go by position
      var from = cards[at], best = null, bestRow = 0;
      for (var k = at + vertical; k >= 0 && k < cards.length; k += vertical) {
        var c = cards[k];
        if (c.offsetTop === from.offsetTop) continue;
        if (best !== null && c.offsetTop !== bestRow) break;
        if (best === null || Math.abs(c.offsetLeft - from.offsetLeft) < Math.abs(cards[best].offsetLeft - from.offsetLeft)) best = k;
        bestRow = c.offsetTop;
      }
      to = best === null ? at : best;
    }
    to = at < 0 ? 0 : Math.max(0, Math.min(cards.length - 1, to));
    cards[to].focus();
    if (to >= cards.length - 1) addCards(drawn + BATCH);
    e.preventDefault();
  });

  // ---------------------------------------------------------------- Recipes

  window.hepBeginProgress = function (unit) {
    inHours = String(unit || "").toLowerCase() === "hours";
    progress = {};
    $("r-loading").hidden = false;
  };
  window.hepAddProgress = function (chunk) {
    String(chunk || "").split(";").forEach(function (row) {
      var f = row.split(":");
      if (f.length === 3) progress[+f[0]] = [+f[1], +f[2]];
    });
    if (tab === "recipes") renderRecipes();
  };
  window.hepEndProgress = function () { $("r-loading").hidden = true; if (tab === "recipes") renderRecipes(); };

  function renderRecipes() {
    var q = $("r-search").value.trim().toLowerCase();
    var unfinished = started.filter(function (i) { return !isLearned[i]; });
    var pool = pick.status === "learned" ? learned : pick.status === "progress" ? unfinished : learned.concat(unfinished);
    var rows = pool.filter(function (i) {
      return (!pick.group || groupOf(i) === pick.group) && (!q || plate(i)[0].toLowerCase().indexOf(q) !== -1);
    }).sort(function (a, b) { return levelOf(a) - levelOf(b) || byName(a, b); });
    var ol = $("r-list");
    ol.innerHTML = "";
    rows.forEach(function (i) {
      var li = el("li");
      var val = el("span", "val");
      if (isLearned[i]) {
        val.textContent = "Learned";
      } else if (progress[i]) {
        var have = progress[i][0], need = Math.max(1, progress[i][1]);
        val.textContent = inHours ? Math.max(0, need - have) + " h of study left" : have + " / " + need + " schematics";
        var bar = el("span", "bar-track"), fill = el("i");
        fill.style.width = Math.min(100, Math.round(100 * have / need)) + "%";
        bar.appendChild(fill);
        val.appendChild(bar);
      } else {
        val.textContent = "In progress";
      }
      li.appendChild(el("span", "", plate(i)[0] + (temperLevels ? " \u00b7 " + craftText(levelOf(i)) : "")));
      li.appendChild(val);
      ol.appendChild(li);
    });
    $("r-count").textContent = rows.length + " listed";
  }
  choice("r-status", "status", renderRecipes);
  choice("r-group", "group", renderRecipes);
  $("r-search").addEventListener("input", renderRecipes);

  // ---------------------------------------------------------------- Study

  var studied = [];          // rows as they arrive, newest first
  function studyRow(name, text) {
    var li = el("li");
    li.appendChild(el("span", "", name));
    li.appendChild(el("span", "val", text));
    $("s-list").appendChild(li);
  }
  window.hepBeginStudy = function (mode) {
    $("s-list").innerHTML = "";
    studied = [];
    $("s-head").textContent = String(mode).toLowerCase() === "off" ? "Tempering study is off in this patch." : "Reading studied items...";
  };
  window.hepAddStudy = function (row) {
    var s = String(row || ""), b = s.lastIndexOf("|"), a = s.lastIndexOf("|", b - 1);
    if (a < 0) return;
    var name = s.slice(0, a), text = s.slice(a + 1, b);
    if (temperLevels) studied.push({ name: name, text: text, level: temperOf(name), at: studied.length });
    else studyRow(name, text);
  };
  // with levels required, tempering is grouped by the level it needs
  function groupStudied() {
    var last = false;
    studied.sort(function (x, y) {
      return (x.level === null ? 1000 : x.level) - (y.level === null ? 1000 : y.level) || x.at - y.at;
    }).forEach(function (r) {
      if (r.level !== last) {
        $("s-list").appendChild(el("li", "heading", r.level === null ? "Not temperable"
          : "Tempering needs " + (r.level ? ladder + " " + r.level : "no " + ladder + " level")));
        last = r.level;
      }
      studyRow(r.name, r.text);
    });
  }
  window.hepEndStudy = function (count) {
    var n = parseInt(count, 10) || 0;
    if (temperLevels) groupStudied();
    $("s-head").textContent = n === 0 ? "Nothing studied yet. Use the Study Item power."
      : n + " items studied, " + (temperLevels ? "by the level tempering needs" : "newest first") +
        (temperLevels && !skillLadder ? " (the game also needs Smithing " + TEMPER_FLOOR + " to improve anything)" : "") + (n > 300 ? " (the newest 300 are shown)" : "") + ".";
  };

  // ---------------------------------------------------------------- Settings

  var showOther = false;
  window.hepSetSettings = function (payload) {
    var p = String(payload || "").split("|");
    showOther = p[1] === "1";
    $("set-other").hidden = p[0] !== "1";
    $("set-other").textContent = "Other mods' breakdown recipes at the smelter: " + (showOther ? "shown" : "hidden");
    var pct = parseInt(p[2], 10) || 0;
    $("scan-state").textContent = pct >= 100 ? "Scan done" : "Scanning, " + pct + "% (continues while this window is closed)";
    $("tabs").querySelector('[data-tab="study"]').hidden = p[3] !== "1";
    renderTotals();
  };
  function renderTotals() {
    var inProgress = started.filter(function (i) { return !isLearned[i]; }).length;
    var dl = $("totals");
    dl.innerHTML = "";
    [["Craftable items with a schematic", total], ["Recipes learned", learned.length], ["Recipes in progress", inProgress]]
      .forEach(function (r) { dl.appendChild(el("dt", "", r[0])); dl.appendChild(el("dd", "", String(r[1]))); });
  }
  $("set-other").addEventListener("click", function () { hep("hepSetting", "showOther=" + (showOther ? "0" : "1")); });
  $("rescan").addEventListener("click", function () { $("scan-state").textContent = "Rescans after you close this window"; hep("hepRescan"); });

  if (temperLevels) {
    $("by-level").hidden = false;
    var sorts = $("sort").children;
    for (var k = 0; k < sorts.length; k++) sorts[k].className = sorts[k].dataset.v === pick.sort ? "on" : "";
  }
  window.hepShowTab("folio");
  renderGrid();
})();
