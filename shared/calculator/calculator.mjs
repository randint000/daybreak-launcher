import { calculate, displayValue } from "./engine.mjs";

const expression = document.querySelector("#expression");
const result = document.querySelector("#result");
const errors = document.querySelector("#error");
const keys = document.querySelector("#keys");
const face = document.querySelector(".calculator");
const historyPanel = document.querySelector("#history");
const historyButton = document.querySelector("#history-toggle");
const historyList = document.querySelector("#history-list");
const storeKey = "daybreak-calculator-v1";
const formats = ["norm", "sci", "eng"];
let saved;
try { saved = JSON.parse(localStorage.getItem(storeKey)); } catch { saved = null; }
let mode = saved?.mode === "rad" ? "rad" : "deg";
let format = formats.includes(saved?.format) ? saved.format : "norm";
let history = Array.isArray(saved?.history) ? saved.history.filter(row =>
  typeof row?.expression === "string" && typeof row?.result === "string").slice(0, 30) : [];
let last = { value: 0, numerator: 0n, denominator: 1n };
let evaluated = false;
let shifted = false;
let decimal = false;
let memory = 0;

const edit = (label, text = label, secondary, kind = "") => ({ label, text, secondary, kind });
const control = (label, action, secondary, kind = "mode") => ({ label, action, secondary, kind });
const secondary = (label, text = label) => ({ label, text });
const alternate = (label, action) => ({ label, action });
const buttons = [
  control("SHIFT", "shift"), control("DEG/RAD", "angle"),
  control("S↔D", "decimal", alternate("ENG", "engineering")), control("MODE", "format"),
  control("◀", "left"), control("▶", "right"),
  edit("sin", "sin(", secondary("sin⁻¹", "asin(")), edit("cos", "cos(", secondary("cos⁻¹", "acos(")),
  edit("tan", "tan(", secondary("tan⁻¹", "atan(")), edit("log", "log(", secondary("10ˣ", "10^(")),
  edit("ln", "ln(", secondary("eˣ", "exp(")), edit("π", "π", secondary("e")),
  edit("x²", "²", secondary("x³", "³")), edit("√", "√(", secondary("∛", "cbrt(")),
  edit("xʸ", "^", secondary("ⁿ√", "root(")), edit("x⁻¹", "^(-1)", secondary("abs", "abs(")),
  edit("nCr", "ncr(", secondary("nPr", "npr(")), edit("x!", "!", secondary("mod", "mod(")),
  edit("(", "(", secondary("sinh", "sinh(")), edit(")", ")", secondary("cosh", "cosh(")),
  edit(",", ",", secondary("tanh", "tanh(")), edit("%"),
  control("DEL", "delete", undefined, "clear"), control("AC", "clear", undefined, "clear"),
  edit("7", "7", undefined, "calc-number"), edit("8", "8", undefined, "calc-number"), edit("9", "9", undefined, "calc-number"),
  edit("÷", "÷", undefined, "operator"), control("MC", "clear-memory"), control("MR", "recall-memory"),
  edit("4", "4", undefined, "calc-number"), edit("5", "5", undefined, "calc-number"), edit("6", "6", undefined, "calc-number"),
  edit("×", "×", undefined, "operator"), control("M+", "add-memory"), control("M−", "subtract-memory"),
  edit("1", "1", undefined, "calc-number"), edit("2", "2", undefined, "calc-number"), edit("3", "3", undefined, "calc-number"),
  edit("−", "−", undefined, "operator"), edit("Ans", "Ans"), edit("EXP", "E"),
  edit("0", "0", undefined, "calc-number"), edit(".", ".", undefined, "calc-number"),
  control("±", "sign", undefined, "calc-number"), edit("+", "+", undefined, "operator"),
  control("Copy", "copy"), control("=", "equals", undefined, "execute")
];

for (const button of buttons) {
  const slot = document.createElement("div");
  slot.className = "keyslot";
  const legend = document.createElement("span");
  legend.className = "secondary";
  legend.textContent = button.secondary?.label ?? "";
  const key = document.createElement("button");
  key.type = "button";
  key.className = ("key " + button.kind).trim();
  key.dataset.shift = String(Boolean(button.secondary));
  key.textContent = button.label;
  key.setAttribute("aria-label", button.label);
  if (button.action === "shift") key.setAttribute("aria-pressed", "false");
  key.addEventListener("mousedown", event => event.preventDefault());
  key.addEventListener("click", () => press(button));
  button.element = key;
  slot.append(legend, key);
  keys.append(slot);
}

function updateModes() {
  document.querySelector("#mode-light").textContent = mode.toUpperCase();
  document.querySelector("#format-light").textContent = format.toUpperCase();
  document.querySelector("#shift-light").hidden = !shifted;
  document.querySelector("#memory-light").hidden = memory === 0;
  face.classList.toggle("shifted", shifted);
  for (const button of buttons) {
    if (button.action === "shift") button.element.setAttribute("aria-pressed", String(shifted));
    if (button.secondary) button.element.setAttribute("aria-label", shifted ? button.secondary.label : button.label);
  }
}

function store() {
  try { localStorage.setItem(storeKey, JSON.stringify({ mode, format, history })); } catch {}
}

function focusAt(position) {
  expression.focus();
  expression.setSelectionRange(position, position);
}

