const {chromium}=require('C:/Users/sobin/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright');
(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true});
 const page=await browser.newPage({viewport:{width:1080,height:1920}});
 await page.goto('file:///C:/Users/sobin/Videos/%ED%99%94%EB%A9%B4%20%EB%85%B9%ED%99%94/%ED%99%94%EB%A9%B4%20%EB%85%B9%ED%99%94%20%EC%A4%91%202026-10-28%20230655.mp4');
 await page.waitForFunction(()=>document.querySelector('video')?.readyState>=2);
 console.log(await page.locator('video').evaluate(v=>({duration:v.duration,width:v.videoWidth,height:v.videoHeight})));
 await page.locator('video').evaluate(v=>{v.pause();v.controls=false;});
 for(const time of [0,3,5,6,7,8,9,10,11,12,13]) {
  await page.locator('video').evaluate((v,t)=>new Promise(resolve=>{v.addEventListener('seeked',resolve,{once:true});v.currentTime=t;}),time);
  await page.locator('video').screenshot({path:`C:/Users/sobin/Slave_Ship_Tycoon/Slave Ship Tycoon/Artifacts/QA/BossApproach-20261028/video-${time}.png`});
 }
 await browser.close();
})();
