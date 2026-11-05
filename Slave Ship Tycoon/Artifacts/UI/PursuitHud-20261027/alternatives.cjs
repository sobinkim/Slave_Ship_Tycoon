const fs = require('fs');
const path = require('path');
const {pathToFileURL} = require('url');
const {chromium} = require('C:/Users/sobin/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright');
(async () => {
 const browser = await chromium.launch({headless:true, executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--allow-file-access-from-files']});
 const page = await browser.newPage({viewport:{width:540,height:160},deviceScaleFactor:2});
 await page.goto(pathToFileURL(path.join(__dirname,'Preview.html')).href);
 await page.evaluate(async()=>{await document.fonts.ready});
 await page.addStyleTag({content:`
 .pursuit-surface {opacity:.3}
 .pursuit-track {height:8px;top:26px;border-color:#77745d;background-color:#182323}
 .pursuit-fill {background-color:#aa9b67}
 .pursuit-gap-fill {display:none}
 .pursuit-position-line {display:none}
 .pursuit-route {left:4px;right:12px}
 .pursuit-marker-pointer {height:10px;width:20px;left:-10px}
 .pursuit-marker-pointer>div {height:3px}
 .pursuit-pointer-wide {width:20px}
 .pursuit-pointer-middle {width:12px}
 .pursuit-pointer-tip {width:4px}
 .pursuit-pointer-down {top:16px}
 .pursuit-enemy-marker>.pursuit-marker-name {color:#d5a28a}
 .pursuit-player-marker>.pursuit-marker-name {color:#e5ddc6}
 .pursuit-player-marker .pursuit-marker-pointer>div {background-color:#e5ddc6}
 .pursuit-player-marker {top:36px}
 .pursuit-player-marker>.pursuit-marker-name {top:6px}
 `});
 await page.evaluate(()=>{
  const route=document.querySelector('.pursuit-route');
  const brace=document.createElement('div');brace.id='mockGap';
  brace.style.cssText='position:absolute;left:29%;width:16%;top:25px;height:10px;border-left:2px solid #ded5bb;border-right:2px solid #d5a28a;background:#ded5bb33';route.appendChild(brace);
  document.getElementById('enemyFleetMarker').style.left='45%';
  document.getElementById('playerFleetMarker').style.left='29%';
  document.getElementById('escapeFill').style.width='45%';
 });
 await page.locator('#pursuitHud').screenshot({path:path.join(__dirname,'Alternative-A.png')});
 await page.addStyleTag({content:`
 .pursuit-route {left:0;right:12px}
 .pursuit-fleet-marker {top:0;height:64px}
 .pursuit-marker-pointer {display:none}
 .pursuit-marker-name {top:0!important;height:24px;left:-30px;width:60px}
 .pursuit-player-marker>.pursuit-marker-name {top:0!important}
 .pursuit-position-line {display:flex;left:-5px;width:10px;height:18px;top:21px!important;border:2px solid #1b2423}
 .pursuit-enemy-marker>.pursuit-position-line {background:#d5a28a}
 .pursuit-player-marker>.pursuit-position-line {background:#e5ddc6}
 #mockGap {display:none}
 .mock-gap-label {position:absolute;left:29%;width:16%;top:40px;height:24px;color:#b1ad9d;font-size:18px;text-align:center;align-items:center;justify-content:center}
 `});
 await page.evaluate(()=>{
  const label=document.createElement('div');label.className='mock-gap-label';label.textContent='거리 3.6';
  document.querySelector('.pursuit-route').appendChild(label);
  document.querySelector('#playerFleetMarker .pursuit-marker-name').style.top='0px';
 });
 await page.locator('#pursuitHud').screenshot({path:path.join(__dirname,'Alternative-B.png')});
 await browser.close();
})().catch(e=>{console.error(e);process.exitCode=1});
