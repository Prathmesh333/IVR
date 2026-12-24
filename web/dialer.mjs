import {IVR,captions} from './ivr.mjs';
const $=id=>document.getElementById(id),ivr=new IVR();
let player=null,version=0,idleTimer,timer,started=0,entered='';
function stop(){version++;clearTimeout(idleTimer);if(player){player.pause();player.onended=null;player.onerror=null;}$('pause').disabled=true;}
function finish(){clearInterval(timer);$('timer').textContent='Call ended';}
function wait(){clearTimeout(idleTimer);if(!ivr.active)return;idleTimer=setTimeout(()=>{const id=ivr.timeout();render();if(id)play(id);if(!ivr.active)finish();},20000);}
async function play(id){
 stop();const token=version;
 $('prompt').textContent=captions[id]||captions.info;
 $('audioStatus').textContent='Loading Hindi audio…';
 const current=new Audio(`audio/${id}.mp3`);player=current;
 const unavailable=()=>{if(token!==version)return;$('audioStatus').textContent='Audio unavailable · open the Hindi transcript below';$('pause').disabled=true;wait();};
 current.onerror=unavailable;
 current.onended=()=>{if(token!==version)return;$('audioStatus').textContent=ivr.active?'Choose a key · 20 seconds to respond':'Call ended';$('pause').disabled=true;wait();};
 try{await current.play();if(token!==version){current.pause();return;}$('audioStatus').textContent='Playing Hindi prompt · choose a key anytime';$('pause').disabled=false;$('pause').textContent='Pause audio';}
 catch(error){if(token!==version)return;if(error.name==='NotAllowedError'){$('audioStatus').textContent='Click Replay prompt to enable audio';wait();}else unavailable();}
}
function render(){
 $('call').hidden=ivr.active;$('end').hidden=!ivr.active;$('replay').disabled=!ivr.active;
 for(const b of $('keys').children)b.disabled=!ivr.active;
 $('digits').textContent=entered||'—';
 const label=!ivr.active?(ivr.events.length?'Call ended':'Ready to call'):ivr.node==='main'?'Connected · Main menu':ivr.node==='menu'?ivr.branch.name:ivr.node==='confirm'?'पुष्टि करें · Press 1 or 2':ivr.outcome?.title||'Connected';
 $('status').textContent=label;
 $('result').replaceChildren();
 if(ivr.node==='confirm'&&ivr.active){const p=document.createElement('p');p.textContent=ivr.item[3];$('result').append(p);}
 if(ivr.node==='result'&&ivr.active){const title=document.createElement('h2');title.textContent=ivr.outcome.title;const p=document.createElement('p');p.textContent=ivr.outcome.body;$('result').append(title,p);}
 $('retry').hidden=!ivr.active||ivr.payment!=='verified';
}
function key(key){if(!ivr.active)return;entered=(entered+key).slice(-12);const next=ivr.key(key);render();if(next)play(next);if(!ivr.active)finish();}
const letters={1:'',2:'ABC',3:'DEF',4:'GHI',5:'JKL',6:'MNO',7:'PQRS',8:'TUV',9:'WXYZ','*':'BACK',0:'MAIN','#':'REPLAY'};
for(const k of ['1','2','3','4','5','6','7','8','9','*','0','#']){const button=document.createElement('button');button.className='key';button.type='button';button.setAttribute('aria-label',k+(k==='*'?' Back':k==='0'?' Main menu':k==='#'?' Replay':''));const n=document.createElement('b');n.textContent=k;const s=document.createElement('small');s.textContent=letters[k]||' ';button.append(n,s);button.onclick=()=>key(k);$('keys').append(button);}
$('call').onclick=()=>{stop();ivr.start();entered='';started=Date.now();clearInterval(timer);$('timer').textContent='00:00';timer=setInterval(()=>{const sec=Math.floor((Date.now()-started)/1000);$('timer').textContent=`${String(Math.floor(sec/60)).padStart(2,'0')}:${String(sec%60).padStart(2,'0')}`;},1000);render();play('main');};
$('end').onclick=()=>{const id=ivr.end();finish();render();if(id)play(id);};
$('replay').onclick=()=>key('#');
$('pause').onclick=async()=>{if(!player)return;if(!player.paused){player.pause();clearTimeout(idleTimer);$('pause').textContent='Resume audio';$('audioStatus').textContent='Audio paused';}else{try{await player.play();$('pause').textContent='Pause audio';$('audioStatus').textContent='Playing Hindi prompt';}catch{$('audioStatus').textContent='Audio unavailable · open transcript';wait();}}};
$('retry').onclick=()=>{if(ivr.retry()){render();play('success');}};
document.addEventListener('keydown',event=>{if(event.repeat||event.ctrlKey||event.metaKey||event.altKey)return;if(/^[0-9*#]$/.test(event.key)&&ivr.active){event.preventDefault();key(event.key);}else if(event.key==='Escape'&&ivr.active)$('end').click();});
window.addEventListener('beforeunload',()=>{stop();clearInterval(timer);});render();
