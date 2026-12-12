const assert = require('node:assert/strict');
const fs = require('node:fs');
const http = require('node:http');
const path = require('node:path');
const { chromium } = require('playwright');

const project = path.resolve(__dirname, '..');
const wwwroot = path.resolve(process.argv[2] || path.join(project, 'wwwroot'));
const screenshots = path.join(project, '..');
const mime = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.woff2': 'font/woff2' };
const server = http.createServer((req, res) => {
  const relative = decodeURIComponent(new URL(req.url, 'http://localhost').pathname).replace(/^\/+/, '') || 'main-shell.html';
  const file = path.resolve(wwwroot, relative);
  if (!file.startsWith(wwwroot + path.sep) || !fs.existsSync(file) || !fs.statSync(file).isFile()) {
    res.writeHead(404); res.end(); return;
  }
  res.writeHead(200, { 'Content-Type': mime[path.extname(file)] || 'application/octet-stream', 'Cache-Control': 'no-store' });
  fs.createReadStream(file).pipe(res);
});

async function main() {
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  const browser = await chromium.launch({ executablePath: 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe', headless: true });
  const errors = [], bridgeErrors = [], checks = [];
  try {
    const context = await browser.newContext({ viewport: { width: 1200, height: 800 }, locale: 'zh-CN' });
    await context.addInitScript(() => {
      window.__kxTestMessages = [];
      window.chrome ??= {};
      window.chrome.webview = { postMessage: message => window.__kxTestMessages.push(message), addEventListener() {}, removeEventListener() {} };
    });
    const page = await context.newPage();
    page.on('pageerror', e => errors.push(e.message));
    page.on('console', message => { if (/bridge.*(?:invalid|fail|reject)|invalid.*payload/i.test(message.text())) bridgeErrors.push(message.text()); });
    await page.goto(`http://127.0.0.1:${server.address().port}/main-shell.html`);
    await page.waitForFunction(() => typeof window.kxShellReceive === 'function' && document.getElementById('root').childElementCount > 0);
    const receive = async (tab, channel, payload) => {
      await page.evaluate(([t, c, p]) => window.kxShellReceive(t, c, p), [tab, channel, payload]);
      await page.waitForTimeout(80);
    };
    await receive(null, 'shellConfig', {
      tabs: ['teleports', 'cheats', 'mapMaking', 'hotkeys', 'about', 'debug'], defaultTab: 'teleports', version: '4.3.1', username: '汉化测试',
      about: { appName: 'KX Trainer Pro', version: '4.3.1', teleportNotice: 'Do not teleport between waypoints too fast. This may cause a ban.\nOther teleports are safe.', copyright: '© 2026 KX Tools. All rights reserved.' }
    });
    await receive(null, 'gameConnection', { state: 'Ready', message: 'Ready. Connected to GW2.' });
    await receive(null, 'mapSyncStatus', { text: 'Maps up to date', isRunning: false, isSynced: true, hasUsableData: true });
    await receive('hotkeys', 'state', {
      rows: [
        { actionId: 'Sprint', actionName: 'Sprint', description: 'Turn sprint on or off.', keyDisplay: 'Ctrl+S', state: 0 },
        { actionId: 'AirWalk', actionName: 'Air Walk', description: 'Turn air walking on or off.', keyDisplay: '', state: 1 }
      ], selectedIndex: 0, statusMessage: "Press keys for 'Sprint'. ESC to cancel. Backspace or Delete to clear.", suspendHotkeys: true
    });
    await receive('config', 'fileTree', { nodes: [{ name: 'Default.json', fullPath: 'C:\\Test\\Default.json', isDirectory: false }, { name: 'MyProfile.json', fullPath: 'C:\\Test\\MyProfile.json', isDirectory: false }], selectedPath: 'C:\\Test\\MyProfile.json' });
    assert.equal(await page.locator('html').getAttribute('lang'), 'zh-CN');
    assert.equal(await page.title(), 'KX 训练器 Pro_By:卡卡汉化');
    checks.push('Chinese language and title');
    const readyView = await page.evaluate(() => ({ body: document.body.innerText, titles: [...document.querySelectorAll('[title],[aria-label]')].map(e => e.title || e.getAttribute('aria-label')) }));
    let body = readyView.body;
    fs.writeFileSync(path.join(__dirname, 'browser-initial-state.json'), JSON.stringify(readyView, null, 2));
    await page.screenshot({ path: path.join(screenshots, '界面预览-主界面.png'), fullPage: true });
    assert(JSON.stringify(readyView).includes('就绪。已连接 GW2。'));
    checks.push('Ready status is translated without changing the bridge enum');

    // Capture the real controls so translation changes can be reviewed visually.
    const controls = await page.locator('button').evaluateAll(buttons => buttons.map(b => ({ text: b.innerText, ariaLabel: b.getAttribute('aria-label'), title: b.getAttribute('title'), disabled: b.disabled })));
    fs.writeFileSync(path.join(__dirname, 'browser-controls.json'), JSON.stringify(controls, null, 2));

    await receive(null, 'navigateTab', { tab: 'hotkeys' });
    body = await page.locator('body').innerText();
    assert(body.includes('冲刺') && body.includes('切换冲刺开关。') && body.includes('未绑定'));
    assert(body.includes('请为“冲刺”按键。ESC 取消，Backspace 或 Delete 清除。'));
    assert(body.includes('Ctrl+S'));
    checks.push('Hotkey actions, descriptions and binding hints are translated; key names are preserved');
    await page.screenshot({ path: path.join(screenshots, '界面预览-热键.png'), fullPage: true });
    await page.getByRole('button', { name: '点击绑定热键: 冲刺', exact: true }).click();
    const outgoing = await page.evaluate(() => window.__kxTestMessages);
    assert(outgoing.some(m => m.type === 'bindHotkey' && m.index === 0));
    checks.push('Hotkey button keeps the original bindHotkey command and numeric row index');

    await receive(null, 'navigateTab', { tab: 'about' });
    body = await page.locator('body').innerText();
    assert(body.includes('记住窗口位置') && body.includes('免责声明'));
    assert(body.includes('请勿在路径点之间传送过快，否则可能导致封号。'));
    assert(body.includes('其他传送方式是安全的。'));
    checks.push('New settings and multiline backend notices are translated');
    await page.screenshot({ path: path.join(screenshots, '界面预览-设置.png'), fullPage: true });
    await page.getByRole('button', { name: '重置', exact: true }).click();
    body = await page.locator('body').innerText();
    assert(body.includes('将“MyProfile”重置为初始默认值？所有设置都会恢复并保存。'));
    await page.getByRole('button', { name: '重置', exact: true }).last().click();
    assert((await page.evaluate(() => window.__kxTestMessages)).some(m => m.type === 'resetToDefaults' && m.path === 'C:\\Test\\MyProfile.json'));
    await receive('config', 'confirmRequest', { requestId: 12, title: 'Reset Profile', message: 'Reset "MyProfile" to factory defaults? All settings will be restored and saved.', confirmLabel: 'Reset' });
    body = await page.locator('body').innerText();
    assert(body.includes('重置配置档') && body.includes('将“MyProfile”重置为初始默认值？所有设置都会恢复并保存。'));
    await page.getByRole('button', { name: '重置', exact: true }).last().click();
    assert((await page.evaluate(() => window.__kxTestMessages)).some(m => m.type === 'confirmResponse' && m.requestId === 12 && m.accepted === true));
    checks.push('Profile reset dialogs translate text while preserving paths, request IDs and confirmation commands');

    await receive(null, 'navigateTab', { tab: 'cheats' });
    assert((await page.locator('body').innerText()).includes('隐身等级'));
    assert((await page.locator('body').innerText()).includes('保存当前位置'));
    checks.push('New invisibility labels and Quick Spot controls are translated');
    await page.screenshot({ path: path.join(screenshots, '界面预览-功能.png'), fullPage: true });

    await receive(null, 'gameConnection', { state: 'WaitingForProcess', message: 'Start GW2. We connect automatically.' });
    assert((await page.locator('body').innerText()).includes('启动 Guild Wars 2，我们将自动连接。'));
    assert((await page.locator('body').innerText()).includes('未检测到 GW2'));
    checks.push('Disconnected status and blocked action hints are translated');

    await receive(null, 'gameConnection', { state: 'Ready', message: 'Ready. 2 parts failed. Try after a GW2 update.' });
    assert(await page.getByLabel('就绪。2 项加载失败，请在 GW2 更新后重试。', { exact: true }).count() > 0);
    checks.push('Parameterized connection messages are translated');

    await receive('config', 'message', { id: 2002, kind: 'warning', title: 'Warning', message: 'Official maps cannot be edited.', variant: 'warning' });
    assert((await page.locator('body').innerText()).includes('官方地图无法编辑。'));
    checks.push('Backend toast messages are translated without changing severity');

    await receive(null, 'infoDialogRequest', { id: 2003, title: 'Your maps moved', message: 'We found personal maps next to the trainer and moved them to Documents.\nSave new maps here from now on:', personalMapsPath: 'C:\\Test\\Personal', primaryLabel: 'OK', secondaryActionLabel: 'Open folder' });
    await page.waitForTimeout(700);
    body = await page.locator('body').innerText();
    assert(body.includes('地图已迁移') && body.includes('今后请将新地图保存到此处：') && body.includes('C:\\Test\\Personal'));
    await page.getByRole('button', { name: '确定', exact: true }).last().click();
    assert((await page.evaluate(() => window.__kxTestMessages)).some(m => m.type === 'infoDialogDismissed' && m.id === 2003));
    checks.push('Backend information dialogs and button labels are translated; file paths and dialog IDs are preserved');

    await page.setViewportSize({ width: 420, height: 780 });
    await receive(null, 'miniModeChanged', { active: true });
    assert((await page.locator('body').innerText()).includes('浮层模式'));
    assert(await page.getByLabel('展开为伴侣模式', { exact: true }).count() > 0);
    await page.screenshot({ path: path.join(screenshots, '界面预览-浮层.png'), fullPage: true });
    checks.push('Compact overlay mode displays Chinese labels and keeps usable controls');

    assert.deepEqual(errors, []);
    assert.deepEqual(bridgeErrors, []);
    const allOutgoing = await page.evaluate(() => window.__kxTestMessages);
    const report = { result: 'passed', wwwroot, checks, pageErrors: errors, bridgeErrors, outgoingCommandTypes: [...new Set(allOutgoing.map(m => m.type))] };
    fs.writeFileSync(path.join(__dirname, 'browser-report.json'), JSON.stringify(report, null, 2) + '\n');
    console.log(JSON.stringify(report));
  } finally {
    await browser.close();
    await new Promise(resolve => server.close(resolve));
  }
}
main().catch(e => { console.error(e); server.close(); process.exitCode = 1; });
