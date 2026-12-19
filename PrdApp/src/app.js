/* ---------- Firebase ---------- */
import { initializeApp } from 'firebase/app';
import { connectAuthEmulator, getAuth, onAuthStateChanged, signInWithEmailAndPassword, createUserWithEmailAndPassword, signOut, sendPasswordResetEmail, updateProfile } from 'firebase/auth';
import { connectFirestoreEmulator, initializeFirestore, persistentLocalCache, persistentMultipleTabManager, collection as fcol, doc as fdoc, getDoc, setDoc, updateDoc, deleteDoc, addDoc, query as fquery, where as fwhere, orderBy as forder, limit as flimit, onSnapshot as fsnap, getDocs } from 'firebase/firestore';
import { marked } from 'marked';
import DOMPurify from 'dompurify';
import { firebaseConfig } from './firebase-config.js';
window.marked=marked;window.DOMPurify=DOMPurify;

/* Small adapter so the editor code talks to Firestore with the same calls it used before. */
const wrapDoc=s=>({id:s.id,exists:s.exists(),data:()=>s.data(),metadata:s.metadata});
const wrapQuery=q=>({docs:q.docs.map(wrapDoc),size:q.size,empty:q.empty,metadata:q.metadata,docChanges:()=>q.docChanges().map(c=>({type:c.type,doc:wrapDoc(c.doc)}))});
function makeDb(fs){
  const docRef=path=>{const r=fdoc(fs,path);return{id:r.id,path,
    get:async()=>wrapDoc(await getDoc(r)),set:d=>setDoc(r,d),update:d=>updateDoc(r,d),delete:()=>deleteDoc(r),
    onSnapshot:(n,e)=>fsnap(r,{includeMetadataChanges:true},s=>n(wrapDoc(s)),e)}};
  const q=(path,parts)=>({
    where:(f,o,v)=>q(path,[...parts,fwhere(f,o,v)]),orderBy:(f,d)=>q(path,[...parts,forder(f,d)]),limit:n=>q(path,[...parts,flimit(n)]),
    get:async()=>wrapQuery(await getDocs(fquery(fcol(fs,path),...parts))),
    onSnapshot:(n,e)=>fsnap(fquery(fcol(fs,path),...parts),{includeMetadataChanges:true},s=>n(wrapQuery(s)),e),
    doc:id=>docRef(path+'/'+(id||fdoc(fcol(fs,path)).id)),
    add:async d=>{const r=await addDoc(fcol(fs,path),d);return docRef(path+'/'+r.id)}});
  return{doc:docRef,collection:p=>q(p,[])};
}

const $=id=>document.getElementById(id);
const esc=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const STAT={draft:'טיוטה',review:'בבדיקה',approved:'מאושר'};
const S={view:null,gv:null,vc:[],vq:'',vdraft:{},sec:new Map(),comments:[],locks:new Map(),me:null,canWrite:true,cur:null,ed:null,loaded:false,names:{},q:''};
let db=null,user=null,meta={title:'Territory PRD'};
const ls={get(k,d){try{return JSON.parse(localStorage.getItem(k))??d}catch{return d}},set(k,v){try{localStorage.setItem(k,JSON.stringify(v))}catch{}}};
let seen=ls.get('prd-seen',{});

/* ---------- markdown into a shadow root ---------- */
const DOCCSS=`:host{display:block;color:inherit;font:16px/1.6 Rubik,system-ui,sans-serif}
.md{direction:ltr;text-align:left}
h1,h2,h3,h4{line-height:1.2;margin:1.4em 0 .5em}h3{font-size:22px}h4{font-size:18px}
p,li,td,th,h1,h2,h3,h4,blockquote{unicode-bidi:plaintext;text-align:start}
p,li{max-width:72ch}
table{border-collapse:collapse;margin:12px 0;font-size:14px;display:block;overflow-x:auto;max-width:100%}
th,td{border:1px solid ${'#8884'};padding:6px 10px;vertical-align:top}th{background:#8881}
code{background:#8882;padding:1px 5px;border-radius:4px;font-size:.9em;overflow-wrap:anywhere}
pre{background:#8881;padding:12px;border-radius:8px;overflow-x:auto}pre code{background:none}
blockquote{border-inline-start:3px solid #e2452a;margin:0;padding:0 14px;color:inherit;opacity:.85}
a{color:#e2452a}`;
function md(body){
  const raw=window.marked?marked.parse(body||'',{gfm:true}):null;
  if(raw!=null&&window.DOMPurify)return DOMPurify.sanitize(raw,{FORBID_TAGS:['style','form','input','button','select','textarea'],FORBID_ATTR:['style','color','bgcolor']});
  return null;
}
function paint(host,body){
  if(!host)return;
  const sr=host.shadowRoot||host.attachShadow({mode:'open'});
  const html=md(body);
  sr.innerHTML=`<style>${DOCCSS}</style><div class="md"></div>`;
  const d=sr.querySelector('.md');
  if(html!=null)d.innerHTML=html;else{d.style.whiteSpace='pre-wrap';d.textContent=body||''}
}

/* ---------- helpers ---------- */
function toast(t){const e=$('toast');e.textContent=t;e.classList.add('on');clearTimeout(toast.t);toast.t=setTimeout(()=>e.classList.remove('on'),2200)}
const fmt=iso=>{if(!iso)return'';const d=new Date(iso);return d.toLocaleString('he-IL',{day:'numeric',month:'short',hour:'2-digit',minute:'2-digit'})};
const nm=id=>!id?'הייבוא המקורי':id===S.me?'אני':(S.names[id]||'משתמש/ת');
function resolveNames(){}

