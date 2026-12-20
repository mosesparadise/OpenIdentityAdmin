import assert from 'node:assert/strict';
import { readdir, readFile } from 'node:fs/promises';
import ts from 'typescript';

const labels = new Set(['aria-label', 'title', 'placeholder', 'alt', 'aria-description', 'aria-valuetext']);

/** Inspect JSX text and rendered expressions, excluding non-display operands such as route comparisons. */
function checkText(path, source) {
  const tree = ts.createSourceFile(path, source, ts.ScriptTarget.Latest, true, ts.ScriptKind.TSX);
  function requireResource(node) {
    if (!node) return;
    if (ts.isParenthesizedExpression(node) || ts.isJsxExpression(node)) requireResource(node.expression);
    if (ts.isConditionalExpression(node)) {
      requireResource(node.whenTrue);
      requireResource(node.whenFalse);
    }
    if (ts.isBinaryExpression(node)) requireResource(node.right);
    if (ts.isStringLiteralLike(node) || ts.isJsxText(node) || ts.isTemplateExpression(node)) {
      const value = ts.isTemplateExpression(node) ? [node.head, ...node.templateSpans.map(span => span.literal)]
        .map(part => part.text).join('') : node.text;
      if (/\p{Letter}/u.test(value)) {
        const position = tree.getLineAndCharacterOfPosition(node.getStart(tree));
        throw new Error(`${path} line ${position.line + 1} needs an English resource`);
      }
    }
  }
  function walk(node) {
    if (ts.isJsxText(node) || (ts.isJsxExpression(node) && !ts.isJsxAttribute(node.parent))) requireResource(node);
    if (ts.isJsxAttribute(node) && labels.has(node.name.text)) requireResource(node.initializer);
    ts.forEachChild(node, walk);
  }
  walk(tree);
}

for (const fixture of ['<p>Continue</p>', '<a title="Open"/>', '<p aria-label={"Label"}/>',
  '<p>{busy ? "Waiting" : labels.done}</p>', '<p>{ok && `Load ${n}`}</p>']) {
  assert.throws(() => checkText('fixture.tsx', fixture), /needs an English resource/);
}
checkText('fixture.tsx', '<a href="/session" aria-current={here ? "page" : undefined}>{copy.session}</a>');
for (const folder of ['Features/Shell', 'Features/Session']) {
  for (const file of await readdir(folder, { recursive: true })) {
    if (!file.endsWith('.tsx')) continue;
    const path = folder + '/' + file;
    checkText(path, await readFile(path, 'utf8'));
  }
}
