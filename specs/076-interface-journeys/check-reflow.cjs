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

/** Serve only the shipped static files and anonymous read responses. */
async function openPage(browser) {
  const page = await browser.newPage({ reducedMotion: "reduce", serviceWorkers: "block" });
  const unexpected = [];
  await page.route("**/*", route => {
    const request = route.request();
    const url = new URL(request.url());
    if (url.origin === origin && request.method() === "GET") {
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
    console.log(engine.name(), browser.version(), routes.length, "routes,", samples, "anonymous layouts");
  } finally { await browser.close(); }
}

run({ chromium, webkit, firefox }[process.argv[2]]).catch(error => {
  console.error(error);
  process.exitCode = 1;
});
