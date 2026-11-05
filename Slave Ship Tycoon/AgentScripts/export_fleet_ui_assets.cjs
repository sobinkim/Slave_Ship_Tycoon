const {chromium}=require('C:/Users/sobin/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright');
const path=require('path');
const fs=require('fs');
(async()=>{
 const source=path.resolve(__dirname,'../Artifacts/UIAudit-20261026/Proposal/assets');
 const output=path.resolve(__dirname,'../Assets/SB/UI/Fleet/Art');
 fs.mkdirSync(output,{recursive:true});
 const browser=await chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe'});
 for(const [name,width,height] of [['Fleet-Frame-idle',80,80],['Fleet-Frame-selected',80,80],['Fleet-Frame-protected',80,80],['Pixel-Divider-Cap',40,8],['Panel-Paint',128,128]]){
  const page=await browser.newPage({viewport:{width,height},deviceScaleFactor:1});
  await page.goto('file:///'+path.join(source,name+'.svg').replaceAll('\\','/'));
  if(name==='Panel-Paint') await page.locator('svg').evaluate(svg=>svg.style.opacity='0.4');
  await page.screenshot({path:path.join(output,name+'.png'),omitBackground:true});
  await page.close();
 }
 fs.copyFileSync(path.join(source,'Enemy-Position-Pixel.png'),path.join(output,'Enemy-Position-Pixel.png'));
 await browser.close();
})().catch(error=>{console.error(error);process.exitCode=1});
