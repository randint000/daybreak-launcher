const find = id => document.getElementById(id);
const libraryPane = find("library");
const toolsPane = find("tools");
const search = find("search");
const list = find("games");
const notice = find("status");
let games = [];
let selected;
let busy = false;

function showTab(tools) {
  toolsPane.hidden = !tools;
  libraryPane.hidden = tools;
  find("tools-tab").setAttribute("aria-pressed", String(tools));
  find("library-tab").setAttribute("aria-pressed", String(!tools));
  notice.hidden = true;
}

function render() {
  const term = search.value.trim().toLowerCase();
  const visible = games.filter(game => `${game.title} ${game.author}`.toLowerCase().includes(term));
  if (!visible.some(game => game.id === selected)) selected = visible[0]?.id;
  const active = visible.find(game => game.id === selected);
  list.replaceChildren();
  for (const game of visible) {
    const button = document.createElement("button");
    button.type = "button";
    button.className = "game";
    button.setAttribute("aria-pressed", String(game.id === selected));
    const icon = document.createElement("i");
    icon.setAttribute("aria-hidden", "true");
    icon.textContent = game.icon;
    const name = document.createElement("span");
    name.textContent = game.title;
    button.append(icon, name);
    button.onclick = () => { selected = game.id; render(); };
    list.append(button);
  }
  document.querySelector(".cover").dataset.group = active?.group ?? "";
  find("title").textContent = active?.title ?? "No games found";
  find("author").textContent = active?.author ?? "";
  find("description").textContent = active?.description ?? "Try another search.";
  find("graphic").textContent = active?.icon ?? "";
  find("play").hidden = !active;
  find("remove").hidden = !active?.custom;
}

async function run(action) {
  if (busy) return;
  busy = true;
  notice.hidden = true;
  try {
    const updated = await action();
    if (Array.isArray(updated)) {
      games = updated;
      render();
    }
  } catch (error) {
    notice.textContent = error.message.replace(/^.*?Error: /, "");
    notice.hidden = false;
  } finally {
    busy = false;
  }
}

find("library-tab").onclick = () => showTab(false);
find("tools-tab").onclick = () => showTab(true);
find("calculator").onclick = () => run(() => daybreak.calculator());
find("play").onclick = () => run(() => daybreak.play(selected));
find("add").onclick = () => run(() => daybreak.add());
find("remove").onclick = () => run(() => daybreak.remove(selected));
search.oninput = render;
await run(() => daybreak.entries());
