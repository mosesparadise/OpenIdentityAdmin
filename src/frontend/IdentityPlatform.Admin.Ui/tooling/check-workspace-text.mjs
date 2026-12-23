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
  function walk(node) {
    if (ts.isJsxText(node) || (ts.isJsxExpression(node) && !ts.isJsxAttribute(node.parent))) requireResource(node);
    if (ts.isJsxAttribute(node) && labels.has(node.name.text)) requireResource(node.initializer);
    ts.forEachChild(node, walk);
  }
  walk(tree);
}

for (const fixture of ['<input placeholder="Example"/>', '<span>{"Required " + copy.name}</span>',
  '<p>Continue</p>', '<a title="Open"/>', '<p aria-label={"Label"}/>',
  '<p>{busy ? "Waiting" : labels.done}</p>', '<p>{ok && `Load ${n}`}</p>']) {
  assert.throws(() => checkText('fixture.tsx', fixture), /needs an English resource/);
}
checkText('fixture.tsx', '<a href="/session" aria-current={here ? "page" : undefined}>{copy.session}</a>');
for (const folder of ['Features/Shell', 'Features/Session', 'Features/Catalogue', 'Features/Applications/Editor/Scopes']) {
  for (const file of await readdir(folder, { recursive: true })) {
    if (!file.endsWith('.tsx')) continue;
    const path = folder + '/' + file;
    checkText(path, await readFile(path, 'utf8'));
  }
}

const applications = 'Features/Applications/ApplicationsPanel.tsx';
checkText(applications, await readFile(applications, 'utf8'));

const editor = 'Features/Applications/Editor/';
for (const file of ['CreateForm.tsx', 'CloneForm.tsx', 'LifecycleForm.tsx', 'WorkingView.tsx', 'EditorHeading.tsx', 'DetailsView.tsx', 'IntegrationSettings.tsx', 'UpdateForm.tsx']) {
  checkText(editor + file, await readFile(editor + file, 'utf8'));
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

for (const file of ['Collection/DirectorySearch', 'Users/UsersPanel', 'Users/UserTable', 'Users/ProfileEditor', 'Users/AccountAction', 'Users/DeletionEditor']) {
  const path = 'Features/' + file + '.tsx';
  checkText(path, await readFile(path, 'utf8'));
}
