const assert = require("node:assert/strict");
const { buildSync } = require("node:module").createRequire(process.cwd() + "/package.json")("esbuild");
const { chromium, webkit } = require(process.env.PLAYWRIGHT_PACKAGE);
const contents = `
  import { createRoot } from "react-dom/client";
  import { CreateForm } from "./Features/Applications/Editor/CreateForm";
  import { checkRegistration } from "./Features/Applications/Editor/input";
  const check = async (draft, profile) => checkRegistration(draft, profile, Date.now()).errors;
  createRoot(document.querySelector("section")).render(<CreateForm submit={check} cancel={() => {}} />);
`;
const code = buildSync({ stdin: { contents, loader: "tsx", resolveDir: process.cwd() },
  jsx: "automatic", bundle: true, write: false, platform: "browser",
  define: { "process.env.NODE_ENV": '"production"' } }).outputFiles[0].text;

async function measure(page, selector, theme) {
  await page.evaluate(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(() => done()))));
  const result = await page.locator(selector).evaluate(node => {
    const box = node.getBoundingClientRect(), style = getComputedStyle(node);
    const border = parseFloat(style.outlineWidth) + parseFloat(style.outlineOffset);
    return {
      palette: getComputedStyle(document.body).backgroundColor,
      fits: document.documentElement.scrollWidth <= innerWidth,
      focused: node === document.activeElement && node.matches(":focus-visible"),
      outlined: style.outlineStyle === "solid" && parseFloat(style.outlineWidth) >= 3,
      inView: box.left >= border && box.right + border <= innerWidth &&
        box.top >= border && box.bottom + border <= innerHeight
    };
  });
  assert.deepEqual(result, { palette: theme === "dark" ? "rgb(2, 6, 23)" : "rgb(248, 250, 252)",
    fits: true, focused: true, outlined: true, inView: true }, selector + JSON.stringify(result));
}

async function run(engine) {
  const browser = await engine.launch();
  try {
    const page = await browser.newPage();
    await page.setContent('<!doctype html><html lang="en"><body><main><section class="applications-card application-editor"></section></main></body></html>');
    await page.addStyleTag({ path: "generated/app.css" });
    await page.addScriptTag({ content: code });
    const select = page.locator("#editor-profile");
    await select.waitFor();
    const options = await select.locator("option").evaluateAll(nodes => nodes.map(n => n.value));
    assert.equal(options.length, 8);
    let combinations = 0;
    for (const width of [320, 768, 1280]) for (const theme of ["light", "dark"]) {
      await page.setViewportSize({ width, height: 900 });
      await page.evaluate(t => document.documentElement.dataset.theme = t, theme);
      for (const profile of options) {
        await select.selectOption(profile);
        await select.focus();
        await page.keyboard.press("Tab");
        await measure(page, "#editor-clientId", theme);
        await page.locator('button[type="submit"]').press("Enter");
        await page.getByRole("alert").waitFor();
        await measure(page, '[role="alert"]', theme);
        await page.keyboard.press("Tab");
        await page.keyboard.press("Enter");
        await measure(page, "input:focus,textarea:focus", theme);
        combinations++;
      }
    }
    console.log(engine.name(), browser.version(), combinations);
  } finally { await browser.close(); }
}
run(process.argv[2] === "webkit" ? webkit : chromium).catch(error => {
  console.error(error.message);
  process.exitCode = 1;
});
