const EXACT_LIMIT = 10n ** 200n;
const numberPattern = /^(?:\d+(?:\.\d*)?|\.\d+)(?:[Ee][+-]?\d+)?/;
const identifierPattern = /^[a-zA-Z][a-zA-Z0-9]*/;

export function calculate(source, { degrees = true, ans = 0 } = {}) {
  if (source.length > 420) throw new Error("Expression is too long.");
  const input = source.replaceAll("×", "*").replaceAll("÷", "/").replaceAll("−", "-")
    .replaceAll("π", "pi").replaceAll("√", "sqrt").replaceAll("²", "^2").replaceAll("³", "^3");
  let position = 0;
  let token = next();
  const result = expression();
  if (token.type !== "end") throw new Error("Check the expression near " + token.text + ".");
  return result;

  function next() {
    while (/\s/.test(input[position] ?? "")) position++;
    if (position === input.length) return { type: "end", text: "" };
    const rest = input.slice(position);
    const number = rest.match(numberPattern);
    const identifier = rest.match(identifierPattern);
    const text = number?.[0] ?? identifier?.[0] ?? rest[0];
    position += text.length;
    return { type: number ? "number" : identifier ? "name" : text, text };
  }

  function take() {
    const current = token;
    token = next();
    return current.text;
  }

  function expect(type, message) {
    if (token.type !== type) throw new Error(message);
    take();
  }

  function expression(minimum = 0) {
    let left = primary();
    while (true) {
      const implicit = ["(", "number", "name"].includes(token.type);
      const operator = implicit ? "*" : token.type;
      const priority = { "+": 1, "-": 1, "*": 2, "/": 2, "^": 4, "!": 5, "%": 5 }[operator];
      if (!priority || priority < minimum) return left;
      if (!implicit) take();
      if (operator === "!" || operator === "%") {
        left = operator === "!" ? factorial(left) : combine("/", left, rational(100n));
        continue;
      }
      const right = expression(operator === "^" ? priority : priority + 1);
      left = combine(operator, left, right);
    }
  }

  function primary() {
    if (token.type === "+" || token.type === "-") {
      const negative = take() === "-";
      const value = expression(3);
      return negative ? combine("*", rational(-1n), value) : value;
    }
    if (token.type === "number") return literal(take());
    if (token.type === "(") {
      take();
      const value = expression();
      expect(")", "Close the parenthesis.");
      return value;
    }
    if (token.type === "name") {
      const name = take().toLowerCase();
      if (name === "pi") return float(Math.PI);
      if (name === "e") return float(Math.E);
      if (name === "ans") return typeof ans === "number" ? float(ans) : ans;
      expect("(", "Enter a function followed by parentheses.");
      const args = [expression()];
      while (token.type === ",") {
        take();
        args.push(expression());
      }
      expect(")", "Close the function parenthesis.");
      return call(name, args, degrees);
    }
    throw new Error("Enter a number or function.");
  }
}

function literal(text) {
  const [digits, exponent = "0"] = text.toLowerCase().split("e");
  const scale = (digits.split(".")[1]?.length ?? 0) - Number(exponent);
  if (digits.length > 200 || Math.abs(scale) > 200) return float(Number(text));
  const numerator = BigInt(digits.replace(".", ""));
  return scale >= 0 ? rational(numerator, 10n ** BigInt(scale))
    : rational(numerator * 10n ** BigInt(-scale));
}

function float(value) {
  if (Number.isNaN(value)) throw new Error("Outside the function’s domain.");
  if (!Number.isFinite(value)) throw new Error("Result is outside the supported range.");
  return { value };
}

function rational(numerator, denominator = 1n) {
  if (denominator === 0n) throw new Error("Cannot divide by zero.");
  if (denominator < 0n) {
    numerator = -numerator;
    denominator = -denominator;
  }
  let a = numerator < 0n ? -numerator : numerator;
  let b = denominator;
  while (b !== 0n) [a, b] = [b, a % b];
  numerator /= a;
  denominator /= a;
  const value = float(ratio(numerator, denominator)).value;
  return numerator > -EXACT_LIMIT && numerator < EXACT_LIMIT && denominator < EXACT_LIMIT
    ? { value, numerator, denominator } : { value };
}

function ratio(numerator, denominator) {
  const a = Number(numerator);
  const b = Number(denominator);
  if (Number.isFinite(a) && Number.isFinite(b)) return a / b;
  const digits = (numerator < 0n ? -numerator : numerator).toString();
  const divisor = denominator.toString();
  const head = text => Number(text[0] + "." + text.slice(1, 17));
  return Number((numerator < 0n ? "-" : "") + (head(digits) / head(divisor)) +
    "e" + (digits.length - divisor.length));
}

