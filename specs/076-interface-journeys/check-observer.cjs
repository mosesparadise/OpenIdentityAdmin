const assert = require("node:assert/strict");
const { pathToFileURL } = require("node:url");
const { join } = require("node:path");
const { chromium, webkit, firefox } = require(process.env.PLAYWRIGHT_PACKAGE);

const url = pathToFileURL(join(__dirname, "observer.html")).href;
const cases = [
  [299999, "confirmed", "299.999", "met the five-minute"],
  [300000, "confirmed", "300.000", "met the five-minute"],
  [300000.1, "confirmed", "300.001", "exceeded five minutes"],
  [395000, "confirmed", "395.000", "exceeded five minutes"],
  [42000, "uncertain", "42.000", "No qualifying"],
  [35000, "incomplete", "35.000", "No qualifying"],
  [9000, "interrupted", "9.000", "No qualifying"],
  [12000, "background", "12.000", "No qualifying"],
  [5000, "confirmed", null, "No qualifying", 60000],
  [-100, "confirmed", null, "No qualifying"]
];

async function rehearse(page, [elapsed, reason, display, outcome, drift = 0]) {
  await page.goto(url);
  await page.locator("#start:enabled").waitFor({ timeout: 5000 });
  const result = page.locator("#result");
  const visible = async selector => assert.ok(await page.locator(selector).isVisible(), selector);
  const fits = async () => assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
  await fits();
  await page.locator("#confirmed").dispatchEvent("click");
  await page.keyboard.press("Tab");
  await visible("#start:focus");
  await page.keyboard.press("Enter");
  await visible("#active h2:focus");
  await fits();
  await page.evaluate(() => { window.tick += 100; window.wall += 100; });
  await page.locator("#start").dispatchEvent("click");
  await page.evaluate(([duration, offset]) => {
    window.tick = 1000 + duration;
    window.wall = 1000 + duration + offset;
  }, [elapsed, drift]);
  await visible("#active");
  if (reason === "background") {
    await page.evaluate(() => {
      Object.defineProperty(document, "hidden", { value: true });
      document.dispatchEvent(new Event("visibilitychange"));
    });
  } else {
    await page.locator("#" + reason).press("Enter");
  }
  await visible("#finished h2:focus");
  await fits();
  const frozen = await page.locator("#elapsed").textContent();
  assert.equal(frozen, display === null ? "No reliable time" : display + " seconds");
  assert.equal(await page.locator("#observations select").count(), 7);
  assert.equal(await page.locator("#observations select:has(option:checked[value=''])").count(), 7);
  assert.doesNotMatch(await result.textContent(), /met the five-minute/);
  await page.evaluate(() => { window.tick += 300000; window.wall += 300000; });
  await page.locator("#confirmed").dispatchEvent("click");
  assert.equal(await page.locator("#elapsed").textContent(), frozen);
  if (reason !== "confirmed") assert.match(await page.locator("#guidance").textContent(), /Reconcile/);
  const choose = (id, value) => page.locator("#" + id).selectOption(value);
  for (const id of ["trained", "correct", "unaided"]) await choose(id, "yes");
  assert.ok((await result.textContent()).includes(outcome));
  assert.match(await result.textContent(), /Handling unconfirmed/);
  if (elapsed === 300000) {
    for (const id of ["trained", "correct", "unaided"]) {
      await choose(id, "no");
      assert.match(await result.textContent(), /requirement unmet/);
      await choose(id, "");
      assert.match(await result.textContent(), /decision pending/);
      await choose(id, "yes");
    }
    for (const id of ["stored", "hidden", "focus"]) {
      await choose(id, "no");
      assert.match(await result.textContent(), /Handling needs review/);
      await choose(id, "yes");
    }
    await choose("unsafe", "yes");
    assert.match(await result.textContent(), /met the five-minute.*incident process immediately/);
    await choose("unsafe", "no");
    assert.match(await result.textContent(), /Storage, hiding and focus return confirmed/);
  }
  assert.equal(await page.locator("input, textarea, form, [contenteditable], a, iframe").count(), 0);
  assert.equal(page.url(), url);
}

async function run(engine) {
  assert.ok(engine, "Choose chromium, webkit or firefox");
  const browser = await engine.launch();
  try {
    const page = await browser.newPage({ viewport: { width: 320, height: 800 } });
    const unexpected = [];
    page.on("pageerror", error => unexpected.push(error.name));
    page.on("request", request => { if (request.url() !== url) unexpected.push(request.resourceType()); });
    // WebKit blocks file URLs in offline emulation. Forbid network requests in both engines.
    await page.route(/^https?:/, route => route.abort());
    await page.addInitScript(() => {
      window.tick = window.wall = 1000;
      performance.now = () => window.tick;
      Date.now = () => window.wall;
    });
    for (const [index, trial] of cases.entries()) {
      await page.emulateMedia({ colorScheme: index % 2 ? "dark" : "light" });
      await rehearse(page, trial);
    }
    assert.deepEqual(unexpected, []);
    console.log(engine.name(), browser.version(), cases.length, "offline observer rehearsals");
  } finally { await browser.close(); }
}

run({ chromium, webkit, firefox }[process.argv[2]]).catch(error => {
  console.error(error);
  process.exitCode = 1;
});
