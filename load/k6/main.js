// Entry point of the load suite: `k6 run -e PROFILE=<smoke|load|stress|spike|soak|breakpoint> main.js`.
// See load/README.md for the workload model, the SLOs and how to read the results.
import { MODEL, PROFILE, RESULTS_DIR } from "./lib/config.js";
import { seed, unseed } from "./lib/seed.js";
import { scenarios, userCount } from "./profiles.js";
import { generationMs, thresholds } from "./slo.js";

export { browse } from "./scenarios/browse.js";
export { write } from "./scenarios/write.js";
export { chat } from "./scenarios/chat.js";
export { search } from "./scenarios/search.js";
export { auth } from "./scenarios/auth.js";

export const options = {
  scenarios,
  thresholds,
  // A VU is a member who stays signed in: keep its session cookie across iterations.
  noCookiesReset: true,
  setupTimeout: "10m",
  teardownTimeout: "2m",
  summaryTrendStats: ["avg", "min", "med", "max", "p(90)", "p(95)", "p(99)"],
  userAgent: "sentium-load/1.0 (k6)",
  tags: { profile: PROFILE },
};

export function setup() {
  return { ...seed(userCount), model: MODEL };
}

export function teardown(data) {
  unseed(data);
}

/** slo.js gives breakdown-only metrics this placeholder threshold; they are reported, not judged. */
const BREAKDOWN_ONLY = "max>=0";

const pad = (value, width) => String(value).padEnd(width);
const ms = (value) => (value === undefined ? "-" : `${value.toFixed(1)} ms`);

/** One row per metric that carries a threshold, objectives first. */
function rows(data) {
  const result = [];
  for (const [name, metric] of Object.entries(data.metrics)) {
    if (!metric.thresholds) {
      continue;
    }
    const objectives = Object.keys(metric.thresholds).filter((threshold) => threshold !== BREAKDOWN_ONLY);
    const values = metric.values;
    result.push({
      name,
      objective: objectives.join(", "),
      p95: ms(values["p(95)"]),
      p99: ms(values["p(99)"]),
      volume:
        values.count !== undefined
          ? values.count
          : values.rate !== undefined
            ? `${(values.rate * 100).toFixed(2)}%`
            : "",
      result:
        objectives.length === 0
          ? "info"
          : Object.entries(metric.thresholds).some(([, threshold]) => !threshold.ok)
            ? "FAIL"
            : "ok",
    });
  }
  return result.sort((a, b) => (a.result === "info") - (b.result === "info") || a.name.localeCompare(b.name));
}

function totals(data) {
  const iterations = data.metrics.iterations ? data.metrics.iterations.values : {};
  const requests = data.metrics.http_reqs ? data.metrics.http_reqs.values : {};
  const seconds = (data.state && data.state.testRunDurationMs ? data.state.testRunDurationMs : 0) / 1000;
  return (
    `${requests.count ?? 0} requests (${(requests.rate ?? 0).toFixed(1)}/s), ` +
    `${iterations.count ?? 0} iterations, ${Math.round(seconds / 60)} min`
  );
}

const heading = () => `profile ${PROFILE}, simulated generation ${Math.round(generationMs)} ms per answer`;

/** A compact, dependency-free console summary (jslib's textSummary would be a runtime download). */
function textSummary(data) {
  const lines = [`\nSentium load test - ${heading()}\n`];
  lines.push(`${pad("metric", 46)}${pad("p95", 14)}${pad("p99", 14)}${pad("count/rate", 14)}result`);
  for (const row of rows(data)) {
    lines.push(`${pad(row.name, 46)}${pad(row.p95, 14)}${pad(row.p99, 14)}${pad(row.volume, 14)}${row.result}`);
  }
  lines.push(`\n${totals(data)}`);
  return `${lines.join("\n")}\n`;
}

/** The same results as a Markdown table, for the CI job summary. */
function markdownSummary(data) {
  const table = rows(data).map((row) => {
    const result = row.result === "FAIL" ? "**FAIL**" : row.result;
    return `| \`${row.name}\` | ${row.objective || "-"} | ${row.p95} | ${row.p99} | ${row.volume} | ${result} |`;
  });
  return [
    `Results (${heading()}): ${totals(data)}`,
    "",
    "| metric | objective | p95 | p99 | count/rate | result |",
    "| --- | --- | ---: | ---: | ---: | --- |",
    ...table,
    "",
  ].join("\n");
}

export function handleSummary(data) {
  return {
    stdout: textSummary(data),
    [`${RESULTS_DIR}/${PROFILE}-summary.json`]: JSON.stringify(data, null, 2),
    [`${RESULTS_DIR}/${PROFILE}-results.md`]: markdownSummary(data),
  };
}
