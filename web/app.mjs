import {IVR,menus,captions} from './ivr.mjs';
const $=id=>document.getElementById(id), ivr=new IVR();
let audio=new Audio(),idleTimer,ticker,started=0,generation=0,currentPrompt='main',rating=0;
const feedbackKey='saarthi-feedback-v1';
const text=(tag,value,className)=>{const n=document.createElement(tag);n.textContent=value;if(className)n.className=className;return n;};
function clearIdle(){clearTimeout(idleTimer);}
function armIdle(){clearIdle();if(ivr.active)idleTimer=setTimeout(()=>{const next=ivr.timeout();render();if(next)play(next);if(!ivr.active)finishTimer();},20000);}
function stopAudio(){generation++;audio.pause();audio.onended=null;audio.onerror=null;clearIdle();$('audioDot').classList.remove('playing');$('pause').disabled=true;}
async function play(id){
 stopAudio();currentPrompt=id;const version=generation;
 $('caption').textContent=captions[id]||captions.info;
 $('audioStatus').textContent='Loading Hindi recording…';
 const player=new Audio(`audio/${id}.mp3`);audio=player;
 player.onended=()=>{if(version!==generation)return;$('audioStatus').textContent=ivr.active?'Listening for a keypad choice · 20 seconds':'Call ended';$('audioDot').classList.remove('playing');$('pause').disabled=true;armIdle();};
 player.onerror=()=>{if(version!==generation)return;$('audioStatus').textContent='Recording unavailable. Read the transcript and choose a key.';$('audioDot').classList.remove('playing');$('pause').disabled=true;armIdle();};
 try{await player.play();if(version!==generation){player.pause();return;}$('audioStatus').textContent='Playing Hindi prompt · you can choose anytime';$('audioDot').classList.add('playing');$('pause').disabled=false;$('pause').textContent='Pause';}
 catch(error){if(version!==generation)return;$('audioStatus').textContent=error.name==='NotAllowedError'?'Audio paused by browser. Click Replay to listen.':'Recording unavailable. Read the transcript and choose a key.';$('pause').disabled=true;armIdle();}
}
function button(label,key,cls='option'){const b=text('button','',cls);b.type='button';b.append(text('span',key,'num'),text('strong',label));b.onclick=()=>press(key);return b;}
function render(){
 $('start').hidden=ivr.active;$('start').textContent=ivr.events.length?'↗   Call again':'↗   Call the bank';$('hangup').hidden=!ivr.active;
 $('callBadge').textContent=ivr.active?'● Connected':ivr.events.length?'Call ended':'Ready to call';$('callBadge').classList.toggle('live',ivr.active);
 for(const b of $('keypad').children)b.disabled=!ivr.active;
 $('replay').disabled=!ivr.active;
 $('paymentState').textContent=({held:'ON HOLD',verified:'VERIFIED',approved:'APPROVED',blocked:'BLOCKED'})[ivr.payment];$('cardState').textContent=ivr.cardBlocked?'BLOCKED':'ACTIVE';$('requestCount').textContent=String(ivr.requests.length).padStart(2,'0');
 $('eventCount').textContent=`${ivr.events.length} steps`;$('events').replaceChildren(...ivr.events.map(e=>text('li',`${new Date(e.time).toLocaleTimeString()} — ${e.text}`)));
 const screen=$('screen');screen.replaceChildren();
 if(!ivr.active){
  $('breadcrumb').textContent=ivr.events.length?'Call complete / कॉल समाप्त':'Ready when you are';
  screen.append(text('div',ivr.events.length?'THANK YOU FOR TRYING':'WELCOME TO SAARTHI','screen-label'),text('h2',ivr.events.length?'आपका अनुभव कैसा रहा?':'नमस्कार। कैसे मदद करें?','screen-title'),text('p',ivr.events.length?'Leave feedback below, or call again to explore a different path.':'Start a call to hear the menu and explore nine banking services.','screen-sub'));
  const welcome=text('div','','welcome');welcome.append(text('h3',ivr.events.length?'One call. A few things to improve.':'A phone call you can explore.'),text('p',ivr.events.length?'Did the Hindi voice sound clear? Were the menu options easy to find? Tell us below.':'No real bank account needed. Listen in Hindi, use the keypad, and see each step on screen.'),text('p','TRY THIS PATH  ·  4 → 1 → 1 → RETRY','sample-path'));screen.append(welcome);return;
 }
 $('breadcrumb').textContent=ivr.node==='main'?'Call connected / मुख्य मेनू':`Main menu  /  ${ivr.branch?.en||''}${ivr.node==='menu'?'':'  /  '+(ivr.item?.[1]||'')}`;
 if(ivr.node==='main'){
  screen.append(text('div','MAIN MENU / मुख्य मेनू','screen-label'),text('h2','आप क्या करना चाहेंगे?','screen-title'),text('p','Choose a service. Press its number, or click a card below.','screen-sub'));
  const grid=text('div','','option-grid');menus.forEach((m,i)=>{const b=button(m.name,String(i+1));b.append(text('small',m.en));grid.append(b);});screen.append(grid);
 }else if(ivr.node==='menu'){
  screen.append(text('div',`SERVICE ${ivr.branch.icon} / उप मेनू`,'screen-label'),text('h2',ivr.branch.name,'screen-title'),text('p',`${ivr.branch.en} · Choose 1–3. Use * to go back.`, 'screen-sub'));
  const grid=text('div','','option-grid submenu');ivr.branch.items.forEach((it,i)=>{const b=button(it[0],String(i+1));b.append(text('small',it[1]));grid.append(b);});screen.append(grid);
 }else if(ivr.node==='confirm'){
  screen.append(text('div','CONFIRMATION / पुष्टि','screen-label'),text('h2',ivr.item[0],'screen-title'));
  const box=text('div','','result');box.append(text('p',ivr.item[3]),text('p','यह केवल डेमो है। कोई वास्तविक बैंक कार्रवाई नहीं होगी।','screen-sub'));
  const buttons=text('div','','confirm-buttons');buttons.append(button('हाँ, पुष्टि करें','1','secondary'),button(ivr.item[2]==='verify'?'नहीं, मेरा भुगतान नहीं':'रद्द करें','2','secondary'));box.append(buttons);screen.append(box);
 }else{
  screen.append(text('div','DEMO RESULT / परिणाम','screen-label'),text('h2',ivr.outcome.title,'screen-title'),text('p',ivr.outcome.en,'screen-sub'));
  const box=text('div','','result');box.append(text('p',ivr.outcome.body));
  if(ivr.payment==='verified'){const retry=text('button','Retry demo payment →','secondary');retry.onclick=()=>{if(ivr.retry()){render();play('success');}};box.append(retry);}
  screen.append(box);const back=text('button','← Back to service menu','quiet');back.onclick=()=>press('*');screen.append(back);
 }
}
function press(key){if(!ivr.active)return;const next=ivr.key(key);render();if(next)play(next);if(!ivr.active)finishTimer();}
function finishTimer(){clearInterval(ticker);$('duration').textContent='CALL COMPLETE';}
$('start').onclick=()=>{stopAudio();ivr.start();started=Date.now();clearInterval(ticker);$('duration').textContent='CONNECTED · 00:00';ticker=setInterval(()=>{const s=Math.floor((Date.now()-started)/1000);$('duration').textContent=`CONNECTED · ${String(Math.floor(s/60)).padStart(2,'0')}:${String(s%60).padStart(2,'0')}`;},1000);render();play('main');};
$('hangup').onclick=()=>{const next=ivr.end();finishTimer();render();play(next);};
$('replay').onclick=()=>press('#');
$('pause').onclick=async()=>{if(!audio.paused){audio.pause();$('pause').textContent='Resume';$('audioStatus').textContent='Prompt paused · timer paused';$('audioDot').classList.remove('playing');clearIdle();}else{try{await audio.play();$('pause').textContent='Pause';$('audioStatus').textContent='Playing Hindi prompt';$('audioDot').classList.add('playing');}catch{$('audioStatus').textContent='Playback unavailable. Use Replay.';armIdle();}}};
$('captionsToggle').onclick=()=>{const hidden=!$('transcript').hidden;$('transcript').hidden=hidden;$('captionsToggle').textContent=hidden?'Show transcript':'Hide transcript';$('captionsToggle').setAttribute('aria-expanded',String(!hidden));};
const letters=['','', 'ABC','DEF','GHI','JKL','MNO','PQRS','TUV','WXYZ'];
for(const key of ['1','2','3','4','5','6','7','8','9','*','0','#']){const b=text('button','','key');b.type='button';b.setAttribute('aria-label',`${key}${key==='#'?' Replay':key==='*'?' Back':key==='0'?' Main menu':''}`);b.append(text('b',key),text('span',key==='*'?'BACK':key==='0'?'MAIN':key==='#'?'REPLAY':letters[Number(key)]||' '));b.onclick=()=>press(key);$('keypad').append(b);}
document.addEventListener('keydown',e=>{if(e.repeat||e.ctrlKey||e.altKey||e.metaKey||e.target.closest('input,textarea,select')||$('helpDialog').open)return;if(/^[0-9*#]$/.test(e.key)&&ivr.active){e.preventDefault();press(e.key);}});
$('help').onclick=()=>$('helpDialog').showModal();$('closeHelp').onclick=()=>$('helpDialog').close();
for(let i=1;i<=5;i++){const label=document.createElement('label'),input=document.createElement('input');input.type='radio';input.name='rating';input.value=String(i);input.required=true;input.onchange=()=>rating=i;label.append(input,document.createTextNode(String(i)));if(i===1)label.title='Difficult';if(i===5)label.title='Very easy';$('ratings').append(label);}
function readFeedback(){const raw=JSON.parse(localStorage.getItem(feedbackKey)||'[]');if(!Array.isArray(raw))throw new Error('Invalid feedback store');return raw;}
$('feedbackForm').onsubmit=e=>{e.preventDefault();try{const rows=readFeedback();rows.push({savedAt:new Date().toISOString(),rating,comment:$('comment').value.trim(),session:{id:ivr.sessionId,events:ivr.events,payment:ivr.payment,cardBlocked:ivr.cardBlocked,requests:ivr.requests}});localStorage.setItem(feedbackKey,JSON.stringify(rows));$('feedbackStatus').textContent=`Saved locally. ${rows.length} feedback response(s) ready to export.`;$('comment').value='';$('feedbackForm').reset();rating=0;}catch{$('feedbackStatus').textContent='Browser storage is unavailable. Copy your feedback before leaving.';}};
$('export').onclick=()=>{try{const rows=readFeedback();if(!rows.length){$('feedbackStatus').textContent='Save at least one feedback response before exporting.';return;}const url=URL.createObjectURL(new Blob([JSON.stringify({demo:'Saarthi Hindi IVR',version:1,responses:rows},null,2)],{type:'application/json'}));const a=document.createElement('a');a.href=url;a.download='saarthi-ivr-feedback.json';a.click();setTimeout(()=>URL.revokeObjectURL(url),1000);$('feedbackStatus').textContent=`Exported ${rows.length} response(s).`;}catch{$('feedbackStatus').textContent='Could not read saved feedback.';}};
$('clearFeedback').onclick=()=>{if(confirm('Delete all feedback saved in this browser? Export it first if you need a copy.')){try{localStorage.removeItem(feedbackKey);$('feedbackStatus').textContent='Saved feedback cleared.';}catch{$('feedbackStatus').textContent='Could not clear browser storage.';}}};
window.addEventListener('beforeunload',()=>{stopAudio();clearInterval(ticker);});render();
