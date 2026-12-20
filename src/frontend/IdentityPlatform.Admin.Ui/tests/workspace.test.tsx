import assert from "node:assert/strict";
import { renderToStaticMarkup } from "react-dom/server";
import { App } from "../Features/Shell/App";

function render(pathname: string) {
  Object.assign(globalThis, { window: { location: { pathname } }, document: {} });
  return renderToStaticMarkup(<App documentation={false} />);
}

assert.match(render("/"), /class="overview-grid"/);
const access = render("/grants");
assert.ok(!access.includes('class="overview-grid"'), "Overview content leaked onto the Access screen");
assert.match(access, /href="\/grants" aria-current="page"/);
assert.equal(access.match(/aria-current="page"/g)?.length, 1);
assert.match(render("/retired-applications"), /<h1>Retired applications<\/h1>/);