function sorted(){return [...S.sec.entries()].map(([id,d])=>({id,...d})).sort((a,b)=>(a.order??0)-(b.order??0))}
function groups(){const g=new Map();for(const s of sorted()){if(!g.has(s.part))g.set(s.part,[]);g.get(s.part).push(s)}return g}
function lockOf(id){const l=S.locks.get(id);return l&&l.by&&l.by!==S.me&&l.until>Date.now()?l:null}
function modal(html){$('box').innerHTML=html;$('modal').hidden=false;const f=$('box').querySelector('button,input,textarea');f&&f.focus()}
function closeModal(){$('modal').hidden=true;$('box').innerHTML=''}
$('modal').addEventListener('click',e=>{if(e.target.id==='modal')closeModal()});
addEventListener('keydown',e=>{if(e.key==='Escape'&&!$('modal').hidden)closeModal()});
function ask(text,yes,fn){modal(`<h2>${esc(text)}</h2><div class="bar"><button class="pri" id="m-yes">${esc(yes)}</button><button id="m-no">ביטול</button></div>`);$('m-yes').onclick=()=>{closeModal();fn()};$('m-no').onclick=closeModal}
async function copy(t){try{await navigator.clipboard.writeText(t);toast('הועתק')}catch{modal(`<h2>העתקה</h2><p>סמנו והעתיקו:</p><textarea style="width:100%;min-height:50vh" readonly>${esc(t)}</textarea><div class="bar"><button id="m-no">סגירה</button></div>`);$('m-no').onclick=closeModal}}

/* ---------- sidebar ---------- */
function matches(s){if(!S.q)return true;const q=S.q.toLowerCase();return (s.title||'').toLowerCase().includes(q)||(s.body||'').toLowerCase().includes(q)}
function renderList(){
  let h='';
  for(const [part,items] of groups()){
    const vis=items.filter(matches);if(!vis.length)continue;
    h+=`<h3>${esc(part)}</h3>`;
    for(const s of vis){
      const nw=s.updatedBy&&s.updatedBy!==S.me&&(seen[s.id]??0)<(s.rev||0);
      h+=`<button class="it" data-id="${esc(s.id)}" aria-current="${s.id===S.cur}"><span class="dot ${esc(s.status)}" title="${esc(STAT[s.status]||'')}"></span><span class="t">${esc(s.title)}</span>${lockOf(s.id)?'<span class="lk">✎ בעריכה</span>':''}${nw?'<span class="new">עודכן</span>':''}</button>`;
    }
  }
  if(!h)h=S.loaded?`<p class="empty">${S.q?'לא נמצאו תוצאות':'אין עדיין מקטעים'}</p>`:'';
  $('list').innerHTML=h;
}
$('list').addEventListener('click',e=>{const b=e.target.closest('.it');if(b)go(b.dataset.id)});
$('q').addEventListener('input',e=>{S.q=e.target.value.trim();renderList()});
$('menu').onclick=()=>document.body.classList.toggle('side');

function go(id){
  if(S.ed&&S.ed.dirty){ask('יש שינויים שלא נשמרו. לצאת בלי לשמור?','לצאת',()=>{endEdit();go(id)});return}
  if(S.ed)endEdit();
  S.view=null;
  S.cur=id;if(location.hash!=='#'+id)history.replaceState(null,'','#'+id);
  document.body.classList.remove('side');renderList();renderView();$('main').scrollTop=0;
}
addEventListener('hashchange',()=>{const id=location.hash.slice(1);if(id&&id!==S.cur&&S.sec.has(id))go(id)});