function insert(text) {
  const fresh = evaluated && !/^[+×÷^−!%²³]/.test(text);
  if (evaluated && !fresh) expression.value = "Ans";
  if (fresh) expression.value = "";
  const start = evaluated ? expression.value.length : expression.selectionStart;
  const end = evaluated ? start : expression.selectionEnd;
  evaluated = false;
  if (expression.value.length - (end - start) + text.length > expression.maxLength) return;
  expression.setRangeText(text, start, end, "end");
  focusAt(expression.selectionStart);
  errors.hidden = true;
}

function renderResult() {
  result.textContent = displayValue(last, decimal || format !== "norm", format);
  result.scrollLeft = result.scrollWidth;
}

function evaluate() {
  const answer = expression.value.trim();
  if (!answer) return null;
  if (evaluated) return last;
  try {
    last = calculate(answer, { degrees: mode === "deg", ans: last });
    evaluated = true;
    errors.hidden = true;
    renderResult();
    history = [{ expression: answer, result: result.textContent }, ...history].slice(0, 30);
    drawHistory();
    store();
    return last;
  } catch (error) {
    errors.textContent = error.message;
    errors.hidden = false;
    return null;
  }
}

async function copyResult() {
  try { await navigator.clipboard.writeText(result.textContent); }
  catch {
    const selection = getSelection();
    const range = document.createRange();
    range.selectNodeContents(result);
    selection.removeAllRanges();
    selection.addRange(range);
  }
}

function press(button) {
  const choice = shifted && button.secondary ? button.secondary : button;
  if (button.action === "shift") {
    shifted = !shifted;
  } else {
    shifted = false;
    if (choice.text !== undefined) insert(choice.text);
    else if (choice.action === "equals") evaluate();
    else if (choice.action === "copy") void copyResult();
    else if (choice.action === "decimal") {
      decimal = !decimal;
      renderResult();
    } else if (choice.action === "angle") {
      mode = mode === "deg" ? "rad" : "deg";
      evaluated = false;
      store();
    } else if (choice.action === "format" || choice.action === "engineering") {
      format = choice.action === "engineering" ? "eng" : formats[(formats.indexOf(format) + 1) % formats.length];
      renderResult();
      store();
    } else if (choice.action === "clear") {
      evaluated = false;
      expression.value = "";
      result.textContent = "0";
      errors.hidden = true;
      focusAt(0);
    } else if (choice.action === "delete") {
      const start = expression.selectionStart;
      const end = expression.selectionEnd;
      evaluated = false;
      expression.setRangeText("", start === end ? Math.max(start - 1, 0) : start, end, "end");
      errors.hidden = true;
      focusAt(expression.selectionStart);
    } else if (choice.action === "left" || choice.action === "right") {
      evaluated = false;
      focusAt(Math.max(0, Math.min(expression.value.length,
        expression.selectionStart + (choice.action === "left" ? -1 : 1))));
    } else if (choice.action === "sign") {
      const current = evaluated ? "Ans" : expression.value;
      expression.value = current ? "−(" + current + ")" : "−";
      evaluated = false;
      focusAt(expression.value.length);
    } else if (choice.action === "clear-memory") memory = 0;
    else if (choice.action === "recall-memory") insert(memory < 0 ? "(" + memory + ")" : String(memory));
    else if (choice.action === "add-memory" || choice.action === "subtract-memory") {
      const answer = evaluate();
      if (answer) {
        const next = memory + (choice.action === "add-memory" ? answer.value : -answer.value);
        if (Number.isFinite(next)) memory = next;
      }
    }
  }
  updateModes();
}

function drawHistory() {
  historyList.replaceChildren();
  if (!history.length) {
    const empty = document.createElement("p");
    empty.textContent = "No calculations yet.";
    historyList.append(empty);
  }
  for (const row of history) {
    const item = document.createElement("button");
    item.type = "button";
    item.className = "history-entry";
    const input = document.createElement("span");
    input.textContent = row.expression;
    const output = document.createElement("b");
    output.textContent = row.result;
    item.append(input, output);
    item.addEventListener("click", () => {
      expression.value = row.expression;
      evaluated = false;
      errors.hidden = true;
      focusAt(expression.value.length);
    });
    historyList.append(item);
  }
}

document.querySelector("#clear-history").addEventListener("click", () => {
  history = [];
  store();
  drawHistory();
});
historyButton.addEventListener("click", () => {
  historyPanel.hidden = !historyPanel.hidden;
  historyButton.setAttribute("aria-expanded", String(!historyPanel.hidden));
  if (!historyPanel.hidden) historyPanel.scrollIntoView({ block: "nearest" });
});
expression.addEventListener("input", () => {
  evaluated = false;
  errors.hidden = true;
});
expression.addEventListener("keydown", event => {
  if (event.key === "Enter" || event.key === "=") {
    event.preventDefault();
    evaluate();
  } else if (event.key === "Escape") press(buttons.find(button => button.action === "clear"));
  else if (evaluated && /^[\d().+*/^%!-]$/.test(event.key) && !event.ctrlKey && !event.metaKey) {
    event.preventDefault();
    insert(event.key === "*" ? "×" : event.key === "/" ? "÷" : event.key === "-" ? "−" : event.key);
  }
});

drawHistory();
updateModes();
expression.focus();
