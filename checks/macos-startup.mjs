import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { mkdtemp, readFile, rm } from "node:fs/promises";
import os from "node:os";
import path from "node:path";
import { once } from "node:events";
import { setTimeout as delay } from "node:timers/promises";

const [executable, ...args] = process.argv.slice(2);
if (!executable) throw new Error("Pass the Electron executable followed by any application arguments.");

const profile = await mkdtemp(path.join(os.tmpdir(), "daybreak-startup-"));
const child = spawn(executable, [...args, `--user-data-dir=${profile}`, "--remote-debugging-port=0"], {
  stdio: ["ignore", "inherit", "inherit"], windowsHide: true, detached: process.platform !== "win32"
});
const ended = once(child, "exit");
let launchError;
child.on("error", error => { launchError = error; });
ended.catch(() => {});

async function waitFor(message, read) {
  const deadline = Date.now() + 45000;
  while (Date.now() < deadline) {
    if (launchError) throw launchError;
    if (child.exitCode !== null) throw new Error(`Daybreak exited with code ${child.exitCode}.`);
    const value = await read();
    if (value) return value;
    await delay(200);
  }
  throw new Error(message);
}

try {
  const port = await waitFor("Electron never finished starting.", async () => {
    try {
      return (await readFile(path.join(profile, "DevToolsActivePort"), "utf8")).split("\n")[0];
    } catch (error) {
      if (error.code !== "ENOENT") throw error;
    }
  });
  async function targets() {
    try {
      return await (await fetch(`http://127.0.0.1:${port}/json/list`, {
        signal: AbortSignal.timeout(5000)
      })).json();
    } catch (error) {
      if (error.name === "TimeoutError" || error.cause?.code === "ECONNREFUSED") return [];
      throw error;
    }
  }
  const launcher = await waitFor("The Daybreak launcher document never opened.", async () =>
    (await targets()).find(target => target.url === "daybreak://launcher/index.html"));
  const socket = new WebSocket(launcher.webSocketDebuggerUrl);
  try {
    await once(socket, "open", { signal: AbortSignal.timeout(15000) });
    async function evaluate(expression) {
      const response = once(socket, "message", { signal: AbortSignal.timeout(15000) });
      socket.send(JSON.stringify({ id: 1, method: "Runtime.evaluate", params: {
        expression, returnByValue: true, awaitPromise: true
      } }));
      const [{ data }] = await response;
      const { result, error } = JSON.parse(data);
      if (error || result.exceptionDetails) throw new Error(error?.message ?? result.exceptionDetails.text);
      return result.result.value;
    }
    await waitFor("The launcher preload never became available.", () =>
      evaluate("document.querySelector('h1')?.textContent === 'Game library' && Boolean(window.daybreak)"));
    assert.deepEqual(await evaluate("window.daybreak.entries().then(games => games.map(game => game.id))"),
      ["chess", "checkers", "mini-golf", "blackjack"]);
    await evaluate("window.daybreak.calculator()");
    await waitFor("The calculator document never opened.", async () =>
      (await targets()).find(target => target.url === "daybreak://calculator/index.html"));
    console.log("Daybreak opened its library, returned all four games, and opened the calculator.");
  } finally {
    socket.close();
  }
} finally {
  // Electron's helper processes inherit the test runner's output handles on macOS.
  if (child.pid) {
    try {
      if (process.platform === "win32") child.kill();
      else process.kill(-child.pid, "SIGKILL");
    } catch (error) {
      if (error.code !== "ESRCH") throw error;
    }
  }
  await Promise.race([ended.catch(() => {}), delay(3000)]);
  await rm(profile, { recursive: true, force: true, maxRetries: 3 });
}