/* ---------- view ---------- */
let lastPainted=null;
function renderView(soft){
  if(S.ed)return;
  if(S.view==='vals'){renderVals();return}
  const m=$('main');const s=S.sec.get(S.cur);
  if(!s){lastPainted=null;
    if(S.loaded&&!S.sec.size){m.innerHTML='<div class="empty"><p>המסמך עדיין ריק.</p><p><button class="pri" id="firstimp">ייבוא ה-PRD הקיים</button></p><p class="meta">באפליקציה הקודמת לחצו "העתקת כל המסמך", ואז הדביקו כאן.</p></div>';$('firstimp').onclick=()=>openImport();return}
    m.innerHTML=`<div class="empty">${S.loaded?'בחרו מקטע מהרשימה':'טוען את המסמך…'}</div>`;return}
  if(soft&&lastPainted===s&&$('docwrap')){$('vmeta').textContent=metaLine(s);renderComments();return}
  lastPainted=s;
  const keep=$('ctext')?.value||'',kf=document.activeElement?.id==='ctext';
  if((seen[S.cur]??0)<(s.rev||0)){seen[S.cur]=s.rev||0;ls.set('prd-seen',seen);setTimeout(renderList)}
  const lk=lockOf(S.cur);
  m.innerHTML=`
  <div class="bar">
    <span class="dot ${esc(s.status)}"></span>
    ${S.canWrite?`<select id="vstat" aria-label="סטטוס">${Object.entries(STAT).map(([k,v])=>`<option value="${k}"${k===s.status?' selected':''}>${v}</option>`).join('')}</select>`:`<span>${esc(STAT[s.status]||'')}</span>`}
    <span class="sp"></span>
    ${S.canWrite?`<button class="pri" id="vedit">עריכה</button><button id="vup" aria-label="הזזה למעלה">↑</button><button id="vdown" aria-label="הזזה למטה">↓</button>`:''}
    <button id="vhist">היסטוריית גרסאות</button>
    <button id="vcopy">העתקה</button>
    ${S.canWrite?`<button id="vdel" class="ghost">מחיקה</button>`:''}
  </div>
  ${lk?`<div class="lockbar">✎ ${esc(nm(lk.by))} עורכ/ת את המקטע הזה כרגע. כדאי לחכות שיסיים/תסיים כדי לא לדרוס שינויים.</div>`:''}
  
  <div class="part">${esc(s.part)}</div>
  <h2 class="sec-title">${esc(s.title)}</h2>
  <div class="meta" id="vmeta">${esc(metaLine(s))}</div>
  <div id="docwrap"><div id="doc"></div></div>
  <section class="cm"><h2>הערות ומשימות</h2><div id="clist"></div>
  ${S.canWrite?`<form id="cform"><textarea id="ctext" placeholder="הוסיפו הערה, שאלה או משימה למקטע הזה" aria-label="הערה חדשה"></textarea><button class="pri">הוספה</button></form>`:''}</section>`;
  paint($('doc'),s.body);
  if(keep&&$('ctext')){$('ctext').value=keep;if(kf)$('ctext').focus()}
  renderComments();
  if(S.canWrite){
    $('vstat').onchange=e=>saveMeta(S.cur,{status:e.target.value});
    $('vedit').onclick=()=>startEdit(S.cur);
    $('vup').onclick=()=>move(-1);$('vdown').onclick=()=>move(1);
    $('vdel').onclick=()=>ask(`למחוק את "${s.title}"? אפשר יהיה לשחזר מ"מקטעים שנמחקו".`,'מחיקה',()=>del(S.cur));
    $('cform').onsubmit=e=>{e.preventDefault();addComment()};
  }
  $('vhist').onclick=()=>openHistory(S.cur);
  $('vcopy').onclick=()=>copy(`## ${s.title}\n\n${s.body}`);
}
const metaLine=s=>`עודכן ${fmt(s.updatedAt)} · ${nm(s.updatedBy)} · גרסה ${s.rev||1}`;

/* ---------- game values (PRD app -> game, version 2) ----------
   game/values = every value of sheet Main in the version 2 Excel, copied here by the sync robot.
   valueChanges = a change made here; the robot (GitHub, every 15 min) writes it into the Excel and the game. */
const VSTAT={pending:'ממתין לעדכון המשחק',applied:'עודכן במשחק',error:'לא עודכן'};
const vk=r=>r.section+'.'+r.key;
function lastChange(k){return S.vc.find(c=>c.section+'.'+c.key===k)}
function openVals(){
  if(S.ed&&S.ed.dirty){ask('יש שינויים שלא נשמרו. לצאת בלי לשמור?','לצאת',()=>{endEdit();openVals()});return}
  if(S.ed)endEdit();
  S.view='vals';document.body.classList.remove('side');renderList();renderVals();$('main').scrollTop=0;
}
function renderVals(){
  const m=$('main');
  if(m.contains(document.activeElement)&&document.activeElement.closest('.vrow')){S.vlater=true;return}
  const rows=S.gv?.rows||[];
  const q=S.vq.toLowerCase();
  const vis=rows.filter(r=>!q||vk(r).toLowerCase().includes(q)||(r.desc||'').toLowerCase().includes(q));
  const bySec=new Map();for(const r of vis){if(!bySec.has(r.section))bySec.set(r.section,[]);bySec.get(r.section).push(r)}
  const input=(r,v)=>r.type==='yes/no'
    ?`<select data-k="${esc(vk(r))}"><option value="Yes"${/^yes$/i.test(v)?' selected':''}>כן</option><option value="No"${/^yes$/i.test(v)?'':' selected'}>לא</option></select>`
    :`<input data-k="${esc(vk(r))}" dir="ltr" value="${esc(v)}" ${/number/.test(r.type)?'inputmode="decimal"':''}>`;
  let h=`<div class="bar"><b>🎮 ערכי משחק · גרסה 2</b><span class="sp"></span><input id="vq" type="search" placeholder="חיפוש ערך" value="${esc(S.vq)}"></div>
  <p class="meta">שינוי כאן מעדכן את ה-Excel של גרסה 2 ואת המשחק. רובוט ב-GitHub בודק כל 15 דקות, והמשחק מקבל את הערך בפתיחה הבאה.
  ${S.gv?.syncedAt?` סנכרון אחרון: ${esc(fmt(S.gv.syncedAt))}.`:''}</p>`;
  if(!rows.length)h+=`<div class="empty">${S.gv===null?'טוען…':'הרובוט עוד לא חובר, ולכן אין כאן ערכים. ההוראות ב-README של האפליקציה, בחלק "PRD למשחק".'}</div>`;
  for(const [sec,items] of bySec){
    h+=`<h3 class="vsec">${esc(sec)}</h3>`;
    for(const r of items){
      const k=vk(r),c=lastChange(k),pend=c&&c.status==='pending';
      const v=S.vdraft[k]??(pend?c.value:r.value);
      const st=!c?'':c.status==='error'?`<span class="vst err">${esc(VSTAT.error)}: ${esc(c.error||'')}</span>`
        :pend?`<span class="vst pend">⏳ ${esc(VSTAT.pending)} (${esc(nm(c.by))})</span>`
        :(Date.now()-new Date(c.appliedAt||0))<864e5?`<span class="vst ok">✓ ${esc(VSTAT.applied)} ${esc(fmt(c.appliedAt))} · היה ${esc(c.oldValue??'')}</span>`:'';
      h+=`<div class="vrow"><div class="vk"><code>${esc(r.key)}</code><span class="meta">${esc(r.desc)}</span>${st}</div>
        <div class="vin">${input(r,v)}<button class="pri" data-save="${esc(k)}" ${S.vdraft[k]!=null?'':'hidden'}>שמירה</button></div></div>`;
    }
  }
  m.innerHTML=h;
  $('vq').oninput=e=>{S.vq=e.target.value;renderVals();const f=$('vq');f.focus();f.setSelectionRange(f.value.length,f.value.length)};
}
$('main').addEventListener('input',e=>{const k=e.target.dataset?.k;if(!k||S.view!=='vals')return;
  S.vdraft[k]=e.target.value;const b=$('main').querySelector(`[data-save="${CSS.escape(k)}"]`);if(b)b.hidden=false});