function combine(operator, left, right) {
  const a = left.value;
  const b = right.value;
  const n = left.numerator;
  const d = left.denominator;
  const m = right.numerator;
  const q = right.denominator;
  if (operator === "/" && b === 0 && m !== 0n) return float(a / b);
  if (n !== undefined && m !== undefined) {
    if (operator === "+") return rational(n * q + m * d, d * q);
    if (operator === "-") return rational(n * q - m * d, d * q);
    if (operator === "*") return rational(n * m, d * q);
    if (operator === "/") return rational(n * q, d * m);
    if (operator === "^" && q === 1n && m >= -128n && m <= 128n &&
        (d.toString().length + n.toString().length) * Math.abs(b) < 300) {
      return m < 0n ? rational(d ** -m, n ** -m) : rational(n ** m, d ** m);
    }
  }
  if (operator === "/" && b === 0) throw new Error("Cannot divide by zero.");
  if (operator === "+") return float(a + b);
  if (operator === "-") return float(a - b);
  if (operator === "*") return float(a * b);
  if (operator === "/") return float(a / b);
  return float(a ** b);
}

function factorial({ value }) {
  if (!Number.isInteger(value) || value < 0 || value > 170) {
    throw new Error("Factorial needs a whole number from 0 to 170.");
  }
  let product = 1n;
  for (let factor = 2n; factor <= BigInt(value); factor++) product *= factor;
  return rational(product);
}

function count(name, n, r) {
  const combination = name === "ncr";
  if (![n, r].every(Number.isSafeInteger) || r < 0 || n < r || n > 1000000) {
    throw new Error("Use whole numbers with 0 ≤ r ≤ n ≤ 1,000,000.");
  }
  if (combination) r = Math.min(r, n - r);
  let total = 1n;
  for (let i = 1; i <= r; i++) {
    total *= BigInt(n - i + 1);
    if (combination) total /= BigInt(i);
    if (total.toString().length > 308) throw new Error("Result is outside the supported range.");
  }
  return rational(total);
}

function call(name, values, degrees) {
  const [first, second] = values;
  const x = first.value;
  const pair = ["ncr", "npr", "root", "mod", "logbase"].includes(name);
  if (values.length !== (pair ? 2 : 1)) throw new Error(pair ? "Enter two values separated by a comma." : "Enter one value.");
  const angle = degrees ? x * (Math.PI / 180) : x;
  const fromRadians = value => degrees ? value * (180 / Math.PI) : value;
  if (name === "sin") return float(Math.sin(angle));
  if (name === "cos") return float(Math.cos(angle));
  if (name === "tan") {
    if (Math.abs(Math.cos(angle)) < 1e-14) throw new Error("Tangent is undefined at this angle.");
    return float(Math.tan(angle));
  }
  if (name === "asin") return float(fromRadians(Math.asin(x)));
  if (name === "acos") return float(fromRadians(Math.acos(x)));
  if (name === "atan") return float(fromRadians(Math.atan(x)));
  const operations = {
    sqrt: Math.sqrt, cbrt: Math.cbrt, log: Math.log10, ln: Math.log, exp: Math.exp,
    sinh: Math.sinh, cosh: Math.cosh, tanh: Math.tanh, abs: Math.abs,
    floor: Math.floor, ceil: Math.ceil, round: Math.round
  };
  if (Object.hasOwn(operations, name)) return float(operations[name](x));
  if (name === "ncr" || name === "npr") return count(name, x, second.value);
  if (name === "root") {
    const y = second.value;
    if (y === 0) throw new Error("The root degree cannot be zero.");
    return float(x < 0 && Number.isInteger(y) && Math.abs(y % 2) === 1 ? -((-x) ** (1 / y)) : x ** (1 / y));
  }
  if (name === "mod") {
    if (second.value === 0) throw new Error("Cannot divide by zero.");
    return float(x % second.value);
  }
  if (name === "logbase") {
    if (second.value <= 0 || second.value === 1) throw new Error("Use a positive logarithm base other than 1.");
    return float(Math.log(x) / Math.log(second.value));
  }
  throw new Error("Unknown function: " + name + ".");
}

export function displayValue(result, decimal = false, format = "norm") {
  if (!decimal && result.denominator > 1n) {
    const exact = `${result.numerator}/${result.denominator}`;
    if (exact.length <= 28) return exact;
  }
  const rounded = Number(result.value.toPrecision(13));
  if (format === "sci") return rounded.toExponential().replace("e+", "e");
  if (format === "eng" && rounded !== 0) {
    const [mantissa, scientific] = rounded.toExponential().split("e").map(Number);
    const exponent = Math.floor(scientific / 3) * 3;
    const coefficient = Number((mantissa * 10 ** (scientific - exponent)).toPrecision(13));
    return `${coefficient}e${exponent}`;
  }
  if (format === "eng") return "0e0";
  return String(rounded);
}
