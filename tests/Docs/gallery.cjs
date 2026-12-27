// Inspect the offline screenshot guide in a temporary Chromium profile.
const fs=require('node:fs'), path=require('node:path');
const {pathToFileURL,fileURLToPath}=require('node:url');
const assert=require('node:assert/strict');
const {chromium}=require('playwright-core');
const root=path.resolve(__dirname,'../..');
const folder=path.join(root,'output/preview');
const url=pathToFileURL(path.join(folder,'index.html')).href;
const groups=[['select','invite'],Object.keys(JSON.parse(fs.readFileSync(path.join(root,'data/heroes.json'),'utf8'))),
 ['base','mori','penguin','box'],['map','fire','shop','guard','paryi','sun']];
const all=groups.flat();
const screenshots=process.env.DOC_SCREENSHOTS;
(async()=>{
 const browser=await chromium.launch({executablePath:process.env.CHROME||'/usr/bin/google-chrome',headless:true,
  args:['--disable-gpu','--disable-background-networking','--disable-extensions']});
 try{
  const page=await browser.newPage({locale:'zh-CN',offline:true,viewport:{width:1400,height:960}});
  const errors=[],photos=new Set();
  page.on('pageerror',err=>errors.push(err.message));
  page.on('requestfailed',r=>errors.push(r.url()));
  async function check(id){
   const group=groups.findIndex(set=>set.includes(id));
   await page.waitForFunction(id=>document.querySelector('#scenes button[aria-pressed=true]')?.dataset.id===id,id);
   const state=await page.evaluate(async()=>{
    const image=document.querySelector('#photo');
    await image.decode();
    return {
     selected:[...document.querySelectorAll('#scenes button:not([hidden])')].map(btn=>btn.dataset.id),
     current:document.querySelector('#chapters button[aria-pressed=true]').dataset.id,
     pos:document.querySelector('#pos').textContent,
     title:document.querySelector('#heading').textContent,
     body:document.querySelector('#note').textContent,
     raw:document.querySelector('#raw').href,
     image:image.src, size:[image.naturalWidth,image.naturalHeight],
     links:[...document.links].map(a=>a.href), detail:document.querySelector('#detail').href,
     width:document.documentElement.scrollWidth-window.innerWidth,
     overflow:[...document.querySelectorAll('button,h2,figcaption,p')].some(el=>el.scrollWidth-el.clientWidth>1)
    };
   });
   assert.deepEqual(state.selected,groups[group]);
   assert.equal(state.current,groups[group][0]);
   assert.equal(state.pos,String(all.indexOf(id)+1).padStart(2,'0')+' / '+all.length);
   assert.ok(state.title.length>2 && state.body.length>25,id);
   assert.equal(state.raw,state.image);
   assert.deepEqual(state.size,[1280,720]);
   assert.ok(state.width<=0 && !state.overflow,id+' overflow');
   if(group===1)assert.equal(new URL(state.detail).hash,'#'+id);
   for(const href of state.links){
    const file=fileURLToPath(href);
    assert.ok(file.startsWith(root+path.sep) && fs.statSync(file).isFile(),file);
   }
   photos.add(path.basename(fileURLToPath(state.image)));
  }
  await page.goto(url);
  await check('select');
  for(const id of all.slice(1)){await page.keyboard.press('ArrowRight');await check(id)}
  assert.deepEqual([...photos].sort(),fs.readdirSync(folder).filter(f=>f.endsWith('.png')).sort());
  await page.click('#next');await check('select');
  await page.click('#prev');await check('sun');
  await page.keyboard.press('ArrowLeft');await check('paryi');
  await page.goBack();await check('sun');
  await page.goto(url+'#unknown');await check('select');
  for(const width of [1400,1024,768,390,360]){
   await page.setViewportSize({width,height:width>800?960:818});
   for(const group of groups){
    await page.click('#chapters button[data-id="'+group[0]+'"]');
    await check(group[0]);
    for(const id of group.slice(1)){
     await page.click('#scenes button[data-id="'+id+'"]');
     await check(id);
     if(screenshots && [1400,390].includes(width) && ['Aine','sun'].includes(id))
       await page.screenshot({path:path.join(screenshots,'gallery-'+id+'-'+width+'.png'),fullPage:true});
    }
   }
   await page.goto(url+'#Uru');await check('Uru');
   await page.reload();await check('Uru');
  }
  assert.deepEqual(errors,[]);
  console.log('图集',photos.size,'张原图，4 组，5 档窗口，方向键、按钮、回退和直达链接均通过');
 }finally{await browser.close()}
})().catch(error=>{console.error(error);process.exitCode=1});
