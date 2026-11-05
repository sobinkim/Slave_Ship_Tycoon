const fs = require('fs');
const path = require('path');
const sharp = require('C:/Users/sobin/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const project = path.resolve(__dirname, '../../..');
const svg = fs.readFileSync(path.join(__dirname, 'Upgrade-Chart-Fleet-Backdrop.svg'));
sharp(svg).png().toFile(path.join(project, 'Assets/SB/UI/InGame/Icons/Pixel/Upgrade-Chart-Fleet-Backdrop.png')).then(info => console.log(JSON.stringify({width:info.width,height:info.height}))).catch(error=>{console.error(error);process.exitCode=1});
