import { access, mkdir, readFile, rename, writeFile } from "node:fs/promises";
import { spawn } from "node:child_process";
import path from "node:path";
import { app, BrowserWindow, dialog, ipcMain, Menu, protocol, session, shell } from "electron";

const resources = import.meta.dirname;
const library = [
  { id: "chess", title: "Chess", icon: "♞", group: "Board", author: "JFXChess",
    description: "Play chess on one Mac or take on the bundled Stockfish 18 engine.", native: true },
  { id: "checkers", title: "Checkers", icon: "◉", group: "Board", author: "wavde",
    description: "Play a friend on the same screen or challenge a computer opponent.", entry: "checkers/index.html" },
  { id: "mini-golf", title: "Mini Golf", icon: "⚑", group: "Sports", author: "Little Skies",
    description: "Aim your putt across 36 handcrafted holes on four floating islands.", entry: "little-skies.html" },
  { id: "blackjack", title: "Blackjack", icon: "♦", group: "Cards", author: "The Green Room",
    description: "Deal a hand at the green-felt table with animated cards and virtual chips.", entry: "index.html" }
];
const roots = new Map([
  ["launcher", path.join(resources, "ui")],
  ["calculator", path.join(resources, "calculator")],
  ...library.filter(game => game.entry).map(game => [game.id, path.join(resources, "games", game.id)])
]);
const types = new Map([
  [".html", "text/html; charset=utf-8"], [".css", "text/css; charset=utf-8"],
  [".js", "text/javascript; charset=utf-8"], [".mjs", "text/javascript; charset=utf-8"],
  [".svg", "image/svg+xml"], [".png", "image/png"], [".jpg", "image/jpeg"], [".webp", "image/webp"],
  [".ico", "image/x-icon"], [".json", "application/json"], [".wasm", "application/wasm"],
  [".woff", "font/woff"], [".woff2", "font/woff2"], [".ttf", "font/ttf"],
  [".mp3", "audio/mpeg"], [".ogg", "audio/ogg"]
]);
const windows = new Map();
let shortcuts = [];
let chessProcess;

protocol.registerSchemesAsPrivileged([{
  scheme: "daybreak",
  privileges: { standard: true, secure: true, supportFetchAPI: true }
}]);
app.setName("Daybreak");
const shortcutFile = path.join(app.getPath("userData"), "shortcuts.json");

async function serveOfflineFiles(request) {
  try {
    const url = new URL(request.url);
    const root = roots.get(url.hostname);
    if (!root || request.method !== "GET") return new Response(null, { status: 404 });
    const pathname = decodeURIComponent(url.pathname);
    const file = path.resolve(root, "." + pathname);
    if (!file.startsWith(root + path.sep)) return new Response(null, { status: 403 });
    const contentType = types.get(path.extname(file)) ?? "application/octet-stream";
    return new Response(await readFile(file), { headers: {
      "Content-Type": contentType,
      "Cross-Origin-Opener-Policy": "same-origin",
      "Cross-Origin-Embedder-Policy": "require-corp"
    } });
  } catch {
    return new Response(null, { status: 404 });
  }
}

function openWindow(id, title, entry, width, height, launcher = false) {
  const current = windows.get(id);
  if (current) {
    if (current.isMinimized()) current.restore();
    current.focus();
    return current;
  }
  const url = `daybreak://${id}/${entry}`;
  const window = new BrowserWindow({
    title, width, height, minWidth: launcher ? 620 : 350, minHeight: 450, show: launcher,
    backgroundColor: "#15141e",
    webPreferences: { sandbox: true, contextIsolation: true,
      ...(launcher ? { preload: path.join(resources, "preload.cjs") } : {}) }
  });
  windows.set(id, window);
  window.webContents.on("will-navigate", (event, target) => { if (target !== url) event.preventDefault(); });
  window.webContents.setWindowOpenHandler(() => ({ action: "deny" }));
  if (!launcher) window.once("ready-to-show", () => window.show());
  window.on("closed", () => windows.delete(id));
  window.loadURL(url).catch(error => dialog.showErrorBox(title, error.message));
  return window;
}

const showLauncher = () => openWindow("launcher", "Daybreak", "index.html", 1000, 660, true);
const showCalculator = () => openWindow("calculator", "Scientific Calculator | Daybreak", "index.html", 525, 670);

function fromLauncher(handler) {
  return (event, ...args) => {
    if (event.senderFrame?.url !== "daybreak://launcher/index.html") throw new Error("Invalid launcher request.");
    return handler(...args);
  };
}