$('main').addEventListener('change',e=>{const k=e.target.dataset?.k;if(k&&S.view==='vals'&&e.target.tagName==='SELECT'){S.vdraft[k]=e.target.value;saveVal(k)}});
$('main').addEventListener('keydown',e=>{const k=e.target.dataset?.k;if(k&&S.view==='vals'&&e.key==='Enter'){e.preventDefault();saveVal(k)}});
$('main').addEventListener('focusout',()=>{if(S.view==='vals'&&S.vlater)setTimeout(()=>{if(!$('main').contains(document.activeElement)||!document.activeElement.closest('.vrow')){S.vlater=false;renderVals()}})});
$('main').addEventListener('click',e=>{const k=e.target.dataset?.save;if(k&&S.view==='vals')saveVal(k)});
async function saveVal(k){
  const r=(S.gv?.rows||[]).find(x=>vk(x)===k);const v=String(S.vdraft[k]??'').trim();if(!r)return;
  const c=lastChange(k);
  try{
    if(c&&c.status==='pending')await db.doc('valueChanges/'+c.id).update({value:v,by:S.me,at:new Date().toISOString()});
    else if(v!==r.value)await db.collection('valueChanges').add({section:r.section,key:r.key,value:v,by:S.me,at:new Date().toISOString(),status:'pending'});
    delete S.vdraft[k];document.activeElement?.blur?.();S.vlater=false;renderVals();toast('נשמר · המשחק יתעדכן תוך כ-15 דקות');
  }catch(err){fail(err)}
}
$('vals').onclick=openVals;

/* ---------- comments ---------- */
function renderComments(){
  const el=$('clist');if(!el)return;
  const cs=S.comments.filter(c=>c.sectionId===S.cur).sort((a,b)=>(a.done-b.done)||String(a.at).localeCompare(String(b.at)));
  el.innerHTML=cs.length?cs.map(c=>`<div class="c${c.done?' done':''}"><div class="row"><b>${esc(nm(c.by))}</b><span>${esc(fmt(c.at))}</span><span class="sp" style="flex:1"></span>${S.canWrite?`<button data-a="done" data-id="${esc(c.id)}">${c.done?'פתיחה מחדש':'✓ טופל'}</button><button data-a="rm" data-id="${esc(c.id)}">מחיקה</button>`:''}</div><p>${esc(c.text)}</p></div>`).join(''):'<p class="meta">אין הערות עדיין.</p>';
  resolveNames(cs.map(c=>c.by));
}
$('main').addEventListener('click',async e=>{
  const b=e.target.closest('#clist button[data-a]');if(!b)return;
  const c=S.comments.find(x=>x.id===b.dataset.id);if(!c)return;
  try{
    if(b.dataset.a==='done')await db.doc('comments/'+c.id).update({done:!c.done});
    else ask('למחוק את ההערה?','מחיקה',async()=>{try{await db.doc('comments/'+c.id).delete()}catch(err){fail(err)}});
  }catch(err){fail(err)}
});
async function addComment(){
  const t=$('ctext').value.trim();if(!t)return;
  try{await db.collection('comments').add({sectionId:S.cur,text:t,by:S.me,at:new Date().toISOString(),done:false});$('ctext').value='';}catch(err){fail(err)}
}

/* ---------- writes ---------- */
function fail(err){
  if(err?.code==='permission-denied'){toast('אין הרשאה לשמור. בדקו שהמייל שלכם ברשימה בכללי Firestore.')}
  else if(err?.code==='resource-exhausted')toast('הגעתם למכסה של Firebase להיום.');
  else toast('השמירה נכשלה, נסו שוב');
  console.error(err);
}
async function saveMeta(id,patch){
  const s=S.sec.get(id);if(!s)return;
  try{await db.doc('sections/'+id).update({...patch,updatedAt:new Date().toISOString(),updatedBy:S.me});toast('נשמר')}catch(err){fail(err)}
}
async function archive(id,data,extra={}){
  await db.collection('history').add({sectionId:id,title:data.title,part:data.part,body:data.body,status:data.status||'draft',rev:data.rev||1,order:data.order??0,savedAt:data.updatedAt||null,by:data.updatedBy||null,archivedAt:new Date().toISOString(),archivedBy:S.me,deleted:false,...extra});
}
async function move(dir){
  const list=sorted();const i=list.findIndex(s=>s.id===S.cur);const j=i+dir;if(j<0||j>=list.length)return;
  const a=list[i],b=list[j];
  try{
    const part=b.part;
    await db.doc('sections/'+a.id).update({order:b.order,part});
    await db.doc('sections/'+b.id).update({order:a.order});
  }catch(err){fail(err)}
}
async function del(id){
  const s=S.sec.get(id);if(!s)return;
  try{await archive(id,s,{deleted:true});await db.doc('sections/'+id).delete();toast('המקטע נמחק');S.cur=sorted().find(x=>x.id!==id)?.id||null;renderList();renderView()}catch(err){fail(err)}
}

