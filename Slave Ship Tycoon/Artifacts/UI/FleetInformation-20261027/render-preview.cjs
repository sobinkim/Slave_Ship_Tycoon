const fs = require('fs');
const path = require('path');
const { pathToFileURL } = require('url');
const deps = 'C:/Users/sobin/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/';
const { chromium } = require(deps + 'playwright');
const { xml2js } = require(deps + 'xml-js');
const project = path.resolve(__dirname, '../../..');
const local = relative => pathToFileURL(path.join(project, relative)).href;
const fleetFile = 'Assets/SB/UI/Fleet/FleetScreen.uxml';
const asset = name => local('Artifacts/UIAudit-20261026/Proposal/assets/' + name);
const pixel = name => local('Assets/SB/UI/InGame/Icons/Pixel/' + name);
const escape = text => String(text).replaceAll('&', '&amp;').replaceAll('"', '&quot;').replaceAll('<', '&lt;');

function element(node) {
    if (node.type !== 'element' || node.name === 'ui:Style') return '';
    const type = node.name.replace('ui:', '');
    const attrs = node.attributes || {};
    const children = (node.elements || []).map(element).join('');
    if (type === 'UXML') return children;
    const tag = type === 'Button' ? 'button' : 'div';
    const classes = (attrs.class || '') + (type === 'Label' ? ' ui-label' : '');
    const id = attrs.name ? ` id="${attrs.name}"` : '';
    if (type === 'ScrollView') return `<div${id} class="${classes} unity-scroll-view"><div class="unity-scroll-view__content-viewport"><div class="unity-scroll-view__content-container">${children}</div></div></div>`;
    const text = type === 'Button' && attrs.text ? `<span class="preview-button-text">${escape(attrs.text)}</span>` : escape(attrs.text || '');
    return `<${tag}${id} class="${classes}">${text}${children}</${tag}>`;
}

function stylesheet(relative) {
    const folder = path.dirname(path.join(project, relative));
    return fs.readFileSync(path.join(project, relative), 'utf8')
        .replace(/@import[^;]*;/g, '')
        .replace(/url\("([^\"]+)"\)/g, (_, url) => url.startsWith('project:') ? 'none' : `url("${pathToFileURL(path.resolve(folder, url)).href}")`)
        .replace(/-unity-font-definition\s*:[^;]*;/g, '')
        .replace(/-unity-background-scale-mode:\s*scale-to-fit;/g, 'background-size: contain; background-repeat: no-repeat; background-position: center;')
        .replace(/-unity-background-scale-mode:\s*stretch-to-fill;/g, 'background-size: 100% 100%; background-repeat: no-repeat;')
        .replace(/-unity-slice-[^:]+:[^;]*;/g, '')
        .replace(/-unity-text-align:\s*(middle|upper)-(center|right|left);/g, (_, vertical, horizontal) => `align-items: ${vertical === 'middle' ? 'center' : 'flex-start'}; justify-content: ${horizontal === 'center' ? 'center' : horizontal === 'right' ? 'flex-end' : 'flex-start'}; text-align: ${horizontal};`);
}