function entries() {
  return [...library, ...shortcuts.map(({ id, title }) => ({ id, title, icon: "↗", group: "Installed",
    author: "Mac application", description: "Open the application from your Mac.", custom: true }))];
}

async function saveShortcuts(items) {
  await mkdir(path.dirname(shortcutFile), { recursive: true });
  const temporary = shortcutFile + ".tmp";
  await writeFile(temporary, JSON.stringify(items), "utf8");
  await rename(temporary, shortcutFile);
  shortcuts = items;
  return entries();
}

async function launchChess() {
  if (chessProcess) return;
  const folder = path.join(resources, "games", "chess");
  const java = path.join(folder, "runtime", "bin", "java");
  const jar = path.join(folder, "jfxchess.jar");
  await Promise.all([access(java), access(jar)]);
  const args = ["-Xdock:name=Chess", "-Dapple.laf.useScreenMenuBar=true",
    `-Ddaybreak.stockfish=${path.join(folder, "engine", "stockfish")}`, "-jar", jar];
  const child = spawn(java, args, { cwd: folder, stdio: "ignore" });
  await new Promise((resolve, reject) => {
    child.once("spawn", resolve);
    child.once("error", reject);
  });
  chessProcess = child;
  child.once("exit", code => {
    chessProcess = null;
    if (code) dialog.showErrorBox("Could not open Chess", "The bundled Mac Java runtime stopped during launch.");
  });
}

ipcMain.handle("daybreak:entries", fromLauncher(entries));
ipcMain.handle("daybreak:calculator", fromLauncher(() => { showCalculator(); }));
ipcMain.handle("daybreak:play", fromLauncher(async id => {
  const game = library.find(item => item.id === id);
  if (game?.native) return launchChess();
  if (game) { openWindow(game.id, game.title, game.entry, 1080, 760); return; }
  const shortcut = shortcuts.find(item => item.id === id);
  if (!shortcut) throw new Error("This application is no longer in your library.");
  await access(path.join(shortcut.path, "Contents", "Info.plist"));
  const error = await shell.openPath(shortcut.path);
  if (error) throw new Error(error);
}));
ipcMain.handle("daybreak:add", fromLauncher(async () => {
  const { canceled, filePaths } = await dialog.showOpenDialog(windows.get("launcher"), {
    title: "Add a Mac application", defaultPath: "/Applications", properties: ["openFile"],
    filters: [{ name: "Mac applications", extensions: ["app"] }]
  });
  if (canceled) return entries();
  const selected = filePaths[0];
  if (path.extname(selected).toLowerCase() !== ".app") throw new Error("Choose a Mac .app bundle.");
  await access(path.join(selected, "Contents", "Info.plist"));
  if (shortcuts.some(item => item.path === selected)) return entries();
  return saveShortcuts([...shortcuts, { id: crypto.randomUUID(), title: path.basename(selected, ".app"), path: selected }]);
}));
ipcMain.handle("daybreak:remove", fromLauncher(id => saveShortcuts(shortcuts.filter(item => item.id !== id))));

async function start() {
  protocol.handle("daybreak", serveOfflineFiles);
  session.defaultSession.webRequest.onBeforeRequest((request, callback) => {
    callback({ cancel: !/^(daybreak:|blob:|data:|about:blank$)/.test(request.url) });
  });
  session.defaultSession.setPermissionRequestHandler((contents, permission, callback) => {
    callback(permission === "clipboard-sanitized-write" && contents.getURL().startsWith("daybreak://calculator/"));
  });

  try {
    const stored = JSON.parse(await readFile(shortcutFile, "utf8"));
    shortcuts = Array.isArray(stored) ? stored.filter(item => typeof item?.path === "string" &&
      typeof item?.title === "string" && typeof item?.id === "string" && path.isAbsolute(item.path) &&
      item.path.toLowerCase().endsWith(".app")) : [];
  } catch {}

  Menu.setApplicationMenu(Menu.buildFromTemplate([
    { role: "appMenu" },
    { role: "editMenu" },
    { label: "Tools", submenu: [{ label: "Scientific Calculator", accelerator: "CommandOrControl+Shift+C", click: showCalculator }] },
    { role: "windowMenu" }
  ]));
  app.on("activate", showLauncher);
  app.on("window-all-closed", () => { if (process.platform !== "darwin") app.quit(); });
  showLauncher();
}

// Electron waits for this module to finish evaluating before it signals readiness.
app.whenReady().then(start).catch(error => {
  console.error(error);
  dialog.showErrorBox("Could not start Daybreak", error.message);
  app.exit(1);
});