/* ---------- editor ---------- */
function startEdit(id,restore){
  const s=id?S.sec.get(id):null;
  const draft=restore||{id:id||null,isNew:!id,title:s?.title||'',part:s?.part||(sorted().at(-1)?.part||'General'),body:s?.body||'',baseRev:s?.rev||0,dirty:false};
  S.ed=draft;lastPainted=null;
  if(draft.id)setLock(draft.id,Date.now()+15*60e3);
  const parts=[...groups().keys()];
  const lk=draft.id&&lockOf(draft.id);
  $('main').innerHTML=`
  <div class="bar"><b>${draft.isNew?'מקטע חדש':'עריכת מקטע'}</b><span class="sp"></span><button class="pri" id="esave">שמירה</button><button id="ecancel">ביטול</button></div>
  ${lk?`<div class="lockbar">שימו לב: ${esc(nm(lk.by))} עורכ/ת את המקטע הזה גם כן.</div>`:''}
  <div id="conf"></div>
  <div class="fields">
    <label>כותרת<input id="etitle" dir="auto" value="${esc(draft.title)}"></label>
    <label>חלק במסמך<input id="epart" dir="auto" list="parts" value="${esc(draft.part)}"></label>
    <datalist id="parts">${parts.map(p=>`<option value="${esc(p)}">`).join('')}</datalist>
  </div>
  <div class="tools" aria-label="עיצוב">
    <button data-w="**|**">B</button><button data-w="_|_"><i>I</i></button><button data-l="### ">H3</button><button data-l="#### ">H4</button><button data-l="- ">• List</button><button data-l="- [ ] ">☐ Task</button><button data-t="1">Table</button>
    <span class="meta" style="align-self:center">Markdown · Ctrl+S לשמירה במחשב</span>
  </div>
  <div class="ed"><textarea id="ebody" dir="auto" spellcheck="true" aria-label="תוכן המקטע"></textarea><div class="pv"><div id="prevwrap"><div id="prev"></div></div></div></div>`;
  const ta=$('ebody');ta.value=draft.body;
  const pv=()=>paint($('prev'),ta.value);pv();
  let t;const touch=()=>{S.ed.title=$('etitle').value;S.ed.part=$('epart').value;S.ed.body=ta.value;S.ed.dirty=true;clearTimeout(t);t=setTimeout(()=>{pv();ls.set('prd-draft',S.ed)},250)};
  ['etitle','epart','ebody'].forEach(i=>$(i).addEventListener('input',touch));
  ta.addEventListener('keydown',e=>{if((e.ctrlKey||e.metaKey)&&e.key==='s'){e.preventDefault();save()}});
  $('etitle').addEventListener('keydown',e=>{if((e.ctrlKey||e.metaKey)&&e.key==='s'){e.preventDefault();save()}});
  document.querySelector('.tools').addEventListener('click',e=>{
    const b=e.target.closest('button');if(!b)return;const a=ta.selectionStart,z=ta.selectionEnd,v=ta.value;
    if(b.dataset.w){const [l,r]=b.dataset.w.split('|');ta.setRangeText(l+v.slice(a,z)+r,a,z,'end')}
    else if(b.dataset.l){const ls0=v.lastIndexOf('\n',a-1)+1;ta.setRangeText(b.dataset.l,ls0,ls0,'end')}
    else if(b.dataset.t){ta.setRangeText('\n| Column | Column |\n|---|---|\n| | |\n',a,z,'end')}
    ta.focus();touch();
  });
  $('esave').onclick=()=>save();
  $('ecancel').onclick=()=>{if(S.ed.dirty)ask('לבטל את השינויים?','ביטול השינויים',()=>{const id0=S.ed.id;endEdit();if(id0)S.cur=id0;renderView()});else{endEdit();renderView()}};
  (draft.isNew?$('etitle'):ta).focus();
}
function endEdit(){if(S.ed?.id)setLock(S.ed.id,0);S.ed=null;clearInterval(lockTimer);ls.set('prd-draft',null)}
let lockTimer;
async function setLock(id,until){
  clearInterval(lockTimer);
  try{await db.doc('locks/'+id).set({by:S.me,until})}catch{}
  if(until)lockTimer=setInterval(()=>{if(S.ed?.id===id)db.doc('locks/'+id).set({by:S.me,until:Date.now()+15*60e3}).catch(()=>{})},5*60e3);
}
async function save(force){
  const e=S.ed;if(!e)return;
  e.title=$('etitle').value.trim()||'ללא כותרת';e.part=$('epart').value.trim()||'General';e.body=$('ebody').value;
  $('esave').disabled=true;
  try{
    const now=new Date().toISOString();
    if(e.isNew){
      const max=Math.max(0,...sorted().filter(s=>s.part===e.part).map(s=>s.order||0),...(sorted().some(s=>s.part===e.part)?[]:sorted().map(s=>s.order||0)));
      const id='s-'+Date.now().toString(36)+Math.random().toString(36).slice(2,6);
      await db.doc('sections/'+id).set({title:e.title,part:e.part,body:e.body,order:max+5,status:'draft',rev:1,updatedAt:now,updatedBy:S.me});
      endEdit();S.cur=id;history.replaceState(null,'','#'+id);toast('המקטע נוצר');renderView();renderList();return;
    }
    const ref=db.doc('sections/'+e.id);const snap=await ref.get();
    const cur=snap.exists?snap.data():null;
    if(cur&&(cur.rev||0)!==e.baseRev&&!force){
      $('conf').innerHTML=`<div class="conf">${esc(nm(cur.updatedBy))} שמר/ה גרסה חדשה של המקטע בזמן שערכת. <button id="cf-over">לשמור את שלי בכל זאת</button><button id="cf-see">לראות את הגרסה שלהם</button></div>`;
      $('cf-over').onclick=()=>save(true);
      $('cf-see').onclick=()=>modal(`<h2>הגרסה השמורה</h2><div id="mprev"></div><div class="bar"><button id="m-no">סגירה</button></div>`)||(paint($('mprev'),cur.body),$('m-no').onclick=closeModal);
      $('esave').disabled=false;return;
    }
    if(cur){
      if(cur.title===e.title&&cur.part===e.part&&cur.body===e.body){endEdit();S.cur=e.id;renderView();toast('אין שינויים');return}
      await archive(e.id,cur);
    }
    const base=cur||{};
    await ref.set({...base,title:e.title,part:e.part,body:e.body,order:base.order??(sorted().at(-1)?.order||0)+10,status:base.status||'draft',rev:(base.rev||0)+1,updatedAt:now,updatedBy:S.me});
    const id=e.id;endEdit();S.cur=id;toast('נשמר');renderView();
  }catch(err){fail(err);const b=$('esave');if(b)b.disabled=false}
}

