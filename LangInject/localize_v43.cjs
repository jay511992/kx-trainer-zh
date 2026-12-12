// Translate presentation values in the vendor bundle while preserving bridge data.
const fs = require('node:fs');
const path = require('node:path');
const acorn = require('./verification/node_modules/acorn');

const [sourcePath, translationsPath, runtimePath] = process.argv.slice(2);
if (!sourcePath || !translationsPath || !runtimePath) throw new Error('Expected JS, Web translations, and runtime translations paths');
const source = fs.readFileSync(sourcePath, 'utf8');
if (source.includes('/* KX zh-CN 4.3.1 */')) throw new Error('Use the clean vendor bundle as input');
const translations = JSON.parse(fs.readFileSync(translationsPath, 'utf8'));
const contextPath = path.join(path.dirname(translationsPath), 'ui-v43-context.json');
const contextTranslations = fs.existsSync(contextPath) ? JSON.parse(fs.readFileSync(contextPath, 'utf8')) : {};
const runtimeTranslations = { ...JSON.parse(fs.readFileSync(runtimePath, 'utf8')), ...translations };
const tree = acorn.parse(source, { ecmaVersion: 'latest', sourceType: 'module' });
const edits = new Map();
const stats = { version: '4.3.1', dictionary: null, dictionaryStrings: 0, translatedDictionaryStrings: 0, templateStrings: 0, staticRenderStrings: 0, helperStrings: 0, dynamicRenderValues: 0, connectionLabels: 0, connectionMessages: 0, missing: [] };
let dictionary;

