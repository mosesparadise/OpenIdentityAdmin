const assert = require("node:assert/strict");
const { openPage, origin } = require("./check-reflow.cjs");
const { chromium, webkit, firefox } = require(process.env.PLAYWRIGHT_PACKAGE);

// Only anonymous, intercepted reads. Never retain page content, protocol messages or a tree dump.
const paths = ["/users", "/roles", "/scopes", "/audiences", "/audit", "/grants", "/configuration-health", "/key-inventory"];

async function requireLiveRegion(page, protocol) {
  const status = page.getByRole("status");
  assert.equal(await status.count(), 1);
  assert.equal(await status.getAttribute("aria-live"), "polite");
  assert.equal(await status.getAttribute("aria-atomic"), "true");
  assert.equal(await status.getByRole("heading", { level: 2 }).count(), 1);
  assert.equal(await status.locator("input, dl, time, button, a").count(), 0);
  if (!protocol) return;
  const { nodes } = await protocol.send("Accessibility.getFullAXTree");
  const live = nodes.filter(node => !node.ignored && node.role.value === "status");
  assert.equal(live.length, 1);
  const property = name => live[0].properties.find(item => item.name === name)?.value.value;
  assert.equal(property("live"), "polite");
  assert.equal(property("atomic"), true);
}

async function checkRoute(browser, path, nativeTree) {
  const { page, unexpected } = await openPage(browser);
  const protocol = nativeTree ? await page.context().newCDPSession(page) : null;
  const retry = page.getByRole("button", { name: /^(Retry session check|Check again|Try again)$/ });
  let reads = 0;
  const release = Promise.withResolvers();
  await page.route(origin + "/bff/session", async route => {
    assert.equal(route.request().method(), "GET");
    if (++reads === 1) return route.fulfill({ status: 503 });
    await release.promise;
    return route.fulfill({ json: { authenticated: false } });
  });
  await page.goto(origin + path);
  await retry.waitFor();
  await requireLiveRegion(page, protocol);
  const status = await page.getByRole("status").elementHandle();
  await page.keyboard.press("Tab");
  assert.ok(await page.getByRole("link", { name: "Skip to content" }).evaluate(node => node === document.activeElement));
  await page.keyboard.press("Enter");
  await page.locator("main:focus").waitFor();
  await page.keyboard.press("Tab");
  assert.ok(await retry.evaluate(node => node === document.activeElement));
  await Promise.all([page.waitForRequest(origin + "/bff/session"), page.keyboard.press("Enter")]);
  await page.locator('main section[aria-busy="true"] h2').waitFor();
  await page.locator("h1:focus-visible").waitFor();
  assert.equal(await page.locator('main a[href="/bff/login"]').count(), 0);
  release.resolve();
  await page.locator('main a[href="/bff/login"]').waitFor();
  await requireLiveRegion(page, protocol);
  assert.ok(await status.evaluate(node => node.isConnected && node.closest("section").getAttribute("aria-busy") === "false"));
  await page.locator("h1:focus-visible").waitFor();
  await page.keyboard.press("Tab");
  await page.locator('main a[href="/bff/login"]:focus-visible').waitFor();
  assert.equal(reads, 2);
  assert.deepEqual(unexpected, []);
  await page.close();
}

async function run(engine) {
  assert.ok(engine, "Choose chromium, webkit or firefox");
  const browser = await engine.launch();
  try {
    for (const path of paths) await checkRoute(browser, path, engine === chromium);
    console.log(engine.name(), browser.version(), paths.length, "keyboard retries", engine === chromium ? "with native tree checks" : "");
  } finally { await browser.close(); }
}

run({ chromium, webkit, firefox }[process.argv[2]]).catch(error => {
  console.error(error);
  process.exitCode = 1;
});
