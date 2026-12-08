// Loads the Team Trials fixtures through the published web shell and records
// the "UmaParser load:" console line. CI serves the base and head AOT builds
// and alternates rounds. Pass --base-url and --head-url to time servers that
// are already running (two copies of the same URL measure harness noise).

import fs from "node:fs";
import http from "node:http";
import path from "node:path";
import { chromium } from "playwright";

const MIME = {
  ".html": "text/html; charset=utf-8",
  ".js": "text/javascript; charset=utf-8",
  ".mjs": "text/javascript; charset=utf-8",
  ".css": "text/css; charset=utf-8",
  ".json": "application/json",
  ".wasm": "application/wasm",
  ".svg": "image/svg+xml",
  ".dat": "application/octet-stream",
  ".dll": "application/octet-stream",
  ".blat": "application/octet-stream",
  ".pdb": "application/octet-stream",
  ".woff": "font/woff",
  ".woff2": "font/woff2",
  ".map": "application/json",
};

const args = parseArgs(process.argv.slice(2));
const rounds = Number(args.rounds ?? "7");
const warmup = Number(args.warmup ?? "1");
const outDir = path.resolve(args.out ?? "web-rounds");
const fixtures = listFixtures(args.fixtures);
if (fixtures.length < 40) {
  throw new Error(`Expected at least 40 Team Trials fixtures, found ${fixtures.length}.`);
}

fs.mkdirSync(outDir, { recursive: true });
const servers = [];
try {
  const baseUrl = args["base-url"] ?? (await listen(args["base-wwwroot"], servers));
  const headUrl = args["head-url"] ?? (await listen(args["head-wwwroot"], servers));
  await run(baseUrl, headUrl);
} finally {
  for (const server of servers) {
    await new Promise((resolve) => server.close(resolve));
  }
}

async function run(baseUrl, headUrl) {
  const browser = await chromium.launch({
    headless: true,
    args: ["--disable-dev-shm-usage", "--disable-gpu"],
  });
  const context = await browser.newContext({ viewport: { width: 1400, height: 900 } });
  const page = await context.newPage();
  const consoleLines = [];
  const loadLines = [];
  page.on("console", (message) => {
    const text = message.text();
    consoleLines.push(text);
    if (text.includes("UmaParser load:")) {
      loadLines.push(text);
    }
  });
  page.on("pageerror", (error) => {
    consoleLines.push(`PAGEERROR ${error.message}`);
  });

  try {
    for (let i = 0; i < warmup; i++) {
      await measure(page, baseUrl, loadLines, consoleLines, "warmup-base");
      await measure(page, headUrl, loadLines, consoleLines, "warmup-head");
    }

    for (let index = 0; index < rounds; index++) {
      const order = index % 2 === 0 ? ["base", "head"] : ["head", "base"];
      for (const side of order) {
        const url = side === "base" ? baseUrl : headUrl;
        const sample = await measure(page, url, loadLines, consoleLines, `${side}-${index}`);
        const destination = path.join(outDir, `${side}-${index}.json`);
        fs.writeFileSync(destination, JSON.stringify(sample) + "\n");
        console.log(
          `WEB_LOAD ${side} round=${index + 1} total=${sample.totalMs} publish=${sample.publishMs} paint=${sample.paintMs}`,
        );
      }
    }
  } catch (error) {
    const shot = path.join(outDir, "failure.png");
    const log = path.join(outDir, "failure.log");
    await page.screenshot({ path: shot, fullPage: true }).catch(() => {});
    fs.writeFileSync(log, `${error.stack || error}\n\n${consoleLines.join("\n")}\n`);
    console.error(error);
    console.error(`Wrote ${log}`);
    process.exitCode = 1;
  } finally {
    await browser.close();
  }
}

