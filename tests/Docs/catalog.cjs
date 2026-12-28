// Offline Chromium smoke test. Does not use Steam or the user's browser profile.
const fs=require('node:fs'),path=require('node:path');
const {pathToFileURL}=require('node:url');
const assert=require('node:assert/strict');
const {chromium}=require('playwright-core');
const root=path.resolve(__dirname,'../..');
function file(name){return fs.readFileSync(path.join(root,name),'utf8')}
const heroes=JSON.parse(file('data/heroes.json'));
const cards=Object.fromEntries(Object.keys(heroes).map(key=>[key,file('data/'+key+'.txt').trim().split('\n').map(line=>line.split('|'))]));
const summary=file('卡牌附录.md');
let n=0,illustrated=0,examples=0,filters=0;
(async()=>{
const browser=await chromium.launch({executablePath:process.env.CHROME||'/usr/bin/google-chrome',headless:true,
  args:['--disable-gpu','--disable-background-networking','--disable-extensions']});
try{
 const page=await browser.newPage({locale:'zh-CN',offline:true,viewport:{width:1280,height:900}});
 const errors=[];
 page.on('pageerror',e=>errors.push(e.message));
 page.on('requestfailed',r=>errors.push(r.url()));
 for(const single of [false,true]){
  const filename=(single?'椎名菜羽卡池':'小菜茶会图鉴')+'.html';
  await page.goto(pathToFileURL(path.join(root,filename)).href);
  for(const [code,[name,hp,color,relic,desc]] of Object.entries(heroes)){
   if(single && code!=='Nano')continue;
   if(!single){
     await page.selectOption('#hero',code);
     await page.waitForFunction(name=>document.title.includes(name),name);
     assert.equal(await page.locator('#description').textContent(),desc);
     if(await page.locator('#gallery').isHidden())await page.click('#show-art');
     await page.waitForFunction(()=>[...document.querySelectorAll('.picture')].every(e=>e.style.backgroundImage));
     const count=await page.locator('.picture').count();
     assert.equal(count,code==='Oto'?9:8);
     illustrated+=count;
   }
   const pool=cards[code];
   const md=file(name+'卡池.md');
   const chapter=summary.split('## '+name+'\n')[1].split('## ')[0];
   assert(md.includes(relic) && md.includes(desc) && md.includes(color) && md.includes(hp+' 生命'));
   assert(file('小菜茶会.md').includes(desc));
   const inspect=await page.locator('tbody tr').evaluateAll(rows=>rows.map(row=>[row.dataset.id,row.dataset.cost,
     row.dataset.type,row.querySelector('.text').textContent,row.querySelector('.upgrade').textContent]));
   assert.equal(inspect.length,pool.length);
   let seen=0;
   for(const [id,title,cost,type,tags,text,up] of pool){
     const match=inspect.find(row=>row[0]===id);
     assert.deepEqual(match,[id,cost,type,text,up]);
     const token='| '+[id,title,cost,type].join(' | ')+' |';
     const ext='| '+text+' | '+up+' |';
     const line=md.split('\n').find(row=>row.startsWith(token));
     assert(line?.includes(ext),code+id);
     if(chapter.includes(line))seen++;
     if(!single)n++;
   }
   if(!single){assert.equal(seen,14);examples+=seen}
   const options=await page.locator('#school option').evaluateAll(arr=>arr.slice(1).map(o=>o.value));
   for(const style of options){
     await page.selectOption('#school',style);
     const expected=pool.filter(row=>{
       const tags=row[4].replace('卖血连击','酿酒连击').split('/');
       if(style==='跨流派联动'||style==='多')return tags.length>=2;
       if(style==='三流派联动')return tags.length===3;
       return style.split('＋').every(tag=>tags.includes(tag));
     });
     assert.equal(await page.locator('tbody tr:not([hidden])').count(),expected.length,style);
     filters++;
   }
   await page.selectOption('#school','');
   await page.selectOption('#pool','常规');
   assert.equal(await page.locator('tbody tr:not([hidden])').count(),code==='Rin'?85:80);
   await page.fill('#q',pool.find(c=>c[0]==='C03')[1]+' C03');
   assert.equal(await page.locator('tbody tr:not([hidden])').count(),1);
   await page.fill('#q','notfound000000');
   assert(await page.locator('#empty').isVisible());
   await page.click('#clear');
   await page.waitForFunction(len=>document.querySelectorAll('tbody tr:not([hidden])').length===len,pool.length);
   await page.click('#toggle');
   for(const width of [360,390,768,1024,1400]){
     await page.setViewportSize({width,height:920});
     const overflow=await page.evaluate(()=>document.documentElement.scrollWidth-window.innerWidth);
     assert(overflow<=1,filename+' '+name+' '+width+' exceeds viewport by '+overflow);
     if(process.env.DOC_SCREENSHOTS && code==='Oto' && [390,1400].includes(width)){
       await page.evaluate(()=>scrollTo(0,0));
       await page.screenshot({path:path.join(process.env.DOC_SCREENSHOTS,'catalog-'+width+'.png')});
     }
   }
  }
 }
 const index=pathToFileURL(path.join(root,'小菜茶会图鉴.html')).href;
 await page.goto(index+'#Colorless');
 await page.waitForFunction(()=>document.title.includes('茶会无色牌'));
 assert.equal(await page.locator('#hero').inputValue(),'Colorless');
 assert.equal(await page.locator('tbody tr').count(),7);
 await page.click('#toggle');
 for(const name of ['每月二十七日','鈴的毛毯','七色气泡水'])assert((await page.locator('#rules').textContent()).includes(name));
 await page.click('#show-art');
 await page.waitForFunction(()=>[...document.querySelectorAll('.picture')].every(e=>e.style.backgroundImage));
 assert.equal(await page.locator('.picture').count(),7);
 const visible=()=>page.locator('tbody tr:not([hidden])').count();
 for(const [id,choice,expected] of [['pool','事件',2],['pool','无色',5],['rarity','罕见',4],['type','攻击',1],['school','抽牌',4],['school','回血',1],['cost','0',3]]){
   await page.selectOption('#'+id,choice);
   assert.equal(await visible(),expected,choice);
   await page.selectOption('#'+id,'');
 }
 const neutral=await page.locator('tbody tr').evaluateAll(rows=>rows.map(r=>[
   r.querySelector('th').lastChild.textContent,r.querySelector('.upgrade').textContent,r.querySelector('.text').textContent]));
 assert.deepEqual(neutral.map(r=>r[1]),['伤害 7 → 10。','抽牌 1 → 2。','抽牌 1 → 2。','格挡 10 → 14。','格挡 6 → 9。','格挡 5 → 8。','格挡 8 → 11。']);
 assert.equal(neutral.filter(r=>r[2].endsWith('消耗。')).length,5);
 for(const [name] of neutral){
   assert(summary.includes('| '+name+' |'));
   await page.fill('#q',name);
   assert.equal(await visible(),1);
 }
 await page.fill('#q','');
 for(const width of [360,390,768,1024,1400]){
   await page.setViewportSize({width,height:980});
   await page.evaluate(()=>scrollTo(0,0));
   assert((await page.evaluate(()=>document.documentElement.scrollWidth-innerWidth))<=1,'colorless overflow '+width);
   if(process.env.DOC_SCREENSHOTS&&[390,1400].includes(width)){
      await page.screenshot({path:path.join(process.env.DOC_SCREENSHOTS,'neutral-'+width+'.png')});
   }
 }
 await page.selectOption('#hero','Nano');
 await page.waitForFunction(()=>document.title.includes('椎名菜羽'));
 assert.equal(await visible(),cards.Nano.length);
 assert.equal(await page.locator('#school').getAttribute('aria-label'),'流派');
 assert.equal(await page.locator('thead th:nth-child(6)').textContent(),'流派');
 assert.equal(await page.locator('.picture').count(),8);
 assert.deepEqual(errors,[]);
 assert.deepEqual([n,illustrated,examples],[648,57,98]);
 console.log({n,illustrated,examples,filters,neutral:neutral.length,errors});
}finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
