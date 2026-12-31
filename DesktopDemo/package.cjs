const fs=require("fs"),z=require("zlib"),path=require("path");
process.chdir(path.resolve(__dirname,'..'));
const web="Builds/Web/";
for(const name of ['Web.framework.js','Web.data','Web.wasm']){
 const f=web+'Build/'+name;
 if(fs.existsSync(f+'.br')){
   fs.writeFileSync(f,z.brotliDecompressSync(fs.readFileSync(f+'.br')));
   fs.renameSync(f+'.br','Builds/'+name+'.br');
 }
 fs.accessSync(f);
}
for(const name of ['station.js','index.html'])fs.copyFileSync('DesktopDemo/'+name,web+name);
fs.copyFileSync('docs/captures/comfort/after/01.jpg',web+'cover.jpg');
const files=['index.html','station.js','cover.jpg','Build/Web.loader.js','Build/Web.framework.js','Build/Web.wasm','Build/Web.data'];
if(fs.existsSync(web+'StreamingAssets'))files.push('StreamingAssets');
fs.rmSync('Builds/FirstResponse-itch.tmp.zip',{force:true});
require('child_process').execFileSync('zip',['-qr','../FirstResponse-itch.tmp.zip',...files],{cwd:web});
fs.renameSync('Builds/FirstResponse-itch.tmp.zip','Builds/FirstResponse-itch.zip');