function keyOf(node) { return node?.name ?? node?.value; }
function walk(node, visit, ancestors = []) {
  if (!node || typeof node !== 'object') return;
  visit(node, ancestors);
  for (const value of Object.values(node)) {
    if (Array.isArray(value)) value.forEach(child => walk(child, visit, [...ancestors, node]));
    else if (value && typeof value === 'object') walk(value, visit, [...ancestors, node]);
  }
}
function textOf(node) {
  if (node?.type === 'Literal' && typeof node.value === 'string') return node.value;
  if (node?.type !== 'TemplateLiteral') return null;
  return node.quasis.map((q, i) => (q.value.cooked ?? q.value.raw) + (node.expressions[i] ? '${' + source.slice(node.expressions[i].start, node.expressions[i].end) + '}' : '')).join('');
}
function edit(node, replacement, stat) {
  const key = `${node.start}:${node.end}`;
  if (edits.has(key)) return;
  edits.set(key, { start: node.start, end: node.end, replacement });
  if (stat) stats[stat]++;
}
function escapeTemplate(text) { return text.replace(/\\/g, '\\\\').replace(/`/g, '\\`').replace(/\$\{/g, '\\${'); }
function templateCode(text, original) {
  let expressions = original.type === 'TemplateLiteral' ? original.expressions.map(e => source.slice(e.start, e.end)) : [];
  const translatedExpressions = [...text.matchAll(/\$\{([^}]+)\}/g)].map(m => m[1]);
  // Chinese point counts have no English plural suffix. This pure expression
  // has no side effects; all other interpolation values must stay unchanged.
  expressions = expressions.filter(e => e !== 't===1?``:`s`' || translatedExpressions.includes(e));
  if (JSON.stringify(expressions) !== JSON.stringify(translatedExpressions)) throw new Error(`Changed template interpolation: ${textOf(original)}`);
  let code = '`', position = 0;
  for (const match of text.matchAll(/\$\{([^}]+)\}/g)) {
    code += escapeTemplate(text.slice(position, match.index)) + '${' + match[1] + '}';
    position = match.index + match[0].length;
  }
  return code + escapeTemplate(text.slice(position)) + '`';
}
function translate(node, stat) {
  const text = textOf(node);
  const translated = text === null ? null : translations[text];
  if (typeof translated !== 'string' || translated === text) return false;
  edit(node, templateCode(translated, node), stat);
  return true;
}
function wrap(node, stat = 'dynamicRenderValues') {
  edit(node, `kxZh(${source.slice(node.start, node.end)})`, stat);
}

walk(tree, node => {
  if (node.type !== 'VariableDeclarator' || node.init?.type !== 'ObjectExpression') return;
  const keys = node.init.properties.map(p => keyOf(p.key));
  if (keys.includes('cheats') && keys.includes('hotkeys') && keys.includes('about')) {
    if (dictionary) throw new Error('Multiple UI dictionaries found');
    dictionary = node.init;
    stats.dictionary = node.id.name;
  }
});
if (!dictionary) throw new Error('The v4.3 UI text dictionary was not found');

function localizeDictionary(object, keys = []) {
  for (const property of object.properties) {
    if (property.type !== 'Property') continue;
    const keyPath = [...keys, keyOf(property.key)];
    if (property.value.type === 'ObjectExpression') localizeDictionary(property.value, keyPath);
    else {
      const value = property.value.type === 'ArrowFunctionExpression' ? property.value.body : property.value;
      const text = textOf(value);
      if (text === null) continue;
      stats.dictionaryStrings++;
      const contextual = contextTranslations[keyPath.join('.')];
      const translated = typeof contextual === 'string' && contextual !== text;
      if (translated) edit(value, templateCode(contextual, value), 'translatedDictionaryStrings');
      if (translated || translate(value, 'translatedDictionaryStrings')) {
        if (value.type === 'TemplateLiteral' && value.expressions.length) stats.templateStrings++;
      } else if (/[A-Za-z]/.test(text)) stats.missing.push({ path: keyPath.join('.'), text });
    }
  }
}
localizeDictionary(dictionary);
if (stats.missing.length) throw new Error(`Missing UI translations: ${JSON.stringify(stats.missing)}`);

const displayFields = new Set(['actionName', 'description', 'teleportNotice', 'statusMessage', 'buttonText', 'appName', 'copyright']);
function displayValue(node) {
  if (!node) return;
  if (node.type === 'ChainExpression') return displayValue(node.expression);
  if (node.type === 'MemberExpression' && displayFields.has(keyOf(node.property))) return wrap(node);
  if (node.type === 'ConditionalExpression') {
    displayValue(node.consequent);
    displayValue(node.alternate);
  } else if (node.type === 'LogicalExpression') {
    displayValue(node.left);
    displayValue(node.right);
  } else if (node.type === 'TemplateLiteral') {
    for (const expression of node.expressions) displayValue(expression);
  }
}

walk(tree, (node, ancestors) => {
  if (node.start >= dictionary.start && node.end <= dictionary.end) return;
  const template = textOf(node);
  if (node.type === 'TemplateLiteral' && (node.expressions.length > 0 || ['Expand to companion mode', 'Switch to in-game overlay'].includes(template))) translate(node, 'helperStrings');
  if (node.type === 'Literal' && node.regex?.pattern === '^Map:\\s*') edit(node, '/^(?:Map:|地图：)\\s*/i');
  const functions = ancestors.filter(n => n.type === 'FunctionDeclaration');
  const connectionFunction = functions.find(n => {
    const text = source.slice(n.start, n.end);
    return text.includes('Start GW2. We connect when it runs.') || (text.includes('game-connection-banner--waiting') && text.includes('label:'));
  });
  if (connectionFunction && node.type === 'ReturnStatement' && node.argument) {
    if (!translate(node.argument, 'connectionMessages') && node.argument.type === 'MemberExpression' && keyOf(node.argument.property) === 'message') wrap(node.argument, 'connectionMessages');
  }
  if (connectionFunction && node.type === 'Property' && keyOf(node.key) === 'label') translate(node.value, 'connectionLabels');
  if (connectionFunction && node.type === 'Property' && keyOf(node.key) === 'message') wrap(node.value, 'connectionMessages');

  const callee = node.callee?.type === 'SequenceExpression' ? node.callee.expressions.at(-1) : node.callee;
  if (node.type === 'CallExpression' && callee?.type === 'MemberExpression' && callee.object.name === 'gm' && ['success', 'warning', 'message', 'error'].includes(keyOf(callee.property))) {
    if (node.arguments[0]) wrap(node.arguments[0]);
    const options = node.arguments[1];
    if (options?.type === 'ObjectExpression') for (const p of options.properties) if (p.type === 'Property' && keyOf(p.key) === 'description') wrap(p.value);
  }
  if (node.type !== 'CallExpression' || callee?.type !== 'MemberExpression' || !['jsx', 'jsxs'].includes(keyOf(callee.property))) return;
  const props = node.arguments[1];
  if (props?.type !== 'ObjectExpression') return;
  if (node.arguments[0]?.type === 'Identifier' && node.arguments[0].name === 'hm') edit({ start: props.start + 1, end: props.start + 1 }, 'containerAriaLabel:`通知`,', 'staticRenderStrings');
  const hotkeysPanel = functions.find(n => source.slice(n.start, n.end).includes('Cm(`hotkeys`)') && source.slice(n.start, n.end).includes('statusMessage'));
  const hotkeysRows = functions.find(n => source.slice(n.start, n.end).includes('actionName') && source.slice(n.start, n.end).includes('keyDisplay'));
  const mapStatus = functions.find(n => source.slice(n.start, n.end).includes('mapSyncStatus:') && source.slice(n.start, n.end).includes('RG(e)'));
  for (const property of props.properties) {
    if (property.type !== 'Property') continue;
    const key = keyOf(property.key), value = property.value;
    if (['children', 'title', 'placeholder', 'aria-label', 'label', 'description', 'tooltip', 'confirmLabel', 'primaryLabel', 'secondaryActionLabel'].includes(key)) {
      if (!translate(value, 'staticRenderStrings')) displayValue(value);
    }
    if (key === 'statusText' && ['MemberExpression', 'ChainExpression', 'Identifier'].includes(value.type)) wrap(value);
    if (key === 'children' && value.type === 'Identifier' && ((hotkeysPanel && value.name === 's') || (hotkeysRows && value.name === 'l'))) wrap(value);
    if (key === 'children' && value.type === 'Identifier' && mapStatus && value.name === 'l') wrap(value);
    const expression = source.slice(value.start, value.end);
    if (['title', 'message', 'description', 'primaryLabel', 'secondaryActionLabel', 'confirmLabel'].includes(key) && /^[a-zA-Z_$][\w$]*(?:\?\.)?\.(?:title|message|primaryLabel|secondaryActionLabel|confirmLabel)/.test(expression.replace('?.', '.'))) wrap(value);
  }
});

const sorted = [...edits.values()].sort((a, b) => a.start - b.start);
for (let i = 1; i < sorted.length; i++) {
  if (sorted[i].start < sorted[i - 1].end) throw new Error(`Overlapping localization edits at ${sorted[i].start}`);
}
let localized = source;
for (const patch of sorted.reverse()) localized = localized.slice(0, patch.start) + patch.replacement + localized.slice(patch.end);

function escapeRegex(text) { return text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'); }
const templates = Object.entries(runtimeTranslations).filter(([key, value]) => key.includes('${') && !key.includes('t===1?') && key !== value).map(([key, value]) => {
  const parts = key.split(/\$\{[^}]+\}/g);
  return ['^' + parts.map(escapeRegex).join('(.+?)') + '$', value];
});
const runtime = `/* KX zh-CN 4.3.1 */
window.__KX_ZH=${JSON.stringify(runtimeTranslations)};
var kxZhTemplates=${JSON.stringify(templates)}.map(function(p){return [new RegExp(p[0]),p[1]]});
function kxZh(e){
  if(typeof e!=='string'||e==='')return e;
  var t=window.__KX_ZH;
  if(Object.prototype.hasOwnProperty.call(t,e))return t[e];
  var s=e.trim();
  if(Object.prototype.hasOwnProperty.call(t,s))return t[s];
  if(/[\\r\\n]/.test(e))return e.split(/(\\r?\\n)/).map(function(p){return /[\\r\\n]/.test(p)?p:kxZh(p)}).join('');
  for(var i=0;i<kxZhTemplates.length;i++){var p=kxZhTemplates[i],m=p[0].exec(s);if(m){var n=0;return p[1].replace(/\\$\\{[^}]+\\}/g,function(){return m[++n]})}}
  var r=/^Ready\\. (\\d+) parts? failed\\. Try after a GW2 update\\.$/.exec(s);
  if(r)return '就绪。'+r[1]+' 项加载失败，请在 GW2 更新后重试。';
  r=/^Press keys for '(.+)'\\. ESC to cancel\\. Backspace or Delete to clear\\.$/.exec(s);
  if(r)return '请为“'+kxZh(r[1])+'”按键。ESC 取消，Backspace 或 Delete 清除。';
  r=/^These keys are already used by (.+)$/.exec(s);
  if(r)return '此组合键已被“'+kxZh(r[1])+'”使用。';
  r=/^Stop (.+)$/.exec(s);
  if(r)return '停止'+kxZh(r[1]);
  r=/^This spot is on another map \\((.+)\\)\\. Go there first\\.$/.exec(s);
  if(r)return '此标点位于另一张地图（'+r[1]+'），请先前往该地图。';
  r=/^Map:\\s*(.+)$/.exec(s);
  if(r)return '地图：'+r[1];
  return e;
}
`;
localized = runtime + localized;
acorn.parse(localized, { ecmaVersion: 'latest', sourceType: 'module' });
fs.writeFileSync(sourcePath, localized, 'utf8');
stats.totalEdits = edits.size;
fs.writeFileSync(path.join(__dirname, 'verification/localization-report.json'), JSON.stringify(stats, null, 2) + '\n');
console.log(JSON.stringify(stats));