/* ---------- history ---------- */
async function openHistory(id){
  const s=S.sec.get(id);if(!s)return;
  modal(`<h2>היסטוריית גרסאות</h2><p class="meta">כל שמירה שומרת עותק של הגרסה הקודמת. בחרו גרסה כדי לראות אותה ולשחזר.</p><div class="hl" id="hl"><p class="meta">טוען…</p></div><div id="hprev" style="margin-top:14px"></div><div class="bar" style="margin-top:12px"><span class="sp"></span><button id="m-no">סגירה</button></div>`);
  $('m-no').onclick=closeModal;
  try{
    const q=await db.collection('history').where('sectionId','==',id).get();
    const vs=q.docs.map(d=>({hid:d.id,...d.data()})).sort((x,y)=>String(y.archivedAt).localeCompare(String(x.archivedAt))).slice(0,50);
    resolveNames(vs.map(v=>v.by));
    const all=[{hid:'',...s,savedAt:s.updatedAt,by:s.updatedBy,current:true},...vs];
    $('hl').innerHTML=all.map((v,i)=>`<button data-i="${i}"><span>גרסה ${v.rev||1}${v.current?' (נוכחית)':''}${v.deleted?' (לפני מחיקה)':''}</span><span class="meta">${esc(fmt(v.savedAt))} · ${esc(nm(v.by))}</span></button>`).join('')+(vs.length?'':'<p class="meta">אין עדיין גרסאות קודמות.</p>');
    $('hl').onclick=e=>{const b=e.target.closest('button');if(!b)return;const v=all[+b.dataset.i];
      $('hl').querySelectorAll('button').forEach(x=>x.setAttribute('aria-current',x===b));
      $('hprev').innerHTML=`<div class="bar">${!v.current&&S.canWrite?'<button class="pri" id="hres">שחזור גרסה זו</button>':''}</div><div id="hdoc" style="border:1px solid var(--line);border-radius:10px;padding:4px 16px"></div>`;
      paint($('hdoc'),v.body);
      const r=$('hres');if(r)r.onclick=()=>restore(id,v);
    };
  }catch(err){$('hl').innerHTML='<p class="meta">לא ניתן לטעון היסטוריה כרגע.</p>';console.error(err)}
}
async function restore(id,v){
  try{
    const ref=db.doc('sections/'+id);const snap=await ref.get();const cur=snap.exists?snap.data():null;
    if(cur)await archive(id,cur);
    await ref.set({title:v.title,part:v.part,body:v.body,status:cur?.status||v.status||'draft',order:cur?.order??v.order??0,rev:(cur?.rev||v.rev||0)+1,updatedAt:new Date().toISOString(),updatedBy:S.me});
    closeModal();S.cur=id;history.replaceState(null,'','#'+id);toast('הגרסה שוחזרה');renderView();
  }catch(err){fail(err)}
}
$('trash').onclick=async()=>{
  modal(`<h2>מקטעים שנמחקו</h2><div class="hl" id="tl"><p class="meta">טוען…</p></div><div class="bar" style="margin-top:12px"><span class="sp"></span><button id="m-no">סגירה</button></div>`);
  $('m-no').onclick=closeModal;
  try{
    const q=await db.collection('history').where('deleted','==',true).get();
    const vs=q.docs.map(d=>({hid:d.id,...d.data()})).filter(v=>!S.sec.has(v.sectionId)).sort((x,y)=>String(y.archivedAt).localeCompare(String(x.archivedAt))).slice(0,50);
    resolveNames(vs.map(v=>v.archivedBy));
    $('tl').innerHTML=vs.length?vs.map((v,i)=>`<button data-i="${i}" ${S.canWrite?'':'disabled'}><span dir="auto">${esc(v.title)}</span><span class="meta">נמחק ${esc(fmt(v.archivedAt))} · ${esc(nm(v.archivedBy))}${S.canWrite?' · לחצו לשחזור':''}</span></button>`).join(''):'<p class="meta">אין מקטעים שנמחקו.</p>';
    $('tl').onclick=e=>{const b=e.target.closest('button');if(b&&S.canWrite)restore(vs[+b.dataset.i].sectionId,vs[+b.dataset.i])};
  }catch(err){$('tl').innerHTML='<p class="meta">לא ניתן לטעון כרגע.</p>'}
};

