const {spawn}=require('child_process');
const fs=require('fs');
const child=spawn('C:/Users/sobin/AppData/Local/Unity/bin/unity.exe',['mcp','--project-path',process.cwd()],{cwd:process.cwd(),windowsHide:true,stdio:['pipe','pipe','pipe']});
let seq=0,buffer='',errors='';const pending=new Map();
child.stderr.on('data',d=>errors+=d.toString());
child.stdout.on('data',d=>{buffer+=d;let n;while((n=buffer.indexOf('\n'))>=0){const line=buffer.slice(0,n);buffer=buffer.slice(n+1);try{const m=JSON.parse(line);if(pending.has(m.id)){const p=pending.get(m.id);pending.delete(m.id);clearTimeout(p.timer);m.error?p.reject(Error(JSON.stringify(m.error))):p.resolve(m.result)}}catch{}}});
function request(method,params){return new Promise((resolve,reject)=>{const id=++seq;const timer=setTimeout(()=>reject(Error('MCP timeout '+method)),30000);pending.set(id,{resolve,reject,timer});child.stdin.write(JSON.stringify({jsonrpc:'2.0',id,method,params})+'\n')})}
(async()=>{try{
 await request('initialize',{protocolVersion:'2024-11-05',capabilities:{},clientInfo:{name:'Codex-Unity-QA',version:'1.0'}});
 child.stdin.write(JSON.stringify({jsonrpc:'2.0',method:'notifications/initialized'})+'\n');
 let tools=[];
 for(let i=0;i<100;i++){tools=(await request('tools/list',{})).tools;if(tools.length)break;await new Promise(r=>setTimeout(r,300))}
 if(!tools.length)throw Error('No Unity MCP tools. '+errors);
 if(process.argv[2]==='--interactive') {
  fs.writeFileSync('Artifacts/QA/FleetExit/mcp-tools.json',JSON.stringify(tools,null,2));
  console.log('MCP READY '+JSON.stringify(tools.map(t=>t.name)));
  await new Promise(resolve=>{require('readline').createInterface({input:process.stdin}).on('line',async line=>{try{if(line==='exit'){resolve();return}console.log(JSON.stringify(await request('tools/call',JSON.parse(line))))}catch(e){console.log(JSON.stringify({error:e.message}))}})});
 } else if(process.argv[2]){const calls=JSON.parse(fs.readFileSync(process.argv[2],'utf8'));for(const call of calls){console.log(JSON.stringify(await request('tools/call',call)))}}
 else {fs.writeFileSync('Artifacts/QA/FleetExit/mcp-tools.json',JSON.stringify(tools,null,2));console.log(JSON.stringify(tools.map(t=>t.name)))}
 }finally{child.kill()}})().catch(e=>{console.error(e.message);process.exitCode=1});
