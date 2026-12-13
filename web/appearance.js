(() => {
  const byId = id => document.getElementById(id);
  const theme = byId('palette'), sound = byId('sounds'), motion = byId('motion');
  const apple=byId('appleSound');
  let bites=[],lastBite=-1,playing,playId=0;
  function loadBites(){
    if(!bites.length)bites=Array.from({length:9},(_,i)=>fetch('assets/apple-'+(i+1)+'.mp3').then(r=>{if(!r.ok)throw Error(r.status);return r.arrayBuffer()}).catch(()=>null));
  }
  const discord = byId("discordEnabled"), discordId = byId("discordId");
  motion.checked = !matchMedia('(prefers-reduced-motion: reduce)').matches;
  let changed = false, audio, saving = Promise.resolve();
  function apply() {
    apple.disabled=!sound.checked;
    if(apple.checked&&sound.checked)loadBites();
    else if(playing){playing.stop();playing=null}
    document.documentElement.dataset.theme = theme.value;
    document.documentElement.classList.toggle('still', !motion.checked);
  }
  apply();
  byId('openPrefs').onclick = () => byId('prefs').showModal();
  fetch('/api/ui/preferences').then(r => r.json()).then(data => {
    if (changed) return;
    theme.value = data.theme || 'vice';
    discord.checked = !!data.discord;
    discordId.value = data.discordId || "";
    apple.checked=!!data.apple;
    sound.checked = data.sound !== false;
    motion.checked = data.motion ?? motion.checked;
    apply();
  }).catch(console.error);
  for (const control of [theme,sound,apple,motion,discord,discordId]) control.onchange = () => {
    changed = true;
    apply();
    const body = JSON.stringify({discord:discord.checked,discordId:discordId.validity.valid?discordId.value:"",theme:theme.value,apple:apple.checked,sound:sound.checked,motion:motion.checked});
    saving = saving.then(async () => {
      const res = await fetch('/api/ui/preferences',{method:'POST',headers:{'Content-Type':'application/json'},body});
      if (!res.ok) throw Error(res.status);
    }).catch(() => toast('Não foi possível salvar as preferências.', 'err'));
  };
  document.addEventListener('click', e => {
    const button = e.target.closest('button:enabled, #discordCommunity');
    if (!button || !sound.checked || !e.isTrusted || !window.AudioContext) return;
    audio ||= new AudioContext();
    if (audio.state === 'suspended') audio.resume();
    if(apple.checked){
      let index=Math.floor(Math.random()*9);
      if(index===lastBite)index=(index+1)%9;
      lastBite=index;
      const request=++playId;
      if(playing){playing.stop();playing=null}
      bites[index].then(raw=>raw&&audio.decodeAudioData(raw.slice(0))).then(buffer=>{
        if(!buffer||request!==playId||!sound.checked||!apple.checked)return;
        const source=audio.createBufferSource();playing=source;
        source.buffer=buffer;
        const volume=audio.createGain();volume.gain.value=.32;
        source.connect(volume).connect(audio.destination);source.start();
      }).catch(console.error);
      return;
    }
    const tone = audio.createOscillator(), gain = audio.createGain(), t = audio.currentTime;
    tone.frequency.value = button.matches('.primary-btn') ? 660 : 440;
    tone.frequency.exponentialRampToValueAtTime(880,t+.065);
    gain.gain.setValueAtTime(0,t);
    gain.gain.linearRampToValueAtTime(.045,t+.005);
    gain.gain.exponentialRampToValueAtTime(.0001,t+.11);
    tone.connect(gain).connect(audio.destination);
    tone.start(t);
    tone.stop(t+.12);
  }, true);
})();

