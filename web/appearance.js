(() => {
  const byId = id => document.getElementById(id);
  const theme = byId('palette'), sound = byId('sounds'), motion = byId('motion');
  motion.checked = !matchMedia('(prefers-reduced-motion: reduce)').matches;
  let changed = false, audio, saving = Promise.resolve();
  function apply() {
    document.documentElement.dataset.theme = theme.value;
    document.documentElement.classList.toggle('still', !motion.checked);
  }
  apply();
  byId('openPrefs').onclick = () => byId('prefs').showModal();
  fetch('/api/ui/preferences').then(r => r.json()).then(data => {
    if (changed) return;
    theme.value = data.theme || 'vice';
    sound.checked = data.sound !== false;
    motion.checked = data.motion ?? motion.checked;
    apply();
  }).catch(console.error);
  for (const control of [theme,sound,motion]) control.onchange = () => {
    changed = true;
    apply();
    const body = JSON.stringify({theme:theme.value,sound:sound.checked,motion:motion.checked});
    saving = saving.then(async () => {
      const res = await fetch('/api/ui/preferences',{method:'POST',headers:{'Content-Type':'application/json'},body});
      if (!res.ok) throw Error(res.status);
    }).catch(() => toast('Não foi possível salvar as preferências.', 'err'));
  };
  document.addEventListener('click', e => {
    const button = e.target.closest('button:enabled');
    if (!button || !sound.checked || !e.isTrusted || !window.AudioContext) return;
    audio ||= new AudioContext();
    if (audio.state === 'suspended') audio.resume();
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
  for (const graph of document.querySelectorAll('.cacheGraph')) {
    if (graph.hidden) {
      graph.innerHTML = '<div><strong></strong><b></b><span></span></div><div><progress style="width:100%;accent-color:var(--teal)" max="1"></progress><div></div></div><button class="outline-btn small"></button>';
      graph.querySelector('button').onclick = () => document.getElementById('btnStopWarmup').click();
      graph.hidden = false;
    }
    const bar = graph.querySelector('progress');
    bar.setAttribute('aria-label',en?'Pipeline queue':'Fila de pipelines');
    if (known) bar.value = ratio;
    else if (result.running) bar.removeAttribute('value');
    else bar.value = 0;
    graph.querySelector('strong').textContent = cacheBuild + ' · ' + status;
    graph.querySelector('b').textContent = known && (pending || result.confirmed) ? (Math.floor(ratio*1000)/10).toLocaleString(en?'en-US':'pt-BR')+'%' : '—';
    graph.querySelector('span').textContent = (en?'Elapsed ':'Decorrido ') + duration(result.elapsedSeconds);
    const progress = known ? fmt(total-pending)+' / '+fmt(total)+' pipelines' :
      (pending ? fmt(pending)+(en?' pending':' pendentes') : (en?'No counter yet':'Sem contagem disponível'));
    const eta = result.etaSeconds > 0 ? '≈ '+duration(result.etaSeconds)+(result.elapsedSeconds < 120 ? (en?' (early estimate)':' (preliminar)') : '') : (en?'calculating…':'calculando…');
    bar.nextElementSibling.textContent = progress + (result.running ? (en?' · Remaining ':' · Tempo restante ')+eta : '');
    const stop = graph.querySelector('button');
    stop.hidden = !result.running || !graph.closest('#view-home');
    stop.textContent = en ? 'Stop' : 'Parar';
  }
}
