const {chromium}=require("playwright-core");
const {pathToFileURL}=require("node:url");
const assert=require("node:assert/strict");
const path=require("node:path");
(async()=>{
const target=process.argv[2]||path.resolve(__dirname,'../../output/茶会爬塔实测.html');
const browser=await chromium.launch({executablePath:process.env.CHROME||'/usr/bin/google-chrome',headless:true,args:['--disable-gpu','--disable-background-networking','--disable-extensions']});
try{
 const page=await browser.newPage({locale:'zh-CN',viewport:{width:1440,height:1000},offline:true});
 const errors=[];
 page.on('pageerror',e=>errors.push(e.message));
 page.on('requestfailed',req=>errors.push(req.url()));
 page.on('console',e=>{if(e.type()==='error')errors.push(e.text())});
 async function capture(item,name){
   if(process.env.DOC_SCREENSHOTS)await item.screenshot({path:path.join(process.env.DOC_SCREENSHOTS,name+'.png')});
 }
 await page.goto(pathToFileURL(target).href);
 await capture(page,'table');
 assert.deepEqual(errors,[]);
 assert.equal(await page.locator('#scores tr').count(),21);
 let checks=await page.evaluate(()=>{
   if(pct(75,240)!=='31.3%'||pct(1,0)!=='—')throw Error('percent rounding');
   let wins=0,battles=0,compares=0,groups=0,examples=0,choices=0,journeys=0,opponents=0;
   for(const id of Object.keys(G)){
     switchGroup(id);groups++;
     if($('scores').children.length!==21)throw Error('missing rows');
     for(let i=0;i<21;i++){
       $('route').value=i;$('route').onchange();
       const title=hero(i).name;
       if(!$('heroBox').textContent.includes(title))throw Error(title);
       for(const [key,name] of Object.entries(D.third)){
         const eligible=G[id].records[i].flatMap((row,j)=>row[18].some(f=>f[0]===3&&f[5]===key)?[j]:[]);
         $('outcome').value='boss-'+key;$('outcome').onchange();
         const listed=[...$('seed').options].map(o=>Number(o.value)).filter(n=>n>=0);
         if(listed.join()!==eligible.join())throw Error('third act boss filter '+key);
         if(eligible.length&&!$('fights').textContent.includes(name))throw Error('third act boss name '+name);
         opponents+=listed.length;
       }
       const losses=G[id].stats[i].losses;
       for(let stage=0;stage<losses.length;stage++){
         if(losses[stage]!==G[id].records[i].filter(r=>r[26]===stage).length)throw Error('wrong losses');
         if(!losses[stage]||stage<2)continue;
         const btn=$('stops').querySelector('[data-stop="'+stage+'"]');
         btn.click();
         if($('seed').options.length!==losses[stage] || G[id].records[i][seed][26]!==stage)throw Error('wrong defeat filter');
       }
       $('outcome').value='any';$('outcome').onchange();
       const old=D.previous[R[i].key];
       const links=$('heroBox').querySelectorAll('.changes button[data-card]');
       if(!old.START || links.length+1!==Object.keys(old).length)throw Error('missing changes');
       for(const link of links){
         const ident=link.dataset.card;
         const [text,up]=id==='before'?old[ident]:deckNames(ident).slice(2,4);
         const other=id==='before'?deckNames(ident).slice(2,4):old[ident];
         link.click();
         if($('card-base').textContent!==text || $('card-up').textContent!==up)throw Error('wrong card text');
         if($('card-alt').hidden || other.some(v=>!$('card-alt').textContent.includes(v)))throw Error('wrong alternate text');
         $('card-info').close();
       }
       const sample=G[id].examples[i];
       if(sample!=null){
         $('example').click();
         if(seed!==sample||!G[id].records[i][seed][23])throw Error('missing example');
         if(!$('offers')||$('offers').tBodies[0].rows.length!==5)throw Error('missing choices');
         const btn=$('offers').querySelector('[data-card]');
         btn.click();
         if($('card-name').textContent!==btn.textContent||!$('card-info').open)throw Error('card dialog');
         $('card-info').close();
         examples++;
       }
       for(const run of G[id].records[i]){
         if(Boolean(run[27])!==Boolean(run[9]))throw Error('fourth act path');
         if(run[27]){
           const view=document.createElement('div');
           view.innerHTML=journey(run);
           const stations=view.querySelectorAll('li');
           if(stations.length!==4||!stations[1].textContent.includes(run[27][3]+' → '+run[27][4]))throw Error('shop balance');
           if(!stations[2].textContent.includes(run[9]+' → '+run[10]))throw Error('gate HP');
           if(Boolean(run[11])===stations[3].classList.contains('unseen'))throw Error('final boss');
           if(run[11]&&!stations[2].textContent.includes('领奖后 '+run[11]+' 生命'))throw Error('reward HP');
           journeys++;
         }
         const facts=run[25];
         if(facts.length>5)throw Error('unexpected rewards count');
         for(const [floor,ids,pick] of facts){
           if(floor<1||!ids.every(k=>deckNames(k))||(pick&&!ids.includes(pick)))throw Error('invalid offer');
           choices++;
         }
       }
       for(const result of ['any','w','l','g','3','2','1','n','b']){
          $('outcome').value=result;$('outcome').onchange();
          if(seed<0)continue;
          const record=$('record').textContent;
          if(result==='w'){if(!record.includes('玩家入场生命'))throw Error('no final for '+i);wins++;}
          if(result==='l'||result==='b'){if(!$('actions'))throw Error('missing turns');battles++;}
          if(result==='any'&&$('compare')){const original=seed;$('compare').click();$('compare').click();if(original!==seed||id!==group)throw Error('unpaired');compares++;}
       }
     }
   }
   return {wins,battles,compares,groups,examples,choices,journeys,opponents};
 });
 await page.locator('button[data-group=after]').click();
 await page.selectOption('#filter','Uru');
 assert.equal(await page.locator('#scores tr').count(),3);
 await page.selectOption('#sort','win');
 await page.locator('#scores button').first().click();
 await capture(page.locator('#focus'),'detail');
 const [idx,code]=await page.evaluate(()=>{
   const i=G.after.examples.findLastIndex(x=>x!=null);
   return [i,G.after.seeds[G.after.examples[i]]];
 });
 await page.goto(pathToFileURL(target).href+'#after/'+idx+'/'+code);
 await page.waitForFunction(([i,k])=>route===i&&group==="after"&&G.after.seeds[seed]===k,[idx,code]);
 assert.equal(await page.locator('#offers tbody tr').count(),5);
 await page.locator('#offers button.chosen').first().click();
 await page.locator('dialog[open]').waitFor({state:'visible'});
 await page.keyboard.press('Escape');
 await page.locator('dialog').waitFor({state:'hidden'});
 for(const width of [360,390,768,1024,1400]){
   await page.setViewportSize({width,height:844});
   await page.evaluate(()=>scrollTo(0,0));
   if(width===390)await capture(page,'mobile');
   const overflow=await page.evaluate(()=>document.documentElement.scrollWidth-innerWidth);
   assert.equal(overflow,0,'overflow at '+width);
   assert.equal(await page.locator('#journey li').count(),4);
   if(width===390||width===1400)await capture(page.locator('#journey'),'act4-'+width);
 }
 await page.locator('#sample').scrollIntoViewIfNeeded();
 await page.evaluate(()=>$('sample').scrollIntoView());
 await capture(page,'rewards');
 const available=await page.evaluate(()=>{
   if(!D.paper)return 0;
   switchGroup('after');
   let total=0;
   for(let i=0;i<R.length;i++){
     $('route').value=i;$('route').onchange();
     $('outcome').value='paper';$('outcome').onchange();
     const options=[...$('seed').options].filter(o=>o.value!=='-1');
     total+=options.length;
     for(const o of options){
       const idx=Number(o.value);
       const trials=D.paper.runs[i+'/'+G.after.seeds[idx]];
       const actual=G.after.records[i][idx];
       if(trials?.length!==3 || trials[0][0]!==actual[6] || trials[0][1]!==actual[12])throw Error('wrong paired target');
       if(trials[1][3]!==0 || trials[2][3]!==trials[2][4])throw Error('target chosen against policy');
     }
     if(options.length){
       if(!$('paper')?.open)throw Error('missing comparison');
       const trials=D.paper.runs[i+'/'+G.after.seeds[seed]];
       for(let m=0;m<3;m++){
         $('paper').querySelector('button[data-policy="'+m+'"]').click();
         if($('trace').querySelectorAll('tbody tr').length!==trials[m][5].length)throw Error('unexpected turn count');
       }
     }
   }
   if(total!==Object.keys(D.paper.runs).length)throw Error('missing cases');
   return total;
 });
 if(available){
   const caseid=await page.evaluate(()=>Object.keys(D.paper.runs).find(k=>{
     const group=D.paper.runs[k];
     return group[0][5].some(t=>t[7].some(d=>d[2]&&D.paper.events[d[0]]==='mkk'&&d[3]===0));
   }));
   assert.ok(caseid,'no automatic MKK action observed');
   await page.goto(pathToFileURL(target).href+'#after/'+caseid);
   await page.waitForFunction(k=>group==='after'&&route+'/'+G.after.seeds[seed]===k,caseid);
   await page.selectOption('#outcome','paper');
   assert.ok(await page.locator('#trace .end').count()>0);
   for(const width of [360,390,768,1024,1400]){
     await page.setViewportSize({width,height:844});
     await page.locator('#paper').scrollIntoViewIfNeeded();
     assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth-innerWidth),0);
     if(width===390||width===1400)await capture(page.locator('#paper'),'sketch-'+width);
   }
   await page.locator('button[data-policy="1"]').click();
   assert.equal(await page.locator('button[data-policy="1"]').getAttribute('aria-pressed'),'true');
   await page.locator('button[data-policy="2"]').click();
   await page.locator('#trace button[data-card]').first().click();
   await page.locator('dialog[open]').waitFor();
   await page.keyboard.press('Escape');
   await page.locator('#compare').click();
   assert.equal(await page.locator('#paper').count(),0);
 }
 checks.paired=available;
 assert.deepEqual(errors,[]);
 console.log(checks,errors);
}finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
