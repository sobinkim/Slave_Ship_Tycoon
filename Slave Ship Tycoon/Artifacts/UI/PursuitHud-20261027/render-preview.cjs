const fs = require('fs');
const path = require('path');
const { pathToFileURL } = require('url');
const deps = 'C:/Users/sobin/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/';
const { chromium } = require(deps + 'playwright');
const { xml2js } = require(deps + 'xml-js');
const project = path.resolve(__dirname, '../../..');
const file = relative => pathToFileURL(path.join(project, relative)).href;

function markup(node) {
    if (node.type !== 'element' || node.name === 'ui:Style') return '';
    const type = node.name.replace('ui:', '');
    const attrs = node.attributes || {};
    const children = (node.elements || []).map(markup).join('');
    if (type === 'UXML') return children;
    const tag = type === 'Button' ? 'button' : 'div';
    const text = (attrs.text || '').replaceAll('&', '&amp;').replaceAll('<', '&lt;');
    return `<${tag}${attrs.name ? ` id="${attrs.name}"` : ''} class="${attrs.class || ''}${type === 'Label' ? ' ui-label' : ''}">${type === 'Button' ? `<span>${text}</span>` : text}${children}</${tag}>`;
}

function css(relative) {
    const folder = path.dirname(path.join(project, relative));
    return fs.readFileSync(path.join(project, relative), 'utf8')
        .replace(/@import[^;]*;/g, '')
        .replace(/url\("([^\"]+)"\)/g, (_, value) => value.startsWith('project:') ? 'none' : `url("${pathToFileURL(path.resolve(folder, value)).href}")`)
        .replace(/-unity-font-definition:[^;]*;/g, '')
        .replace(/-unity-slice-[^:]+:[^;]*;/g, '')
        .replace(/-unity-background-scale-mode:\s*stretch-to-fill;/g, 'background-size:100% 100%;background-repeat:no-repeat;')
        .replace(/-unity-background-scale-mode:\s*scale-to-fit;/g, 'background-size:contain;background-position:center;background-repeat:no-repeat;')
        .replace(/-unity-text-align:\s*middle-(center|right);/g, (_, alignment) => `align-items:center;justify-content:${alignment === 'right' ? 'flex-end' : 'center'};text-align:${alignment};`)
        .replaceAll('> VisualElement', '> div');
}

const source = xml2js(fs.readFileSync(path.join(project, 'Assets/SB/UI/Bounty/BountyPursuit.uxml'), 'utf8')).elements.find(node => node.type === 'element');
const styles = css('Assets/SB/UI/Shared/Styles/HarborTheme.uss') + css('Assets/SB/UI/Bounty/BountyPursuit.uss');
const html = `<!doctype html><meta charset="utf-8"><title>추적 HUD 미리보기 · 실제 Game 뷰 캡처 아님</title><style>
@font-face{font-family:Galmuri;src:url("${file('Artifacts/UIAudit-20261026/Proposal/assets/Galmuri11.ttf')}")}
*{box-sizing:border-box;border-width:0;border-style:solid;border-radius:0;min-width:0}
html,body{margin:0;width:540px;height:400px;overflow:hidden;background:#111e29;font-family:Galmuri,sans-serif}
div,button{display:flex;flex-direction:column;position:relative;flex-shrink:1}
button{font:inherit;appearance:none;align-items:stretch}
.ui-label{flex-direction:row;flex-shrink:0;line-height:1.3;align-items:center;white-space:pre}
#device{width:1080px;height:800px;transform:scale(.5);transform-origin:top left;background:url("${file('Artifacts/UIAudit-20261026/Proposal/assets/Night-Battle.png')}") center top/1080px 1920px}
button>span{position:relative;z-index:1;align-self:center}
${styles}
.pursuit-retreat{align-items:center;justify-content:center}
</style><div id="device">${markup(source)}</div>`;
fs.writeFileSync(path.join(__dirname, 'Preview.html'), html);

