const assert = require("node:assert/strict");
const { readFileSync } = require("node:fs");
const { join } = require("node:path");
const { chromium, webkit, firefox } = require(process.env.PLAYWRIGHT_PACKAGE);

const routes = [...readFileSync(join(__dirname, "../../docs/engineering/interface-inventory.md"), "utf8")
  .matchAll(/^\| React \| `([^`]+)`/gm)].map(match => match[1]);
assert.equal(routes.length, 12);
assert.equal(new Set(routes).size, routes.length);
const assets = new Map(["app.js", "app.css", "appearance.js"].map(file => ["/admin-assets/" + file, file]));
const origin = "https://workspace.invalid";

/** Serve only the shipped static files and local read fixtures. */
async function openPage(browser, directory = false) {
  const page = await browser.newPage({ reducedMotion: "reduce", serviceWorkers: "block" });
  const unexpected = [];
  await page.route("**/*", route => {
    const request = route.request();
    const url = new URL(request.url());
    if (url.origin === origin && request.method() === "GET") {
      if (directory) {
        const fixture = userRead(url.pathname);
        if (fixture) return route.fulfill(fixture);
      }
      if (url.pathname === "/bff/session") return route.fulfill({ json: { authenticated: false } });
      if (["/bff/api/v1/applications", "/bff/api/v1/retired-applications"].includes(url.pathname))
        return route.fulfill({ status: 401, body: "" });
      const file = routes.includes(url.pathname) ? "index.html" : assets.get(url.pathname);
      if (file) return route.fulfill({ path: join("generated", file) });
    }
    unexpected.push(request.resourceType());
    return route.abort();
  });
  return { page, unexpected };
}

function userRead(path) {
  const row = { id: "synthetic", userName: "Synthetic", enabled: true };
  const expiresAt = new Date(Date.now() + 180_000).toISOString();
  switch (path) {
    case "/bff/session": return { json: { authenticated: true, subject: "Reviewer", expiresAt } };
    case "/bff/api/v1/users": return { json: { items: [row], page: 1, pageSize: 25, hasMore: false, expiresAt } };
    case "/bff/api/v1/users/synthetic/recovery-requests": return {
      json: { ...row, expiresAt },
      headers: { "cache-control": "no-store", "x-content-type-options": "nosniff", etag: '"' + "f".repeat(64) + '"' }
    };
  }
}

/** Activate the new row before a passive effect can consume its return target. No recovery is submitted. */
async function checkImmediateAction(browser) {
  const { page, unexpected } = await openPage(browser, true);
  await page.goto(origin + "/users");
  const trigger = "#recover-user-synthetic";
  await page.locator(trigger).waitFor();
  await page.locator("#user-search").fill("Synthetic");
  await page.evaluate(selector => {
    const previous = document.querySelector(selector);
    const observer = new MutationObserver(() => {
      const current = document.querySelector(selector);
      if (!current || current === previous) return;
      observer.disconnect();
      current.click();
    });
    observer.observe(document.querySelector("main"), { childList: true, subtree: true });
  }, trigger);
  await page.locator("#user-search").press("Enter");
  await page.getByRole("button", { name: "Cancel recovery request", exact: true }).press("Enter");
  await page.locator(trigger).waitFor();
  await page.waitForFunction(() => document.activeElement.matches("#recover-user-synthetic, #user-state"));
  assert.equal(await page.evaluate(() => document.activeElement.id), "recover-user-synthetic");
  assert.deepEqual(unexpected, []);
}

async function check(page, theme, width) {
  await page.setViewportSize({ width, height: 900 });
  await page.getByRole("combobox", { name: "Appearance" }).selectOption(theme);
  const result = await page.locator(".page-heading > h1").evaluate(async title => {
    await document.fonts.ready;
    const area = title.parentElement.getBoundingClientRect();
    const range = document.createRange();
    range.selectNodeContents(title);
    const lines = [...range.getClientRects()];
    return {
      theme: document.documentElement.dataset.theme,
      fits: document.documentElement.scrollWidth <= innerWidth,
      titleFits: title.clientWidth > 0 && title.scrollWidth <= title.clientWidth &&
        lines.length > 0 && lines.every(line => line.width > 0 && line.left >= area.left - 1 && line.right <= area.right + 1),
      controlsFit: [...document.querySelectorAll("button, select, a.button")].filter(node => node.getClientRects().length)
        .every(node => node.getBoundingClientRect().height >= 44)
    };
  });
  assert.deepEqual(result, { theme, fits: true, titleFits: true, controlsFit: true });
}

async function run(engine) {
  assert.ok(engine, "Choose chromium, webkit or firefox");
  const browser = await engine.launch();
  try {
    const { page, unexpected } = await openPage(browser);
    let samples = 0;
    for (const route of routes) {
      await page.goto(origin + route);
      await page.locator("main a[href='/bff/login']").first().waitFor();
      // Exercise a wide Linux fallback even on hosts with a narrower system font.
      await page.addStyleTag({ content: 'h1 { font-family: "DejaVu Sans", sans-serif; }' });
      for (const width of [320, 640, 641, 768, 1280]) for (const theme of ["light", "dark"]) {
        try { await check(page, theme, width); }
        catch (error) { throw new Error([route, theme, width].join(" "), { cause: error }); }
        samples++;
      }
    }
    assert.deepEqual(unexpected, []);
    await checkImmediateAction(browser);
    console.log(engine.name(), browser.version(), routes.length, "routes,", samples, "anonymous layouts and immediate directory cancellation");
  } finally { await browser.close(); }
}

module.exports = { openPage, origin, routes };

if (require.main === module) run({ chromium, webkit, firefox }[process.argv[2]]).catch(error => {
  console.error(error);
  process.exitCode = 1;
});
