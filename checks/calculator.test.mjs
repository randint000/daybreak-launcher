import assert from "node:assert/strict";
import test from "node:test";
import { calculate, displayValue } from "../shared/calculator/engine.mjs";

const answer = expression => displayValue(calculate(expression));
const near = (actual, expected) => assert.ok(Math.abs(actual - expected) < 1e-12, actual);

test("precedence, associativity, parentheses and scientific notation", () => {
  assert.equal(answer("−2²+2^3^2"), "508");
  assert.equal(answer("2(3+4)×3E-2"), "21/50");
  assert.equal(answer("2^-3"), "1/8");
  assert.equal(answer("3! + 20% * 20"), "10");
});

test("exact fractions, decimals and Ans", () => {
  const first = calculate("1÷3 + 1÷6");
  assert.equal(displayValue(first), "1/2");
  assert.equal(displayValue(first, true), "0.5");
  assert.equal(displayValue(calculate("Ans ÷ 2", { ans: first })), "1/4");
  assert.equal(answer("0.1+0.2"), "3/10");
  const large = `(${"9".repeat(198)}÷${"8".repeat(198)})^2`;
  near(calculate(large).value, 1.265625);
});

test("degree and radian trig, roots, logs and combinatorics", () => {
  near(calculate("sin(30)").value, 0.5);
  near(calculate("sin(pi÷2)", { degrees: false }).value, 1);
  near(calculate("atan(1)").value, 45);
  assert.equal(answer("sqrt(81)+root(-27,3)+logbase(8,2)"), "9");
  assert.equal(answer("nCr(10,3)+nPr(4,2)"), "132");
  assert.equal(displayValue(calculate("0.0000123"), true, "eng"), "12.3e-6");
  assert.equal(displayValue(calculate("5e-324"), true, "eng"), "5e-324");
});

test("invalid syntax and function domains produce errors", () => {
  for (const expression of ["1/0", "tan(90)", "sqrt(-1)", "5.5!", "nCr(3,4)", "sin(", "unknown(1)", "1,2", "1e999"])
    assert.throws(() => calculate(expression));
});
