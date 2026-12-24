const assert = require("node:assert/strict");
const { openPage, origin, routes } = require("./check-reflow.cjs");
const { chromium, webkit, firefox } = require(process.env.PLAYWRIGHT_PACKAGE);

const spacing = `
  * { line-height: 1.5 !important; letter-spacing: .12em !important; word-spacing: .16em !important; }
  p { margin-bottom: 2em !important; }
`;

// Only return measurements. Hidden labels and native option lists have different layout rules.
function inspect() {
  const visible = node => node.clientWidth > 0 && node.clientHeight > 0;
  const title = document.querySelector("h1");
  const paragraph = [...document.querySelectorAll("main p")].find(visible);
  const matches = node => {
    const style = getComputedStyle(node);
    const close = (value, ratio) => Math.abs(parseFloat(value) / parseFloat(style.fontSize) - ratio) < .01;
    return close(style.lineHeight, 1.5) && close(style.letterSpacing, .12) && close(style.wordSpacing, .16) &&
      (node !== paragraph || close(style.marginBottom, 2));
  };
  const boxes = ".sidebar, .brand, nav a, .topbar, .breadcrumb, .theme-control, h1, h2, main p, main a, button";
  return {
    theme: document.documentElement.dataset.theme,
    adjusted: visible(title) && matches(title) && !!paragraph && matches(paragraph),
    fits: document.documentElement.scrollWidth <= innerWidth,
    clipped: [...document.querySelectorAll(boxes)].filter(visible)
      .filter(node => node.scrollWidth > node.clientWidth + 1 || node.scrollHeight > node.clientHeight + 1)
      .map(node => node.tagName)
  };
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
      await page.addStyleTag({ content: spacing });
      for (const width of [320, 641, 1280]) {
        await page.setViewportSize({ width, height: 900 });
        if (width === 320) {
          await page.locator(".menu-toggle").press("Enter");
          await page.locator("nav.navigation-open").waitFor();
        }
        for (const theme of ["light", "dark"]) {
          await page.getByRole("combobox", { name: "Appearance" }).selectOption(theme);
          const result = await page.evaluate(inspect);
          assert.deepEqual(result, { theme, adjusted: true, fits: true, clipped: [] }, [route, width, theme].join(" "));
          samples++;
        }
      }
    }
    // A page can still fit when a local box clips. Prove this check catches that case.
    await page.addStyleTag({ content: "h1 { height: 1px !important; overflow: hidden !important; }" });
    const control = await page.evaluate(inspect);
    assert.ok(control.fits && control.clipped.includes("H1"));
    assert.deepEqual(unexpected, []);
    console.log(engine.name(), browser.version(), samples, "text-spacing checks and clipped heading control");
  } finally { await browser.close(); }
}

run({ chromium, webkit, firefox }[process.argv[2]]).catch(error => {
  console.error(error);
  process.exitCode = 1;
});
