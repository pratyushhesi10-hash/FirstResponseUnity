// Exercise the same menu and keyboard/pointer events used by an ordinary browser.
const {chromium}=require('playwright'),fs=require('fs');
(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true,args:['--enable-unsafe-swiftshader','--use-angle=swiftshader']});
 const p=await browser.newPage({viewport:{width:1040,height:680}});
 const dir='Builds/QA/';fs.mkdirSync(dir,{recursive:true});
 const wait=t=>p.waitForTimeout(t), snap=async n=>{await wait(450);await p.screenshot({path:dir+n+'.jpg',quality:88});console.log(n,(await p.locator('body').innerText()).slice(0,225))};
 const press=async(k,t=430)=>{await p.keyboard.down(k);await wait(t);await p.keyboard.up(k);await wait(480)};
 const click=async id=>{await p.locator('#'+id).click();await wait(750)};
 let errors=[];
 p.on('console',m=>{const s=m.text();if(/exception|error|abort/i.test(s)||m.type()==='error'){if(errors.length<8)console.log(s.slice(0,350));errors.push(s)}});
 p.on('pageerror',e=>{console.log(e.message);errors.push(e.message)});
 try{
 await p.goto('http://127.0.0.1:8742/');
 await p.locator('#go:enabled').waitFor({timeout:95000});await snap('menu');
 await click('help');await click('back');await click('go');await snap('start');
 await press('a',330);await snap('walk');await press('c');await snap('crouch');
 await p.mouse.move(420,340);await p.mouse.down({button:'right'});await p.mouse.move(580,400,{steps:10});await p.mouse.up({button:'right'});await snap('turn');
 await press('p');await snap('pause');await click('restart');await snap('reset');
 await press('e');await wait(1150);await snap('tray');
 await press('1');await press('e');await snap('wipe');
 await p.keyboard.down('Space');await wait(1200);await press('ArrowRight',1100);await p.keyboard.up('Space');await snap('clean');
 await press('2');await press('e');await press('Space',1200);await snap('lift');await press('Space',1200);await snap('dry');
 await press('3');await press('e');await p.keyboard.down('Space');
 await p.getByText('Release to leave the dressing',{exact:true}).waitFor({timeout:15000});
 await p.keyboard.up('Space');await wait(900);await snap('care');
 if(!await p.isVisible('#screen') || await p.locator('#title').textContent()!=='Complete' || !(await p.textContent('#desc')).endsWith('Completed'))throw Error('care incomplete');
 await p.selectOption('#exercise','handling');await p.selectOption('#mode','timed');await click('go');
 await press('e');await snap('carry');await press('f');await press('e');await snap('placed');
 if(!await p.isVisible('#screen') || await p.locator('#title').textContent()!=='Complete' || !(await p.textContent('#desc')).endsWith('Completed'))throw Error('handling incomplete');
 await click('restart');await press('r');await snap('restart');
 if(!await p.isVisible('#hud')||errors.length)throw Error('restart or console check failed');
 console.log('PASS, console diagnostics:',errors.length)
 }catch(e){console.error(e);await snap('failure');process.exitCode=1}finally{await browser.close()}
})();