const tree = xml2js(fs.readFileSync(path.join(project, fleetFile), 'utf8')).elements.find(node => node.type === 'element');
const markup = element(tree);
const common = stylesheet('Assets/SB/UI/Shared/Styles/HarborTheme.uss');
const fleet = stylesheet('Assets/SB/UI/Fleet/FleetScreen.uss');
const base = `
@font-face{font-family:Galmuri;src:url("${asset('Galmuri11.ttf')}")}
*{box-sizing:border-box;min-width:0;border-style:solid;border-width:0;border-radius:0}
html,body{margin:0;width:540px;height:960px;overflow:hidden;background:#141b18}
body{font-family:Galmuri,sans-serif;color:#e5ddc6;-webkit-font-smoothing:none}
div,button{display:flex;flex-direction:column;position:relative;flex-shrink:1}
button{font:inherit;appearance:none;cursor:pointer;align-items:stretch}
.ui-label{white-space:pre;flex-direction:row;flex-shrink:0;line-height:1.4;align-items:center;margin:0;padding:0}
#device{width:1080px;height:1920px;transform:scale(.5);transform-origin:top left;position:relative;background:#30312e}
.unity-scroll-view__content-viewport{flex:1;min-height:0;overflow:auto;scrollbar-width:thin;scrollbar-color:#6e705b transparent}
.unity-scroll-view__content-container{flex-shrink:0}
.fleet-frame{position:relative;background-image:none!important}
.fleet-frame::before{content:"";position:absolute;inset:0;border:24px solid transparent;border-image:var(--preview-frame) 12 fill stretch;pointer-events:none}
.fleet-frame>*{z-index:1}
.preview-button-text{position:relative;z-index:1;align-self:center}
.money{position:absolute;inset:0 0 auto;height:48px;flex-direction:row;background:#30332e url("${pixel('Currency-Nautical-Bar.png')}") center/100% 100%;align-items:center;font-size:32px}
.money>div{width:33.333%;flex-direction:row;align-items:center;padding:0 12px}
.money img{width:32px;height:32px;margin-right:8px;image-rendering:pixelated}
.xp{position:absolute;top:48px;left:0;right:0;height:28px;background:#263937;flex-direction:row;align-items:center;font-size:22px}
.xp::before{content:"";position:absolute;inset:0 auto 0 0;width:49%;background:#3c8293}
.xp>span{z-index:1}.xp>span:first-child{margin-left:12px}.xp>span:last-child{margin-left:auto;margin-right:12px}
.xp img{position:absolute;width:44px;height:28px;left:47%;object-fit:contain;image-rendering:pixelated}
.preview-nav{position:absolute;left:0;right:0;bottom:0;height:132px;flex-direction:row;background:#242c28;border-top:3px solid #1a211e}
.preview-nav>div{width:25%;align-items:center;justify-content:center;padding-bottom:8px;border-top:3px solid transparent;font-size:32px;color:#a4b5a8}
.preview-nav>div.active{background:#383c30;border-top-color:#c5ab79;color:#e2c88a}
.preview-nav i{display:block;width:96px;height:96px;margin-top:-24px;background-position:center;background-size:contain;background-repeat:no-repeat;image-rendering:pixelated}
.preview-nav i.fruit{transform:translateY(-6px) scale(1.15)}
.preview-nav i.atlas{background-image:url("${pixel('MenuIcons-v7.png')}");background-size:325.8px 108.6px;transform:translateY(-6px) scale(1.2)}
.preview-nav i.fleet{background-position:-114.6px -6.6px}.preview-nav i.recruit{background-position:-226.8px -6px}
.preview-nav span{margin-top:-4px}
`;

const html = `<!doctype html><meta charset="utf-8"><title>함대 편성 배치 미리보기 · 실제 게임 캡처 아님</title><style>${base}${common}${fleet}</style><div id="device"><div class="money"><div><img src="${pixel('Gold.png')}">24,859</div><div><img src="${pixel('Diamond.png')}">53</div><div><img src="${pixel('Emerald.png')}">3,160</div></div><div class="xp"><span>Lv. 28</span><img src="${pixel('Experience-Ship.png')}"><span>6.73K / 13.7K</span></div>${markup}<div class="preview-nav"><div><i style="background-image:url('${pixel('UiUpgrade.png')}')"></i><span>강화</span></div><div><i class="fruit" style="background-image:url('${pixel('UiSkillFruit-v9.png')}')"></i><span>스킬</span></div><div class="active"><i class="atlas fleet"></i><span>함대</span></div><div><i class="atlas recruit"></i><span>모집</span></div></div></div>`;
fs.writeFileSync(path.join(__dirname, 'Preview.html'), html);

