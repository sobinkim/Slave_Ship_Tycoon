const {chromium}=require('C:/Users/sobin/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright');
const path=require('path');
const fs=require('fs');
(async()=>{
 const root=path.resolve(__dirname,'../Artifacts/UIAudit-20261026/Proposal');
 const browser=await chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--allow-file-access-from-files']});
 const page=await browser.newPage({viewport:{width:1380,height:1220},deviceScaleFactor:2});
 const errors=[];page.on('pageerror',e=>errors.push(String(e)));
 await page.goto('file:///'+path.join(root,'index.html').replaceAll('\\','/'));
 await page.evaluate(()=>document.fonts.ready);
 const names=await page.evaluate(()=>Object.keys(screens));const checks=[];
 for(const key of names){
   await page.evaluate(k=>selectScreen(k),key);await page.waitForTimeout(100);
   await page.locator('#device').screenshot({path:path.join(root,key+'.png')});
   checks.push(await page.evaluate(k=>({key:k,missingImages:[...document.querySelector('.screen.active').querySelectorAll('img')].filter(i=>!i.complete||i.naturalWidth===0).map(i=>i.src),overflow:[...document.querySelector('.screen.active').querySelectorAll('.btn,h1,h2,h3,.money,.column-names')].filter(e=>e.scrollWidth>e.clientWidth+2).map(e=>({text:e.textContent,width:e.clientWidth,scroll:e.scrollWidth}))}),key));
   if(key==='fleet') checks.push(await page.evaluate(()=>{
     const screen=document.querySelector('[data-screen="fleet"]');
     const player=screen.querySelector('.player-tactics').getBoundingClientRect();
     const enemy=screen.querySelector('.enemy-tactics').getBoundingClientRect();
     const playerGrid=screen.querySelector('.player-grid').getBoundingClientRect();
     const enemyGrid=screen.querySelector('.enemy-grid').getBoundingClientRect();
     const slots=[...screen.querySelectorAll('.enemy-cell')];
     const icon=screen.querySelector('.inventory-card>div').getBoundingClientRect();
     return {
       fleetInventoryClear:screen.querySelector('.ship-inventory').getBoundingClientRect().bottom<=screen.querySelector('.fleet-foot').getBoundingClientRect().top,
       enemyFormationSlots:slots.length,
       formationPanelsWidthDifference:Math.abs(player.width-enemy.width),
       formationGridHeightDifference:Math.abs(playerGrid.height-enemyGrid.height),
       formationGridTopDifference:Math.abs(playerGrid.top-enemyGrid.top),
       inventoryIconSquare:Math.abs(icon.width-icon.height)<1
     };
   }));
 }
 await page.evaluate(()=>selectScreen('pursuit'));
 await page.locator('[data-screen="pursuit"] [data-growth="content"]').click();
 await page.locator('#device').screenshot({path:path.join(root,'content-upgrades.png')});
 await page.locator('[data-view="before"]').click();checks.push({beforeToggle:await page.locator('#device').evaluate(e=>e.classList.contains('before'))});
 await page.locator('[data-select="cargo"]').click();
 const old=await page.locator('[data-screen="cargo"] .stepper b').first().textContent();await page.locator('[data-screen="cargo"] .stepper button').nth(1).click();
 checks.push({quantityMockup:Number(await page.locator('[data-screen="cargo"] .stepper b').first().textContent())===Number(old)+1});
 await page.locator('[data-screen="cargo"] .stepper button').nth(0).click();
 fs.writeFileSync(path.join(root,'Render-Report.json'),JSON.stringify({errors,checks},null,2));
 const framePage=await browser.newPage({viewport:{width:64,height:64},deviceScaleFactor:1});
 for(const name of ['Icon-Frame','Icon-Frame-Selected']){
   await framePage.goto('file:///'+path.join(root,'assets',name+'.svg').replaceAll('\\','/'));
   await framePage.screenshot({path:path.join(root,'assets',name+'.png'),omitBackground:true});
 }
 console.log(JSON.stringify({errors,checks}));await browser.close();
})().catch(e=>{console.error(e);process.exitCode=1});