/* ---------- export ---------- */
$('copyall').onclick=()=>{let o=`# ${meta.title}\n\n`;for(const [p,items] of groups()){o+=`# ${p}\n\n`;for(const s of items)o+=`## ${s.title}\n\n${s.body}\n\n`}copy(o)};
$('add').onclick=()=>{if(S.ed)return;startEdit(null)};

/* ---------- import (paste the Markdown copied from the old PRD page) ---------- */
function parseMd(text){
  const out=[];let part='General',cur=null,first=true,inCode=false;
  for(const ln of text.replace(/\r/g,'').split('\n')){
    if(/^```/.test(ln))inCode=!inCode;
    if(!inCode&&/^# /.test(ln)){if(cur){out.push(cur);cur=null}const t=ln.slice(2).trim();if(first){first=false;if(!/^part/i.test(t))continue}part=t;continue}
    if(!inCode&&/^## /.test(ln)){first=false;if(cur)out.push(cur);cur={title:ln.slice(3).trim(),part,lines:[]};continue}
    if(cur)cur.lines.push(ln);
  }
  if(cur)out.push(cur);
  return out.map(s=>({title:s.title,part:s.part,body:s.lines.join('\n').trim()}));
}
function openImport(){
  modal(`<div class="imp"><h2>ייבוא מסמך</h2><p class="meta">הדביקו כאן את המסמך בפורמט Markdown (למשל מהכפתור "העתקת כל המסמך" באפליקציה הקודמת), או בחרו קובץ ‎.md. כל כותרת ## הופכת למקטע, וכל כותרת # לחלק במסמך. המקטעים נוספים לסוף המסמך.</p>
  <input type="file" id="impf" accept=".md,.txt,text/markdown,text/plain"><textarea id="impt" dir="ltr" placeholder="# Part 1: ...&#10;## Section title&#10;text..."></textarea>
  <p class="meta" id="impn"></p><div class="bar"><button class="pri" id="impgo">ייבוא</button><button id="m-no">ביטול</button></div></div>`);
  const upd=()=>{const n=parseMd($('impt').value).length;$('impn').textContent=n?`נמצאו ${n} מקטעים`:''};
  $('impt').addEventListener('input',upd);
  $('impf').onchange=async e=>{const f=e.target.files[0];if(f){$('impt').value=await f.text();upd()}};
  $('m-no').onclick=closeModal;
  $('impgo').onclick=async()=>{
    const secs=parseMd($('impt').value);if(!secs.length){$('impn').textContent='לא נמצאו מקטעים (כותרות שמתחילות ב-##)';return}
    $('impgo').disabled=true;let order=Math.max(0,...sorted().map(s=>s.order||0));const now=new Date().toISOString();
    try{for(const s of secs){order+=10;await db.collection('sections').add({...s,order,status:'draft',rev:1,updatedAt:now,updatedBy:S.me})}
      closeModal();toast(`יובאו ${secs.length} מקטעים`)}catch(err){fail(err);$('impgo').disabled=false}
  };
}
$('import').onclick=openImport;

/* ---------- sign in ---------- */
function loginView(msg){
  $('q').hidden=true;$('logout').hidden=true;$('who').textContent='';$('status').textContent='';
  $('wrap').style.display='none';
  let box=$('login');if(!box){box=document.createElement('div');box.id='login';document.body.appendChild(box)}
  box.style.display='';
  box.innerHTML=`<form class="login" id="lf"><h2>כניסה ל-Territory PRD</h2><p class="meta">מסמך משותף לאמית ולאשתו. בפעם הראשונה לחצו "יצירת חשבון".</p>
  <label>שם (מופיע ליד השינויים שלך)<input id="ln" autocomplete="name" dir="auto"></label>
  <label>אימייל<input id="le" type="email" autocomplete="email" required></label>
  <label>סיסמה (לפחות 6 תווים)<input id="lp" type="password" autocomplete="current-password" required></label>
  <div class="err" id="lerr">${esc(msg||'')}</div>
  <div class="row"><button class="pri" id="lin">כניסה</button><button type="button" id="lup">יצירת חשבון</button><button type="button" class="ghost" id="lrs">שכחתי סיסמה</button></div></form>`;
  const err=e=>{const m={'auth/invalid-credential':'אימייל או סיסמה שגויים','auth/wrong-password':'סיסמה שגויה','auth/user-not-found':'אין חשבון עם המייל הזה. לחצו "יצירת חשבון"','auth/email-already-in-use':'כבר יש חשבון עם המייל הזה. לחצו "כניסה"','auth/weak-password':'הסיסמה קצרה מדי (לפחות 6 תווים)','auth/invalid-email':'כתובת אימייל לא תקינה','auth/network-request-failed':'אין חיבור לאינטרנט','auth/operation-not-allowed':'צריך להפעיל Email/Password ב-Firebase (שלב 3 בהוראות)'};$('lerr').textContent=m[e.code]||('שגיאה: '+(e.code||e.message))};
  $('lf').onsubmit=async e=>{e.preventDefault();try{await signInWithEmailAndPassword(auth,$('le').value.trim(),$('lp').value)}catch(x){err(x)}};
  $('lup').onclick=async()=>{try{const c=await createUserWithEmailAndPassword(auth,$('le').value.trim(),$('lp').value);const n=$('ln').value.trim();if(n)await updateProfile(c.user,{displayName:n});saveProfile(c.user,n)}catch(x){err(x)}};
  $('lrs').onclick=async()=>{const m=$('le').value.trim();if(!m){$('lerr').textContent='כתבו קודם את האימייל';return}try{await sendPasswordResetEmail(auth,m);$('lerr').textContent='נשלח מייל לאיפוס סיסמה'}catch(x){err(x)}};
}
async function saveProfile(u,name){try{await setDoc(fdoc(fs,'users/'+u.uid),{name:name||u.displayName||u.email.split('@')[0],email:u.email})}catch{}}

let auth,fs,unsubs=[];
function boot(){
  if(!firebaseConfig){$('status').textContent='';$('main').innerHTML='<div class="empty">האפליקציה עוד לא מחוברת ל-Firebase. צריך להדביק את הגדרות Firebase בקובץ firebase-config.js (ראו README).</div>';return}
  const app=initializeApp(firebaseConfig);
  auth=getAuth(app);
  fs=initializeFirestore(app,{localCache:persistentLocalCache({tabManager:persistentMultipleTabManager()})});
  if(location.search.includes('emulator')){connectAuthEmulator(auth,'http://127.0.0.1:9099');connectFirestoreEmulator(fs,'127.0.0.1',8080)} // local testing only
  db=makeDb(fs);
  $('logout').onclick=()=>ask('לצאת מהחשבון?','יציאה',()=>signOut(auth));
  onAuthStateChanged(auth,u=>{
    unsubs.forEach(f=>f());unsubs=[];S.sec.clear();S.loaded=false;S.cur=null;
    if(!u){loginView();return}
    const lb=$('login');if(lb)lb.style.display='none';
    $('wrap').style.display='';$('q').hidden=false;$('logout').hidden=false;
    S.me=u.uid;$('who').textContent=u.displayName||u.email;
    saveProfile(u,u.displayName);
    start();
  });
}

/* ---------- boot ---------- */
function start(){
  S.canWrite=true;$('add').hidden=false;
  const timer=setTimeout(()=>{if(!S.loaded)$('status').textContent='אין חיבור לשרת · מציג עותק שמור'},10000);
  const denied=err=>{clearTimeout(timer);console.error(err);
    if(err?.code==='permission-denied'){$('status').textContent='אין הרשאה';$('main').innerHTML='<div class="empty">המייל הזה עוד לא ברשימת המורשים. צריך להוסיף אותו בכללי Firestore (שלב 5 בהוראות).</div>'}
    else $('status').textContent='אין חיבור לנתונים'};
  unsubs.push(db.collection('users').onSnapshot(snap=>{for(const d of snap.docs)S.names[d.id]=d.data().name;renderList();if(!S.ed)renderView(true)},()=>{}));
  unsubs.push(db.collection('sections').onSnapshot(snap=>{
    for(const ch of snap.docChanges()){if(ch.type==='removed')S.sec.delete(ch.doc.id);else S.sec.set(ch.doc.id,ch.doc.data())}
    if(!snap.metadata.fromCache){S.loaded=true;clearTimeout(timer);$('status').textContent='מסונכרן'}
    else if(S.loaded)$('status').textContent='לא מקוון · השינויים יישלחו כשיחזור החיבור';
    $('dtitle').innerHTML=`${esc(meta.title)}<small>${S.sec.size} מקטעים · משותף</small>`;
    if(!S.cur||!S.sec.has(S.cur)){const h=location.hash.slice(1);S.cur=S.sec.has(h)?h:(sorted()[0]?.id||null)}
    renderList();
    if(S.ed){ if(S.ed.id&&!S.ed.isNew){const s=S.sec.get(S.ed.id);if(s&&(s.rev||0)!==S.ed.baseRev&&$('conf')&&!$('conf').innerHTML)$('conf').innerHTML=`<div class="conf">${esc(nm(s.updatedBy))} שמר/ה עכשיו גרסה חדשה של המקטע. בשמירה תתבקשו לבחור איזו גרסה לשמור.</div>`}}
    else renderView(true);
  },denied));
  unsubs.push(db.doc('game/values').onSnapshot(d=>{S.gv=d.exists?d.data():{rows:[]};if(S.view==='vals'&&!S.ed)renderVals()},()=>{S.gv={rows:[]}}));
  unsubs.push(db.collection('valueChanges').orderBy('at','desc').limit(200).onSnapshot(snap=>{S.vc=snap.docs.map(d=>({id:d.id,...d.data()}));if(S.view==='vals'&&!S.ed)renderVals()},()=>{}));
  unsubs.push(db.collection('comments').onSnapshot(snap=>{S.comments=snap.docs.map(d=>({id:d.id,...d.data()}));if(!S.ed)renderComments()},()=>{}));
  unsubs.push(db.collection('locks').onSnapshot(snap=>{const was=!!lockOf(S.cur);S.locks=new Map(snap.docs.map(d=>[d.id,d.data()]));renderList();if(!S.ed&&was!==!!lockOf(S.cur)){lastPainted=null;renderView()}},()=>{}));
  const back=ls.get('prd-draft',null);
  if(back)setTimeout(()=>{if(!S.ed&&(back.isNew||S.sec.has(back.id))){S.cur=back.id;startEdit(back.id,{...back});toast('הטיוטה שלא נשמרה שוחזרה')}},1500);
}
boot();
