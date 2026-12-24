import assert from 'node:assert/strict';
import { readdir, readFile } from 'node:fs/promises';
import ts from 'typescript';

const labels = new Set(['aria-label', 'label', 'title', 'placeholder', 'alt', 'aria-description', 'aria-valuetext']);

/** Inspect JSX text and rendered expressions, excluding non-display operands such as route comparisons. */
function checkText(path, source) {
  const tree = ts.createSourceFile(path, source, ts.ScriptTarget.Latest, true, path.endsWith(".tsx") ? ts.ScriptKind.TSX : ts.ScriptKind.TS);
  function requireResource(node) {
    if (!node) return;
    if (ts.isParenthesizedExpression(node) || ts.isJsxExpression(node)) requireResource(node.expression);
    if (ts.isConditionalExpression(node)) {
      requireResource(node.whenTrue);
      requireResource(node.whenFalse);
    }
    if (ts.isBinaryExpression(node)) {
      if (node.operatorToken.kind === ts.SyntaxKind.PlusToken) requireResource(node.left);
      requireResource(node.right);
    }
    if (ts.isStringLiteralLike(node) || ts.isJsxText(node) || ts.isTemplateExpression(node)) {
      const value = ts.isTemplateExpression(node) ? [node.head, ...node.templateSpans.map(span => span.literal)]
        .map(part => part.text).join('') : node.text;
      if (/\p{Letter}/u.test(value)) {
        const position = tree.getLineAndCharacterOfPosition(node.getStart(tree));
        throw new Error(`${path} line ${position.line + 1} needs an English resource`);
      }
    }
  }
  // Include feedback passed through a variable, callback or API adapter.
  function checkProse(node) {
    if (!ts.isStringLiteralLike(node) && !ts.isTemplateExpression(node)) return;
    const parent = node.parent;
    if (ts.isNewExpression(parent) && parent.expression.getText(tree) === 'Error') return;
    if (ts.isCallExpression(parent) && parent.expression.kind === ts.SyntaxKind.SuperKeyword) return;
    const value = ts.isTemplateExpression(node) ? [node.head, ...node.templateSpans.map(span => span.literal)]
      .map(part => part.text).join('…') : node.text;
    if (/^[A-Z][A-Za-z-]+(?:\s|[.!?…]$)/.test(value)) requireResource(node);
  }
  function walk(node) {
    checkProse(node);
    if (ts.isJsxText(node) || (ts.isJsxExpression(node) && !ts.isJsxAttribute(node.parent))) requireResource(node);
    if (ts.isJsxAttribute(node) && labels.has(node.name.text)) requireResource(node.initializer);
    ts.forEachChild(node, walk);
  }
  walk(tree);
}

for (const fixture of ['<optgroup label="Granted"/>', '<input placeholder="Example"/>', '<span>{"Required " + copy.name}</span>',
  'const message = "Request unavailable.";', 'saved("User created.")', 'const reason = `Confirm ${name}`',
  'function help() { return "Try again"; }', '<p>Continue</p>', '<a title="Open"/>', '<p aria-label={"Label"}/>',
  '<p>{busy ? "Waiting" : labels.done}</p>', '<p>{ok && `Load ${n}`}</p>']) {
  assert.throws(() => checkText('fixture.tsx', fixture), /needs an English resource/);
}
checkText('fixture.tsx', '<a href="/session" aria-current={here ? "page" : undefined}>{copy.session}</a>');
const editor = 'Features/Applications/Editor/';
const resources = new Set(['Features/Applications/listText.ts', editor + 'detailsText.ts',
  editor + 'validationText.ts', 'Features/Catalogue/validationText.ts']);
checkText('main.tsx', await readFile('main.tsx', 'utf8'));
for (const folder of ['Features', 'Components']) {
  for (const file of await readdir(folder, { recursive: true })) {
    const path = folder + '/' + file;
    if (!/\.tsx?$/.test(file) || file.endsWith('/english.ts') || resources.has(path)) continue;
    checkText(path, await readFile(path, 'utf8'));
  }
}

/** Keep registration validation explanations in the message catalogue, including nested returns. */
function checkValidation(source) {
  const tree = ts.createSourceFile('input.ts', source, ts.ScriptTarget.Latest, true);
  function walk(node) {
    if (ts.isBinaryExpression(node) && node.operatorToken.kind === ts.SyntaxKind.EqualsToken &&
        (ts.isPropertyAccessExpression(node.left) || ts.isElementAccessExpression(node.left)) &&
        /(?:^|\.)errors$/.test(node.left.expression.getText(tree))) {
      assert.match(node.right.getText(tree), /^validation\.\w+$/, 'Use a validation resource');
    }
    if (ts.isPropertyAssignment(node) && node.name.getText(tree) === 'errors' && ts.isObjectLiteralExpression(node.initializer)) {
      for (const property of node.initializer.properties) {
        if (ts.isPropertyAssignment(property)) assert.match(property.initializer.getText(tree), /^validation\.\w+$/, 'Use a validation resource');
      }
    }
    ts.forEachChild(node, walk);
  }
  walk(tree);
}
for (const fixture of ['errors.clientId = "Invalid"', 'errors[field] = "Invalid"', 'checked.errors.confirmed = "Confirm"',
  'const result = { errors: { origins: "Invalid" } }']) {
  assert.throws(() => checkValidation(fixture), /Use a validation resource/);
}
checkValidation(await readFile(editor + 'input.ts', 'utf8'));