(async () => {
    const browser = await chromium.launch({ headless: true, executablePath: 'C:/Program Files/Google/Chrome/Application/chrome.exe', args: ['--allow-file-access-from-files'] });
    const page = await browser.newPage({ viewport: { width: 540, height: 960 }, deviceScaleFactor: 1 });
    const errors = [];
    page.on('pageerror', error => errors.push(String(error)));
    await page.goto(pathToFileURL(path.join(__dirname, 'Preview.html')).href);
    await page.evaluate(async ({ assetRoot }) => {
        await document.fonts.ready;
        const ships = [
            ['Escort_A.png', '전설 호위선', 8], ['Escort_B.png', '정예 호위선', 4],
            ['Escort_C.png', '정규 호위선', 3], ['Escort_IroncladDefender.png', '철갑 방어함', 3],
            ['HarpoonRaider.png', '작살 습격함', 2], ['Escort_CrusherShip.png', '파쇄선', 1],
            ['Escort_HealingSupportShip.png', '회복 지원함', 1], ['Escort_SmokeSupportShip.png', '연막 교란함', 3]
        ];
        const icon = image => `<div class="ship-icon" style="background-image:url('${assetRoot + image}')"></div>`;
        const columns = [['후열', [null, 'MainShip.png', null]], ['중열', ['Escort_C.png', 'Escort_C.png', 'Escort_C.png']], ['전열', ['Escort_C.png', null, 'Escort_C.png']]];
        document.querySelector('#playerColumns').innerHTML = columns.map(([label, slots]) => `<div class="formation-column"><div class="column-title ui-label">${label}</div><div class="formation-cells">${slots.map(image => `<button class="formation-slot">${icon(image || '')}<div class="ship-name ui-label ${image ? 'hidden' : ''}">비어 있음</div>${image === 'MainShip.png' ? '<div class="ship-count ui-label">본선 고정</div>' : ''}</button>`).join('')}</div></div>`).join('');
        document.querySelectorAll('.formation-slot .ship-icon').forEach(element => { if (element.style.backgroundImage.endsWith("assets/\")")) element.style.backgroundImage = 'none'; });
        document.querySelector('#enemyColumns').innerHTML = ['전열', '중열', '후열'].map(label => `<div class="formation-column"><div class="column-title ui-label">${label}</div><div class="formation-cells enemy-column">${Array.from({ length: 4 }, () => '<div class="enemy-marker-cell"><div class="enemy-marker"></div></div>').join('')}</div></div>`).join('');
        document.querySelector('#inventoryGrid').innerHTML = ships.map(([image, name, count]) => `<button class="ship-card fleet-inventory-card"><div class="fleet-card-frame">${icon(image)}<div class="ship-count ui-label">×${count}</div></div><div class="ship-name ui-label">${name}</div></button>`).join('');
        document.querySelector('#attackDescription').textContent = '함선을 누르면 공격 우선순위와 아군 지원 범위를 확인합니다.';
        for (const id of ['attackRole', 'affectedSummary', 'statusLabel']) document.getElementById(id).style.display = 'none';
    }, { assetRoot: asset('') });

    async function settle() {
        await page.evaluate(() => {
            for (const element of document.querySelectorAll('.formation-slot,.fleet-card-frame')) element.style.height = element.getBoundingClientRect().width * 2 + 'px';
            for (const element of document.querySelectorAll('.formation-slot,.fleet-card-frame,.selected-ship-frame,.action-row>button')) {
                const image = getComputedStyle(element).backgroundImage;
                if (image.includes('Fleet-Frame-')) {
                    element.style.setProperty('--preview-frame', image);
                    element.classList.add('fleet-frame');
                }
            }
        });
        await page.waitForTimeout(80);
    }

    await settle();
    await page.screenshot({ path: path.join(__dirname, 'Fleet-Overview.png') });
    fs.writeFileSync(path.join(__dirname, 'Preview.html'), await page.content());
    await page.evaluate(({ ship }) => {
        const slot = document.querySelectorAll('#playerColumns .formation-slot')[3];
        slot.classList.add('is-selected');
        slot.classList.remove('fleet-frame');
        document.querySelector('#selectedShipFrame').classList.remove('hidden');
        document.querySelector('#selectedShipIcon').style.backgroundImage = `url("${ship}")`;
        document.querySelector('#attackName').textContent = '정규 호위선';
        document.querySelector('#attackDescription').textContent = '단일 대상 · 포탄 공격\n적 전열 → 중열 → 후열\n조건에 맞는 적이 없으면 다른 생존 적 공격';
        document.querySelector('#attackDescription').style.whiteSpace = 'pre-line';
        document.querySelector('.enemy-column').classList.add('is-target');
        document.querySelectorAll('.enemy-column.is-target .enemy-marker').forEach(element => { element.style.backgroundColor = '#c5ab79'; element.style.clipPath = 'polygon(50% 0,65% 25%,75% 25%,75% 35%,100% 50%,75% 65%,75% 75%,65% 75%,50% 100%,35% 75%,25% 75%,25% 65%,0 50%,25% 35%,25% 25%,35% 25%)'; element.style.backgroundImage = 'none'; });
    }, { ship: asset('Escort_C.png') });
    await settle();
    await page.screenshot({ path: path.join(__dirname, 'Fleet-Selected.png') });
    fs.writeFileSync(path.join(__dirname, 'Preview-Selected.html'), await page.content());
    const report = await page.evaluate(() => {
        const rect = selector => { const r = document.querySelector(selector).getBoundingClientRect(); return { x: r.x, y: r.y, width: r.width, height: r.height, bottom: r.bottom }; };
        return {
            previewOnly: true,
            player: rect('#playerSide'), enemy: rect('#enemySide'),
            slotsSquare: [...document.querySelectorAll('.formation-slot,.fleet-card-frame')].every(element => { const r = element.getBoundingClientRect(); return Math.abs(r.width - r.height) < .5; }),
            enemyMarkers: document.querySelectorAll('.enemy-marker').length,
            inventory: rect('#inventoryScroll'), footer: rect('.fleet-footer'), nav: rect('.preview-nav'),
            clippedText: [...document.querySelectorAll('.ui-label')].filter(element => element.clientWidth && element.scrollWidth > element.clientWidth + 2).map(element => element.textContent)
        };
    });
    fs.writeFileSync(path.join(__dirname, 'Layout-Report.json'), JSON.stringify({ errors, ...report }, null, 2));
    console.log(JSON.stringify({ errors, ...report }));
    await browser.close();
})().catch(error => { console.error(error); process.exitCode = 1; });
