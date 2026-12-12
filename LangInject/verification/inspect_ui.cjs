const fs = require('node:fs');
const path = require('node:path');
const acorn = require('acorn');

const project = path.resolve(__dirname, '..');
const sourcePath = process.argv[2] || path.join(project, 'wwwroot/assets/main-shell-aleAq-qb.js');
const source = fs.readFileSync(sourcePath, 'utf8');
const tree = acorn.parse(source, { ecmaVersion: 'latest', sourceType: 'module' });
const old = JSON.parse(fs.readFileSync(path.join(project, 'locales/zh-CN/ui-web.json'), 'utf8'));
const result = { source: sourcePath, dictionaryName: null, dictionaryStart: null, dictionaryEnd: null, strings: [], renderStrings: [], renderExpressions: [], functions: [] };

function keyOf(node) {
  return node?.name ?? node?.value;
}

function templateOf(node) {
  if (node.type === 'TemplateLiteral') {
    return { text: node.quasis.map((q, i) => q.value.cooked + (node.expressions[i] ? '${' + source.slice(node.expressions[i].start, node.expressions[i].end) + '}' : '')).join(''), dynamic: node.expressions.length > 0 };
  }
  if (node.type === 'Literal' && typeof node.value === 'string') {
    return { text: node.value, dynamic: false };
  }
  return null;
}

function collectObject(node, keys = []) {
  for (const property of node.properties) {
    if (property.type !== 'Property') continue;
    const keyPath = [...keys, keyOf(property.key)];
    const value = property.value;
    if (value.type === 'ObjectExpression') collectObject(value, keyPath);
    else {
      const template = templateOf(value.type === 'ArrowFunctionExpression' ? value.body : value);
      if (template) result.strings.push({ path: keyPath.join('.'), ...template, translated: old[template.text] ?? null, start: value.start, end: value.end, source: source.slice(value.start, value.end) });
    }
  }
}

function walk(node) {
  if (!node || typeof node !== 'object') return;
  if (node.type === 'VariableDeclarator' && node.init?.type === 'ObjectExpression') {
    const keys = node.init.properties.map(p => keyOf(p.key));
    if (keys.includes('cheats') && keys.includes('about') && keys.includes('hotkeys')) {
      result.dictionaryName = node.id.name;
      result.dictionaryStart = node.init.start;
      result.dictionaryEnd = node.init.end;
      collectObject(node.init);
    }
  }
  const callee = node.callee?.type === 'SequenceExpression' ? node.callee.expressions.at(-1) : node.callee;
  if (node.type === 'CallExpression' && callee?.type === 'MemberExpression' && ['jsx', 'jsxs'].includes(keyOf(callee.property))) {
    const props = node.arguments[1];
    if (props?.type === 'ObjectExpression') {
      for (const p of props.properties) {
        if (p.type !== 'Property' || !['children', 'title', 'placeholder', 'aria-label'].includes(keyOf(p.key))) continue;
        const template = templateOf(p.value);
        if (template && /[A-Za-z]/.test(template.text)) result.renderStrings.push({ property: keyOf(p.key), ...template, start: p.value.start, end: p.value.end, source: source.slice(p.value.start, p.value.end) });
        else if (/\.(actionName|description|teleportNotice|statusMessage|message|title|text|primaryLabel|secondaryActionLabel)\b/.test(source.slice(p.value.start, p.value.end))) result.renderExpressions.push({ property: keyOf(p.key), source: source.slice(p.value.start, p.value.end) });
      }
    }
  }
  if (node.type === 'FunctionDeclaration') {
    const text = source.slice(node.start, node.end);
    if (text.includes('Start GW2. We connect when it runs.') || text.includes('window.kxShellReceive=(t,n,r)=>') || text.includes('label:`Choose GW2`')) result.functions.push({ name: node.id.name, source: text });
  }
  for (const value of Object.values(node)) {
    if (Array.isArray(value)) value.forEach(v => walk(v));
    else if (value && typeof value === 'object') walk(value);
  }
}

walk(tree);
if (!result.dictionaryName) throw new Error('Web UI text dictionary not found');
fs.writeFileSync(path.join(__dirname, 'source-ui.json'), JSON.stringify(result, null, 2) + '\n');
console.log(JSON.stringify({ dictionary: result.dictionaryName, strings: result.strings.length, missing: result.strings.filter(s => !s.dynamic && !s.translated).length, templates: result.strings.filter(s => s.dynamic).length, renderStrings: result.renderStrings.length, functions: result.functions.map(f => f.name) }));