let cacheBuild = '';
function resetCache() {
  document.querySelectorAll('.cacheGraph').forEach(g => g.hidden = true);
}
function showCache(result, id, wasRunning) {
  if (!result.running && (!result.build || result.build !== id)) {
    resetCache();
    return;
  }
  cacheBuild = result.build;
  const total = result.queued, pending = result.pending;
  const en = document.getElementById('launcherLanguage').value === 'en';
  const status = en ? ({'iniciando':'Starting','compilando':'Compiling','finalizando':'Finishing',
    'concluído':'Completed','fila vazia':'Empty queue','cancelado':'Canceled',
    'encerrado sem confirmação':'Unconfirmed exit'}[result.status] || result.status) : result.status;
  const duration = n => [Math.floor(n/3600),Math.floor(n/60)%60,Math.floor(n)%60].map(v=>String(v).padStart(2,'0')).join(':');
  const fmt = n => n.toLocaleString(en?'en-US':'pt-BR');
  const known = total > 0 && pending <= total;
  const ratio = known ? (total-pending)/total : 0;
  const ready = !result.running && result.confirmed;
  if (wasRunning && ready && typeof toast === 'function') {
    toast(en ? 'Shaders & pipelines ready! Click PLAY to start.' : 'Pré-compilação concluída! Tudo pronto — já pode clicar em JOGAR.', 'ok');
  }
  for (const graph of document.querySelectorAll('.cacheGraph')) {
    if (graph.hidden) {
      graph.innerHTML = '<div><strong></strong><b></b><span></span></div><div><progress style="width:100%;accent-color:var(--teal)" max="1"></progress><div></div></div><button class="outline-btn small"></button>';
      graph.hidden = false;
    }
    graph.classList.toggle('is-ready', Boolean(ready));
    const bar = graph.querySelector('progress');
    bar.setAttribute('aria-label',en?'Pipeline queue':'Fila de pipelines');
    if (known) bar.value = ratio;
    else if (result.running) bar.removeAttribute('value');
    else bar.value = 0;
    graph.querySelector('strong').textContent = ready
      ? (en ? ('✓ READY TO PLAY · ' + cacheBuild) : ('✓ PRONTO PARA JOGAR · ' + cacheBuild))
      : (cacheBuild + ' · ' + status);
    graph.querySelector('b').textContent = known && (result.running || pending || result.confirmed) ? (Math.floor(ratio*1000)/10).toLocaleString(en?'en-US':'pt-BR')+'%' : '—';
    graph.querySelector('span').textContent = (en?'Elapsed ':'Decorrido ') + duration(result.elapsedSeconds);
    const progress = known ? fmt(total-pending)+' / '+fmt(total)+' pipelines' :
      (pending ? fmt(pending)+(en?' pending':' pendentes') : (en?'No counter yet':'Sem contagem disponível'));
    bar.nextElementSibling.textContent = progress;
    const stop = graph.querySelector('button');
    if (result.running && graph.closest('#view-home')) {
      stop.hidden = false;
      stop.className = 'outline-btn small';
      stop.textContent = en ? 'Stop' : 'Parar';
      stop.onclick = () => stopPrecompile();
    } else if (ready && graph.closest('#view-home')) {
      stop.hidden = false;
      stop.className = 'primary-btn small';
      stop.textContent = en ? '▶ Play now' : '▶ Jogar agora';
      stop.onclick = () => launchBuild(cacheBuild, false);
    } else {
      stop.hidden = true;
    }
  }
}
(()=>{
 const el=id=>document.getElementById(id),trim=el('ramTrim'),auto=el('ramAuto'),out=el('ramResult');
 const tempBtn=el('ramTempClean'),openOpt=el('ramOpenOptimizer'),discordBadge=el('ramDiscordBadge');
 const t=(en,pt)=>document.documentElement.lang.startsWith('pt')?pt:en;
 const gb=n=>(n/1024).toFixed(1)+' GB';
 const fmtMb=n=>n>=1024?gb(n):Math.max(0,Math.round(n))+' MB';
 let busy=false,lastPollMs=0,sessionActive=false;
 if(openOpt)openOpt.onclick=()=>{const tab=document.querySelector('.tab[data-view="optimizer"]');if(tab)tab.click();};
 async function cleanTemp(){
   if(busy||!tempBtn)return;
   busy=true;tempBtn.disabled=true;
   try{
     const res=await api('/api/optimizer/clean-temp',{method:'POST',body:{includeDstorage:false}});
     if(typeof toast==='function')toast(res.ok?res.message:(res.error||'Falha ao limpar cache.'),res.ok?'ok':'err');
     if(document.getElementById('view-optimizer')?.classList.contains('active')&&typeof loadOptimizerPage==='function')loadOptimizerPage();
   }catch(e){if(typeof toast==='function')toast(e.message,'err');}
   finally{tempBtn.disabled=false;busy=false;}
 }
 if(tempBtn)tempBtn.onclick=cleanTemp;
 async function update(action){
   if(busy||(!action&&document.hidden))return;
   if(!action&&sessionActive&&Date.now()-lastPollMs<14000)return;
   busy=true;
   if(action){auto.disabled=trim.disabled=true}
   try{
     let trimRes=null;
     if(action==='trim'){
       trimRes=await api('/api/optimizer/trim',{method:'POST',body:{browsers:true,launchers:true}});
     }
     const d=action==='auto'?await api('/api/ram/auto',{method:'POST',body:{enabled:auto.getAttribute('aria-pressed')!=='true'}}):await api('/api/ram');
     if(!d.totalMb)throw Error('RAM');
     lastPollMs=Date.now();
     const sess=d.session||{};
     const vg=d.vramGuard||{};
     sessionActive=!!(sess.active||d.gameMb>0);
     el('ramTotal').textContent='RAM · '+gb(d.availableMb)+t(' free',' livres')+' ('+d.loadPercent+'%)';
     el('ramMeter').value=d.loadPercent;
     el('ramMeter').title=d.loadPercent+'%';
     if(discordBadge){
       discordBadge.textContent=t('Discord & Game protected','Discord & Voz protegidos');
     }
     if(d.gameMb){
       const sweepTxt=sess.sweeps?(t(' · Sweeps: ',' · Limpezas: ')+sess.sweeps+' (+'+fmtMb(sess.reclaimedMb||0)+')'):'';
       const vramTxt=vg.cardBudgetMb?(t(' · VRAM Guard ',' · VRAM Guard ')+gb(vg.cardBudgetMb)):'';
       el('ramGame').textContent=t('Game ','Jogo ')+gb(d.gameMb)+t(' · Peak ',' · Pico ')+gb(d.peakMb)+sweepTxt+vramTxt;
     }else{
       const vgReady=vg.enabled&&vg.cardBudgetMb?t('VRAM Guard '+gb(vg.cardBudgetMb)+' ready','VRAM Guard '+gb(vg.cardBudgetMb)+' pronto · '):'';
       el('ramGame').textContent=vgReady+t('Reclaims Standby & background RAM without closing Discord','Libera RAM + Standby em 2º plano sem fechar Discord ou jogos');
     }
     auto.setAttribute('aria-pressed',String(d.automatic));
     auto.textContent=d.automatic?t('🛡️ Auto Anti-Lag: On','🛡️ Auto Anti-Lag: Ligado'):t('🛡️ Auto Anti-Lag: Off','🛡️ Auto Anti-Lag: Desligado');
     auto.title=t('Auto-optimizes pre-launch + every 4 min or on pipeline/RAM growth during long sessions.','Otimiza antes de abrir e monitora crescimento de pipelines/RAM em sessões longas.');
     const r=trimRes||d.last;
     const left=r?Math.ceil(3-(Date.now()-Date.parse(r.at))/1000):0;
     if(trimRes&&typeof toast==='function'){
       const freed=trimRes.reclaimedMb||0;
       toast(t(
         `✓ Reclaimed ${fmtMb(freed)} across ${trimRes.trimmed} processes · Discord & voice intact`,
         `✓ ${fmtMb(freed)} liberados em ${trimRes.trimmed} processos · Discord e voz intactos!`
       ),'ok');
     }
     if(r){
       const freed=r.reclaimedMb!==undefined?r.reclaimedMb:Math.max(0,(r.availableAfterMb||0)-(r.availableBeforeMb||0));
       const sb=r.standbyPurged?t(' + Standby',' + Standby'):'';
       out.textContent=new Date(r.at).toLocaleTimeString()+' · '+fmtMb(freed)+sb+t(' reclaimed · ',' liberados · ')+(r.trimmed||0)+t(' procs (Discord safe)',' processos (Discord salvo)');
     }else{
       out.textContent=d.pressure?t('High RAM usage — Auto Anti-Lag armed','RAM alta — Auto Anti-Lag preparado'):t('10s watchdog active · Pipeline cache preserved','Monitor a cada 10s ativo · Cache de pipelines preservado');
     }
     trim.disabled=left>0;auto.disabled=false;
     trim.textContent=t('⚡ Clean RAM','⚡ Limpar RAM')+(left>0?' · '+left+'s':'');
     if(action==='auto'&&document.getElementById('view-optimizer')?.classList.contains('active')&&typeof loadOptimizerPage==='function'){
       loadOptimizerPage();
     }
   }catch(e){out.textContent=t('Memory check unavailable','Consulta de RAM indisponível');trim.disabled=false}
   finally{busy=false}
 }
 trim.onclick=()=>update('trim');auto.onclick=()=>update('auto');
 setInterval(()=>update(),5000);setTimeout(()=>update(),100);
})();
