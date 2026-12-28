// Print the design booklet offline. Node 22.12+, marked and playwright-core.
// CHROME can point to a locally installed Chromium executable.
import fs from 'node:fs';
import path from 'node:path';
import {spawnSync} from 'node:child_process';
import {createRequire} from 'node:module';
import {fileURLToPath,pathToFileURL} from 'node:url';
const require = createRequire(import.meta.url);
const {marked} = require('marked');
const {chromium} = require('playwright-core');
const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..');
const read = name => fs.readFileSync(path.join(root,name),'utf8');
const pages = read('小菜茶会.md').split('<!-- page -->').map(s=>s.trim());
if(pages.length!==12) throw new Error('expected 12 pages');
const heroes=Object.entries(JSON.parse(read('data/heroes.json')));
const roster=heroes.map(([key,[name,hp,color,starter,text]],i)=>{
  const md=pages[2+i];
  for(const expected of [name,String(hp),color,starter,text])
    if(!md.includes(expected))throw new Error(key+' data out of sync. '+expected);
  const cards=read('data/'+key+'.txt').trim().split('\n').map(r=>r.split('|'));
  const rewards=key==='Rin'?85:80;
  if(cards.filter(([id])=>'CUR'.includes(id.slice(0,1))).length!==rewards)throw Error('pool size for '+key);
  const tokens=cards.filter(([id])=>id.startsWith('T')).length;
  if(cards.length-tokens!==rewards+4+2+5)throw Error('wrong card count for '+key);
  const samples=['C13 C01 C01 C13 C04 C12 C16','C06 C02 C02 C02 C02 C13 C06','C08 C15 C12 C06 C07 C07 C03']
    .map((line,n)=>{const card=cards.find(row=>row[0]===line.split(' ')[i]);return [n+1,card[1],card[2],card[3]]});
  return {key,name,color:'#'+color,tokens,samples};
});
if(roster.reduce((n,r)=>n+r.tokens,0)!==6)throw Error('wrong number of generated cards');
const png = name=>'../../assets/'+name+'.png';
// Use source atlas regions without baking derivatives into the repository.
function sprite(name,cell,cols,rows=cols){
  let x=cell%cols,y=Math.floor(cell/cols);
  let box=[x/cols,y/rows,1/cols,1/rows];
  if(rows===4)box=[9+x*627,[4,317,631,945][y],608,304].map(n=>n/1254);
  const [u,v,w,h]=box;
  const size=(100/w)+'% '+(100/h)+'%';
  const pos=(100*u/(1-w))+'% '+(100*v/(1-h))+'%';
  return '<i class="art" style="background-image:url('+png(name)+');background-position:'+pos+';background-size:'+size+'"></i>';
}
// Character portraits share the game HUD's face framing. CSS crops the
// originals for print without writing a second set of images.
const frames={
  Nano:[.480,.016,.182],Komori:[.463,.025,.197,1488],Rin:[.503,.062,.188],
  Aine:[.491,.030,.184,1586,992],Oto:[.529,.052,.179],Uru:[.486,.010,.185,1502],
  Shiori:[.486,.065,.183],'Komori.mori':[.472,.025,.197,1488],
  'Komori.penguin':[.491,.049,.225],'Oto.mask':[.529,.024,.209]
};
function guest(i,suffix=''){
  const key=roster[i].key+suffix;
  const [center,top,size,h=1536,w=1024]=frames[key],side=size*h;
  const x=100*(center*w-side/2)/(w-side),y=100*top*h/((w===992?1586:1536)-side);
  return '<i class="art face" style="background-image:url('+png('portraits/'+key)+');background-position:'+x+'% '+y+'%;background-size:'+100*w/side+'% auto"></i>';
}
const opponent=i=>sprite('tea-finale-crown',i,2);
const anchor=(n,body)=>'<a href="#p'+n+'">'+body+'</a>';
const names=['入席','选角色','茶会事件','第四幕','帕里'];
const tabs=active=>[1,2,10,11,12].map((p,i)=>anchor(p,active===p?'<b>'+names[i]+'</b>':names[i])).join('');
const dots=active=>roster.map(({color,name},i)=>anchor(i+3,'<span style="color:'+color+'">◆ </span>'+(active===i+3?'<b>'+name+'</b>':name))).join('');
const centerDigits=n=>String(n).padStart(2,'0');
const cover=pages[0].split('\n').filter(Boolean).map(s=>s.replace(/^(#|>) /,''));
const title=cover[0].replace(/ (v[.\d]+)$/,' <small>$1</small>');
const coverPage='<section id="p1" class="cover"><div class="border"></div>'+
  '<div class="topline"><i>✦</i> '+cover[2]+' <i>✦</i></div><h1>'+title+'</h1><div class="subtitle">─　'+cover[1]+'　─</div>'+
  '<div class="bottom"><p>'+cover[4]+'</p><div class="icons">'+
  roster.map(({color,name},i)=>anchor(i+3,'<span style="--light:'+color+'">'+guest(i)+'</span>'+name)).join('')+
  '</div><div class="links">'+tabs(1)+'</div><div class="meta"><span>'+cover[3]+'</span><span>'+cover[5]+'</span></div></div></section>';
function belt(n,i){
  if(i>=0&&i<7)return '<aside class="samples">'+roster[i].samples.map(([s,title,cost,type])=>'<div>'+sprite('route'+s,i,2,4)+'<label>'+title+'<small>'+cost+' 费　'+type+'</small></label></div>').join('')+'</aside>';
  if(n===10)return '<aside class="eventart">'+roster.map((_,j)=>'<div>'+sprite('visits',j,2,4)+'</div>').join('')+'</aside>';
  if(n===11)return '<aside class="climb">'+['休息处','商店','双精英','帕里'].map((s,j)=>'<div><b>'+centerDigits(j+1)+'</b>　'+s+'</div>').join('<span>⟶</span>')+'</aside>';
  return '';
}
function normal(content,k){
  const n=k+2, i=n-3, hero=roster[i];
  const [heading,...rest]=content.split('\n');
  let body=rest.join('\n').trim();
  const lead=hero?body.split('\n')[0]:'';
  if(lead)body=body.slice(lead.length).trim();
  const title=heading.replace(/^## /,'').replace(/^\d+　/,'');
  const idx=hero?'角色　'+centerDigits(i+1)+' ／ 07':({2:'入门',10:'奇遇',11:'路线',12:'终战'}[n]);
  const forms=hero?.key==='Komori'?guest(i,'.mori')+guest(i,'.penguin'):hero?.key==='Oto'?guest(i,'.mask'):'';
  const art=hero?guest(i)+forms:n===11?opponent(2)+opponent(3):n===12?opponent(0)+opponent(1):'';
  const sub=lead || ({2:'七份邀请　·　任选一位出发',10:'一杯热茶换来的意外',11:'一条短路，四个房间',12:'第一阶段 · 帕里　 /　 第二阶段 · 太阳神帕里'})[n];
  const color=hero?.color||({2:'#42B898',10:'#D68A28',11:'#6385b0',12:'#cf7345'})[n];
  let rendered=marked.parse(body).replace(/<a href="(?!https?:)[^"]+">([^<]+)<\/a>/g,'<span class="doc">$1</span>');
  if(n===2)roster.forEach(({name},j)=>{rendered=rendered.replace('<td>'+name+'</td>','<td>'+anchor(j+3,guest(j)+'<b>'+name+'</b>')+'</td>')});
  return '<section class="inner '+(hero?'hero':'chapter')+'" id="p'+n+'" style="--accent:'+color+'">'+
    '<header><div>'+anchor(1,'✦　P塔高手　')+'<span>／　'+cover[1]+'</span></div><nav>'+tabs(n)+'</nav></header>'+
    '<div class="heading"><div><div class="kind">'+idx+'</div><h2>'+title+'</h2><p>'+sub+'</p></div><div class="guest">'+art+'</div></div>'+
    '<div class="fit"><main>'+rendered+'</main></div>'+belt(n,i)+
    '<footer><div>'+dots(n)+'</div><span>'+centerDigits(n)+'　/　12</span></footer></section>';
}
const output=path.join(root,'output/pdf/P塔高手.pdf');
const staging=path.join(root,'tmp/pdfs/plan.html');
fs.mkdirSync(path.dirname(staging),{recursive:true});
fs.mkdirSync(path.dirname(output),{recursive:true});
fs.writeFileSync(staging,'<!doctype html><html lang="zh-CN"><meta charset="utf-8"><title>'+cover[0]+' · '+cover[1]+'</title><style>'+read('scripts/plan.css')+'</style><body>'+coverPage+pages.slice(1).map(normal).join('')+'</body></html>');
const browser=await chromium.launch({headless:true,executablePath:process.env.CHROME||'/usr/bin/google-chrome',args:['--disable-gpu','--disable-background-networking','--disable-extensions']});
try{
  const page=await browser.newPage({locale:'zh-CN',offline:true,viewport:{width:800,height:1130}});
  const errors=[];
  page.on('pageerror',error=>errors.push(error.message));
  page.on('requestfailed',r=>errors.push(r.url()));
  await page.emulateMedia({media:'print'});
  await page.goto(pathToFileURL(staging).href);
  const summary=await page.evaluate(async()=>{
    await document.fonts.ready;
    return Array.from(document.querySelectorAll('.inner')).map(s=>{
      const container=s.querySelector('.fit'),main=s.querySelector('main');
      // Fit the text within its column, preserving a minimum 10 pt print size.
      for(let size=17.6;size>=13.25;size-=.1){
        main.style.fontSize=size.toFixed(1)+'px';
        if(main.getBoundingClientRect().height<=container.clientHeight-1)break;
      }
      const room=container.clientHeight-main.getBoundingClientRect().height;
      const over=[...s.querySelectorAll('td,th,h2,main,.heading,footer,nav')].filter(t=>t.scrollWidth>t.clientWidth+1);
      return {page:s.id,px:main.style.fontSize,room:Math.round(room),over:over.map(t=>t.tagName)};
    });
  });
  console.table(summary);
  if(errors.length||summary.some(v=>v.room<0||v.over.length))throw Error('booklet validation failed '+errors.join(','));
  await page.pdf({path:output,printBackground:true,preferCSSPageSize:true,outline:true,tagged:true});
}finally{
  await browser.close();
}
if(!process.env.KEEP_PLAN_HTML)fs.rmSync(staging,{force:true});
// Keep fonts and chapter links. A lossless Chrome print embeds the texture
// atlases once per crop, so make a smaller distribution copy if gs is present.
const compact = path.join(root,'tmp/pdfs/booklet.pdf');
const gs = spawnSync('gs',['-dSAFER','-q','-dNOPAUSE','-dBATCH','-sDEVICE=pdfwrite',
  '-dCompatibilityLevel=1.7','-dPDFSETTINGS=/printer','-dDetectDuplicateImages=true',
  '-dPreserveAnnots=true','-dDownsampleColorImages=true','-dColorImageResolution=210',
  '-dGrayImageResolution=210','-sOutputFile='+compact,output],{stdio:'inherit'});
if(gs.status===0 && fs.statSync(compact).size<fs.statSync(output).size){
  fs.renameSync(compact,output);
} else if(gs.error?.code!=='ENOENT' && gs.status!==0){
  throw new Error('PDF optimization failed');
}