(async () => {
    const browser = await chromium.launch({ headless: true, executablePath: 'C:/Program Files/Google/Chrome/Application/chrome.exe', args: ['--allow-file-access-from-files'] });
    const page = await browser.newPage({ viewport: { width: 540, height: 400 }, deviceScaleFactor: 2 });
    const errors = [];
    page.on('pageerror', error => errors.push(String(error)));
    await page.goto(pathToFileURL(path.join(__dirname, 'Preview.html')).href);
    await page.evaluate(async () => {
        await document.fonts.ready;
        document.getElementById('pursuitRoot').classList.remove('pursuit-hidden');
    });
    const states = [
        { name: 'Chasing', progress: .35, gap: 3.6 },
        { name: 'Burst', progress: .65, gap: 10, bursting: true },
        { name: 'Entering', progress: 0, gap: 3.6 },
        { name: 'Success', progress: .9, gap: 3.6, hint: '추적 성공 · 다이아 1,000 획득', result: true, success: true },
        { name: 'Destination', progress: 1, gap: 3.6, hint: '추적 실패 · 해적선 도주', result: true, failed: true }
    ];
    const reports = [];
    for (const state of states) {
        await page.evaluate(state => {
            const get = id => document.getElementById(id);
            get('pursuitHint').textContent = state.hint || '';
            get('pursuitHint').classList.toggle('pursuit-hidden', !state.result);
            for (const [className, value] of [['is-bursting', state.bursting], ['is-out-of-range', state.out], ['is-time-warning', state.warning], ['is-success', state.success], ['is-failed', state.failed]]) get('pursuitHud').classList.toggle(className, !!value);
            const enemyDistance = 3.6 + state.progress * 60 * 4.3;
            const courseDistance = enemyDistance + (1 - state.progress) * 60 * 6.2;
            const enemy = (.08 + .92 * Math.min(1, enemyDistance / courseDistance)) * 100;
            const player = .92 * Math.max(0, Math.min(1, (enemyDistance - state.gap) / courseDistance)) * 100;
            get('escapeFill').style.width = enemy + '%';
            const margin = Math.min(50, 64 / get('pursuitRoute').getBoundingClientRect().width * 50);
            get('fleetGapCaption').style.left = Math.max(margin, Math.min(100 - margin, (enemy + player) / 2)) + '%';
            get('fleetGapText').textContent = '거리 ' + state.gap.toFixed(1);
            get('enemyFleetMarker').style.left = enemy + '%';
            get('playerFleetMarker').style.left = player + '%';
        }, state);
        await page.locator('#pursuitHud').screenshot({ path: path.join(__dirname, state.name + '.png') });
        reports.push(await page.evaluate(name => {
            const hud = document.getElementById('pursuitHud').getBoundingClientRect();
            const clipped = [...document.querySelectorAll('.ui-label')].filter(element => element.clientWidth && element.scrollWidth > element.clientWidth + 2).map(element => element.textContent);
            const markerInside = [...document.querySelectorAll('.pursuit-marker-name,.pursuit-marker-pointer')].every(element => { const r = element.getBoundingClientRect(); return r.left >= hud.left && r.right <= hud.right && r.top >= hud.top && r.bottom <= hud.bottom; });
            const textInside = [...document.querySelectorAll('.ui-label')].filter(element => element.clientWidth).every(element => { const r = element.getBoundingClientRect(); return r.left >= hud.left && r.right <= hud.right && r.top >= hud.top && r.bottom <= hud.bottom; });
            return { name, width: hud.width, height: hud.height, clipped, markerInside, textInside };
        }, state.name));
        if (state.name === 'Chasing') fs.writeFileSync(path.join(__dirname, 'Preview.html'), await page.content());
    }
    fs.writeFileSync(path.join(__dirname, 'Layout-Report.json'), JSON.stringify({ previewOnly: true, errors, reports }, null, 2));
    console.log(JSON.stringify({ errors, reports }));
    await browser.close();
})().catch(error => { console.error(error); process.exitCode = 1; });