async function measure(page, url, loadLines, consoleLines, label) {
  const before = loadLines.length;
  await page.goto(url, { waitUntil: "load", timeout: 180000 });
  await page.locator("#capture-files").waitFor({ timeout: 180000 });
  await page.getByText("Drop .json captures anywhere").waitFor({ timeout: 180000 });
  const errorVisible = await page.locator("#blazor-error-ui").evaluate((element) => {
    return getComputedStyle(element).display !== "none";
  }).catch(() => false);
  if (errorVisible) {
    throw new Error(`${label}: Blazor error UI is visible at ${url}`);
  }

  await page.setInputFiles("#capture-files", fixtures);
  const deadline = Date.now() + 180000;
  while (loadLines.length === before) {
    if (Date.now() > deadline) {
      throw new Error(
        `${label}: timed out waiting for "UmaParser load:" at ${url}. Recent console:\n${consoleLines.slice(-30).join("\n")}`,
      );
    }
    await page.waitForTimeout(100);
  }

  const line = loadLines[before];
  const sample = parseLine(line);
  if (sample.added !== sample.files) {
    throw new Error(`${label}: loaded ${sample.added} of ${sample.files}. ${line}`);
  }
  return sample;
}

function parseLine(line) {
  const pick = (name) => {
    const match = line.match(new RegExp("(?:^|[\\s(])" + name + "=([0-9]+(?:\\.[0-9]+)?)"));
    if (!match) {
      throw new Error(`Missing ${name} in: ${line}`);
    }
    return Number(match[1]);
  };
  return {
    line,
    files: pick("files"),
    added: pick("added"),
    totalMs: pick("total"),
    readMs: pick("read"),
    stageMs: pick("stage"),
    publishMs: pick("publish"),
    paintMs: pick("paint"),
    bindMs: pick("bind"),
    decodeMs: pick("scenarioDecode"),
    parseMs: pick("scenarioParse"),
    modelMs: pick("model"),
  };
}

function listFixtures(root) {
  if (!root) {
    throw new Error("--fixtures is required.");
  }
  const marker = Buffer.from('"race_start_params_array"');
  const found = [];
  const walk = (directory) => {
    for (const name of fs.readdirSync(directory)) {
      const full = path.join(directory, name);
      if (fs.statSync(full).isDirectory()) {
        walk(full);
        continue;
      }
      if (!name.endsWith(".json") || name === "manifest.json") {
        continue;
      }
      const fd = fs.openSync(full, "r");
      try {
        const buffer = Buffer.alloc(8192);
        const read = fs.readSync(fd, buffer, 0, 8192, 0);
        if (buffer.subarray(0, read).includes(marker)) {
          found.push(full);
        }
      } finally {
        fs.closeSync(fd);
      }
    }
  };
  walk(path.resolve(root));
  found.sort();
  return found;
}

function listen(root, servers) {
  if (!root) {
    throw new Error("Pass --base-wwwroot and --head-wwwroot, or --base-url and --head-url.");
  }
  const directory = path.resolve(root);
  const server = http.createServer((request, response) => {
    const url = new URL(request.url || "/", "http://127.0.0.1");
    let relative = decodeURIComponent(url.pathname);
    if (relative.endsWith("/")) {
      relative += "index.html";
    }
    const file = path.resolve(directory, "." + relative);
    if (file !== directory && !file.startsWith(directory + path.sep)) {
      response.writeHead(403);
      response.end();
      return;
    }
    fs.readFile(file, (error, data) => {
      if (error) {
        response.writeHead(404);
        response.end("not found");
        return;
      }
      response.setHeader("Content-Type", MIME[path.extname(file)] || "application/octet-stream");
      response.setHeader("Cache-Control", "no-store");
      response.end(data);
    });
  });
  servers.push(server);
  return new Promise((resolve, reject) => {
    server.listen(0, "127.0.0.1", () => {
      const address = server.address();
      resolve(`http://127.0.0.1:${address.port}/`);
    });
    server.on("error", reject);
  });
}

function parseArgs(argv) {
  const result = {};
  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i];
    if (!arg.startsWith("--")) {
      throw new Error(`Unknown argument: ${arg}`);
    }
    const key = arg.slice(2);
    const value = argv[i + 1];
    if (!value || value.startsWith("--")) {
      throw new Error(`Missing value for ${arg}.`);
    }
    result[key] = value;
    i++;
  }
  return result;
}
