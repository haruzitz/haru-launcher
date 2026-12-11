/* ============================================================
   HARU LAUNCHER - app.js
   ============================================================ */

const state = {
  hardware: null,
  builds: [],
  installedBuilds: [],
  updates: [],
  pendingBuild: null,
  pendingJobId: "",
  recommendation: {},
  buildSourceFilter: 'all',
  mods: [],
  installedMods: [],
  localMods: [],
  Workspace: {},
  multiplayer: [],
  saves: [],
  backups: [],
  binds: [],
  presets: [],
  suggestedPreset: "",
  downloads: [],
  optimizer: null,
  selectedBuild: "",
  targetBuild: "",
  capturing: null,
  pollTimer: null,
  buildsLoadedAt: 0
};

/* ------------------------------ utils ------------------------------ */

async function api(path, options) {
  const opts = Object.assign({ headers: { 'Content-Type': 'application/json' } }, options || {});
  if (opts.body && typeof opts.body !== 'string') opts.body = JSON.stringify(opts.body);
  if ((opts.method || 'GET').toUpperCase() === 'POST' && !opts.body) opts.body = '{}';
  const res = await fetch(path, opts);
  if (!res.ok) throw new Error('HTTP ' + res.status);
  return res.json();
}

function bytes(v) {
  if (!v && v !== 0) return '0 B';
  const units = ['B', 'KB', 'MB', 'GB', 'TB'];
  let n = Number(v), i = 0;
  while (n >= 1024 && i < units.length - 1) { n /= 1024; i++; }
  return (i === 0 ? n.toFixed(0) : n.toFixed(1)) + ' ' + units[i];
}

function esc(s) {
  return String(s === undefined || s === null ? '' : s)
    .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;').replace(/'/g, '&#39;');
}

function toast(message, kind) {
  const box = document.getElementById('toasts');
  const el = document.createElement('div');
  el.className = 'toast ' + (kind || '');
  el.textContent = message;
  box.appendChild(el);
  setTimeout(() => {
    el.style.transition = 'opacity .3s, transform .3s';
    el.style.opacity = '0';
    el.style.transform = 'translateX(24px)';
    setTimeout(() => el.remove(), 320);
  }, 4200);
}

function confirmDialog(title, text, onConfirm) {
  const backdrop = document.getElementById('modalBackdrop');
  document.getElementById('modalTitle').textContent = title;
  document.getElementById('modalText').textContent = text;
  backdrop.classList.remove('hidden');
  const cancel = document.getElementById('modalCancel');
  const confirm = document.getElementById('modalConfirm');
  const close = () => {
    backdrop.classList.add('hidden');
    cancel.replaceWith(cancel.cloneNode(true));
    confirm.replaceWith(confirm.cloneNode(true));
  };
  cancel.onclick = close;
  confirm.onclick = () => { close(); onConfirm(); };
}

function vendorLabel(v) {
  if (v === 'nvidia') return 'NVIDIA';
  if (v === 'amd') return 'AMD';
  if (v === 'intel') return 'Intel';
  return v || '—';
}

function exportProfile(kind, data) {
  const blob = new Blob([JSON.stringify({ format: 'haru-profile', version: 1, kind, data }, null, 2)], { type: 'application/json' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = 'haru-' + kind + '.json';
  document.body.appendChild(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 10000);
}

function importProfile(kind, apply) {
  const input = document.createElement('input');
  input.type = 'file';
  input.accept = '.json,application/json';
  input.onchange = async () => {
    const file = input.files[0];
    if (!file) return;
    try {
      if (file.size > 65536) throw new Error();
      const profile = JSON.parse(await file.text());
      if (!profile || profile.format !== 'haru-profile' || profile.version !== 1 ||
          profile.kind !== kind || !profile.data || typeof profile.data !== 'object') throw new Error();
      confirmDialog('Importar perfil', 'Aplicar o perfil de ' + file.name + '?', async () => {
        try { await apply(profile.data); }
        catch { toast('Não foi possível aplicar este perfil.', 'err'); }
      });
    } catch { toast('Arquivo inválido ou incompatível com esta tela.', 'err'); }
  };
  input.click();
}

document.querySelectorAll('[data-clancy-profile]').forEach(panel => {
  const editor = panel.querySelector('[data-fields]');
  const save = panel.querySelector('button');
  const labels = {
    move_up: 'Frente', move_down: 'Trás', move_left: 'Esquerda', move_right: 'Direita',
    sprint: 'Pular', crouch: 'Correr', reload: 'Agachar', enter_vehicle: 'Entrar no veículo',
    cover: 'Cobertura', weapon_wheel: 'Roda de armas', view: 'Visão', menu: 'Menu',
    pause: 'Pausa', shoot_key: 'Atirar', aim_key: 'Mirar',
    resolution: 'Resolução', frame_rate: 'Limite de FPS', upscaler: 'Upscaler',
    upscaler_mode: 'Modo do upscaler', frame_generation: 'Geração de quadros'
  };
  const choices = {
    resolution: ['default', '1280x720', '1920x1080', '2560x1440', '3840x2160'],
    frame_rate: ['30', '40', '60'], upscaler: ['taa', 'fsr', 'dlss'],
    upscaler_mode: ['native', 'quality', 'balanced', 'performance'], frame_generation: ['off', 'on']
  };
  async function accessProfile(write) {
    const body = { kind: panel.dataset.clancyProfile };
    if (write) body.values = Object.fromEntries([...editor.querySelectorAll('[name]')].map(input => [input.name, input.value]));
    save.disabled = true;
    try {
      const data = await api('/api/builds/clancy-profile', { method: 'POST', body });
      if (!data.ok) { toast(data.error, 'warn'); return; }
      editor.innerHTML = Object.entries(data.values).map(([key, value]) => {
        const options = choices[key];
        const field = options
          ? `<select class="select" name="${key}">${[...new Set(['', ...options, value])].map(v => `<option value="${esc(v)}" ${v === value ? 'selected' : ''}>${esc(v || 'Padrão do jogo')}</option>`).join('')}</select>`
          : `<input class="text-input" name="${key}" value="${esc(value)}" placeholder="Padrão do jogo">`;
        return `<label class="spec-row">${esc(labels[key] || key)} ${field}</label>`;
      }).join('');
      save.disabled = false;
      if (write) toast('Perfil do Clancy salvo.', 'ok');
    } catch {
      toast('Não foi possível acessar o perfil do Clancy.', 'err');
      save.disabled = !editor.children.length;
    }
  }
  panel.addEventListener('toggle', () => {
    if (panel.open) accessProfile(false);
  });
  window.addEventListener('focus', () => { if (panel.open && !panel.contains(document.activeElement)) accessProfile(false); });
  save.onclick = () => accessProfile(true);
  panel.querySelector('[data-transfer="export"]').onclick = async () => {
    try {
      const kind = panel.dataset.clancyProfile;
      const data = await api('/api/builds/clancy-profile', { method: 'POST', body: { kind } });
      if (!data.ok) throw new Error();
      exportProfile('clancy-' + kind, data.values);
    } catch { toast('Não foi possível exportar o perfil do Clancy.', 'err'); }
  };
  panel.querySelector('[data-transfer="import"]').onclick = () => {
    const kind = panel.dataset.clancyProfile;
    importProfile('clancy-' + kind, async values => {
      const result = await api('/api/builds/clancy-profile', { method: 'POST', body: { kind, values } });
      if (!result.ok) { toast(result.error, 'err'); return; }
      await accessProfile(false);
      toast('Perfil importado.', 'ok');
    });
  };
});

/* ------------------------------ navigation ------------------------------ */

const tabStrip = document.getElementById('tabStrip');
tabStrip.addEventListener('click', (e) => {
  const tab = e.target.closest('.tab');
  if (!tab) return;
  [...tabStrip.querySelectorAll('.tab')].forEach(t => t.classList.remove('active'));
  tab.classList.add('active');
  const view = tab.dataset.view;
  [...document.querySelectorAll('.view')].forEach(v => v.classList.remove('active'));
  const target = document.getElementById('view-' + view);
  if (target) target.classList.add('active');
  document.getElementById('content').scrollTop = 0;
  loadView(view);
});

function loadView(view) {
  if (view === 'builds') loadBenchmark();
  if (view === 'builds' && (!state.builds.length || Date.now() - state.buildsLoadedAt > 5 * 60 * 1000)) loadBuilds();
  if (view === 'mods' && !state.mods.length) loadMods();
  if (view === 'localmods') loadLocalMods();
  if (view === 'migration') loadMigration();
  if (view === 'saves' && !state.saves.length) loadSaves();
  if (view === 'controls' && !state.binds.length) loadBinds();
  if (view === 'graphics' && !state.presets.length) loadGraphics();
  if (view === 'optimize') loadOptimizer();
  if (view === 'downloads') loadDownloads();
}

/* ------------------------------ home ------------------------------ */

async function loadHome() {
  try {
    state.hardware = await api('/api/hardware');
    renderHardwareSummary();
    renderTopStats();
  } catch (e) { console.error(e); }
  try {
    const opt = await api('/api/optimizer');
    state.optimizer = opt;
    renderHomeTips(opt.tips || []);
  } catch (e) {}
  try {
    const status = await api('/api/status');
    state.installedBuilds = status.builds || [];
    state.multiplayer = status.multiplayer || [];
    state.updates = status.updates || state.updates || [];
    renderHeroCards(status);
    renderHomeBuilds(state.installedBuilds);
    renderHeroNote();
    renderUpdates();
    loadUpdates();
    checkUpdates(false);
  } catch (e) {}
}

function renderTopStats() {
  const box = document.getElementById('topStats');
  if (!state.hardware) return;
  const gpu = state.hardware.gpu || {};
  const ram = state.hardware.ram || {};
  const cpu = state.hardware.cpu || {};
  box.innerHTML = `
    <div class="top-stat"><b>${esc(gpu.name || 'GPU')}</b><span>${Math.round((gpu.vramMb || 0) / 1024)} GB VRAM</span></div>
    <div class="top-stat"><b>${esc((cpu.name || 'CPU').slice(0, 26))}</b><span>${cpu.threads || 0} threads</span></div>
    <div class="top-stat"><b>${Math.round((ram.totalMb || 0) / 1024)} GB</b><span>${ram.loadPercent || 0}% em uso</span></div>
    <div class="top-stat"><b>${esc(state.hardware.tier || '')}</b><span>nivel detectado</span>`;
}

function renderHardwareSummary() {
  const box = document.getElementById('hardwareSummary');
  if (!state.hardware) { box.innerHTML = '<div class="empty-state">Detectando hardware...</div>'; return; }
  const gpu = state.hardware.gpu || {}, cpu = state.hardware.cpu || {}, ram = state.hardware.ram || {},
        disk = state.hardware.disk || {}, os = state.hardware.os || {}, feats = state.hardware.features || {};
  const rows = [
    ['Placa de video', gpu.name || '—', 'accent'],
    ['Fabricante', vendorLabel(gpu.vendor), ''],
    ['VRAM', Math.round((gpu.vramMb || 0) / 1024) + ' GB', (gpu.vramMb || 0) >= 8000 ? 'good' : 'warn'],
    ['Driver', gpu.driverVersion || '—', ''],
    ['Processador', cpu.name || '—', ''],
    ['Nucleos / threads', (cpu.cores || 0) + ' / ' + (cpu.threads || 0), ''],
    ['AVX2', feats.avx2 ? 'Suportado' : 'Nao suportado', feats.avx2 ? 'good' : 'bad'],
    ['Memoria', Math.round((ram.totalMb || 0) / 1024) + ' GB (livre ' + Math.round((ram.availableMb || 0) / 1024) + ' GB)', ''],
    ['Disco', (disk.drive || '') + ' - ' + (disk.freeGb || 0) + ' GB livres', disk.isSsd ? 'good' : 'warn'],
    ['Sistema', (os.installName || os.name || 'Windows') + ' build ' + (os.build || ''), '']
  ];
  box.innerHTML = rows.map(r => `
    <div class="spec-row"><span class="k">${esc(r[0])}</span><span class="v ${r[2]}">${esc(r[1])}</span></div>`).join('');
}

function updateStatusFor(id) {
  return (state.updates || []).find(u => u.id === id) || {};
}

function renderHomeBuilds(builds) {
  const box = document.getElementById('homeBuilds');
  if (!builds || !builds.length) {
    box.innerHTML = `<div class="empty-state">
      Nenhuma build instalada ainda.<br />
      Vá em <b>Builds</b> para instalar a build recomendada para a sua máquina.
    </div>`;
    return;
  }
  const ordered = builds.slice().sort((a, b) => (b.exeExists ? 1 : 0) - (a.exeExists ? 1 : 0));
  if (!state.selectedBuild || !ordered.some(b => b.id === state.selectedBuild)) {
    state.selectedBuild = ordered[0].id;
  }

  box.innerHTML = ordered.map(b => {
    const selected = b.id === state.selectedBuild;
    const up = updateStatusFor(b.id);
    let updateBadge = '';
    if (up.updateState === 'downloading') updateBadge = '<span class="badge warn">baixando atualizacao...</span>';
    else if (up.updateState === 'installing') updateBadge = '<span class="badge warn">instalando...</span>';
    else if (up.updateState === 'done') updateBadge = '<span class="badge ok">atualizada</span>';
    else if (up.updateState === 'error') updateBadge = '<span class="badge bad">falhou</span>';
    else if (up.state === 'update') updateBadge = `<span class="badge warn">nova versao: ${esc(up.latest || '')}</span>`;
    else if (up.state === 'ok') updateBadge = `<span class="badge ok">atualizado${up.latest ? ' (' + esc(up.latest) + ')' : ''}</span>`;
    else if (up.state === 'no-repo') updateBadge = '<span class="badge dim">sem repositorio</span>';

    const canUpdate = !!up.updateAvailable && (up.assets || []).length > 0;
    const repoRow = up.state === 'no-repo' ? `
      <div class="repo-row">
        <input class="text-input js-repo-input" data-id="${esc(b.id)}" placeholder="https://github.com/dono/repo" />
        <button class="ghost-btn small js-link-repo" data-id="${esc(b.id)}">Vincular</button>
      </div>` : '';

    return `
    <div class="card build-card ${selected ? 'best' : ''}" data-id="${esc(b.id)}" style="cursor:pointer">
      <div class="card-head">
        <div>
          <div class="card-title">${esc(b.name)}</div>
          <div class="card-author">${esc(b.exe ? b.exe.split(/[\\/]/).slice(-2).join('/') : 'sem executavel')}</div>
        </div>
        ${selected ? '<span class="badge pink">selecionada</span>' : ''}
      </div>
      <div class="chip-row">
        <span class="badge ${b.exeExists ? 'ok' : 'bad'}">${b.exeExists ? 'pronta' : 'executavel ausente'}</span>
        ${b.version ? `<span class="badge">v${esc(b.version)}</span>` : ''}
        ${b.saveCount ? `<span class="badge">${b.saveCount} arquivos de save</span>` : ''}
        <span class="badge">${bytes(b.size)}</span>
        ${updateBadge}
      </div>
      ${up.message ? `<div class="local-path">${esc(up.message)}</div>` : ''}
      ${b.origin ? `<div class="local-path">${esc(b.origin)}</div>` : ''}
      ${b.root ? `<div class="local-path">pasta: ${esc(b.root)}</div>` : ''}
      ${repoRow}
      <div class="card-actions">
        <button class="primary-btn small js-play-selected" data-id="${esc(b.id)}" ${b.exeExists ? '' : 'disabled title="Build sem executavel proprio"'}>Jogar com esta</button>
        ${canUpdate ? `<button class="primary-btn small js-update-build" data-id="${esc(b.id)}">Atualizar</button>` : ''}
        <button class="ghost-btn small js-open-build-folder" data-path="${esc(b.path)}">Abrir pasta</button>
        <button class="ghost-btn small danger js-uninstall-build" data-id="${esc(b.id)}" data-name="${esc(b.name)}" data-path="${esc(b.root || b.path)}" data-size="${b.size || 0}">Desinstalar</button>
      </div>
    </div>`;
  }).join('');

  box.querySelectorAll('.build-card').forEach(card => {
    card.onclick = (e) => {
      if (e.target.closest('button') || e.target.closest('input')) return;
      state.selectedBuild = card.getAttribute('data-id');
      renderHomeBuilds(state.installedBuilds);
      renderHeroNote();
    };
  });
  box.querySelectorAll('.js-play-selected').forEach(btn => {
    btn.onclick = (e) => {
      e.stopPropagation();
      state.selectedBuild = btn.getAttribute('data-id');
      launchBuild(state.selectedBuild, false);
    };
  });
  box.querySelectorAll('.js-open-build-folder').forEach(btn => {
    btn.onclick = async (e) => {
      e.stopPropagation();
      await api('/api/open-path', { method: 'POST', body: { path: btn.getAttribute('data-path') } });
    };
  });
  box.querySelectorAll('.js-update-build').forEach(btn => {
    btn.onclick = async (e) => {
      e.stopPropagation();
      const id = btn.getAttribute('data-id');
      const up = updateStatusFor(id);
      const assets = up.assets || [];
      const zip = assets.find(a => /\.zip$/i.test(a.name)) || assets[0];
      const res = await api('/api/updates/apply', { method: 'POST', body: { id: id, asset: zip ? zip.name : '' } });
      if (!res.ok) toast(res.error || 'Nao foi possivel atualizar.', 'err');
      else toast(res.message || 'Atualizacao iniciada.', 'ok');
      pollUpdates();
    };
  });
  box.querySelectorAll('.js-link-repo').forEach(btn => {
    btn.onclick = async (e) => {
      e.stopPropagation();
      const id = btn.getAttribute('data-id');
      const input = box.querySelector('.js-repo-input[data-id="' + id + '"]');
      const url = input ? input.value.trim() : '';
      if (!url) { toast('Cole o link do repositorio.', 'warn'); return; }
      const res = await api('/api/builds/link', { method: 'POST', body: { id: id, repoUrl: url } });
      if (!res.ok) toast(res.error || 'Nao foi possivel vincular.', 'err');
      else { toast('Repositorio vinculado. Verificando...', 'ok'); checkUpdates(true); }
    };
  });
  box.querySelectorAll('.js-uninstall-build').forEach(btn => {
    btn.onclick = (e) => {
      e.stopPropagation();
      const id = btn.getAttribute('data-id');
      const name = btn.getAttribute('data-name');
      const path = btn.getAttribute('data-path');
      const size = bytes(Number(btn.getAttribute('data-size')) || 0);
      confirmDialog(
        'Desinstalar ' + name,
        'Todos os arquivos desta build serao apagados de verdade para liberar espaco (' + size + ').\n\nPasta: ' + path +
        '\n\nO jogo e os saves desta build nao voltam sozinhos. Continuar?',
        async () => {
          const res = await api('/api/builds/uninstall', { method: 'POST', body: { id: id, deleteFiles: true } });
          if (!res.ok) toast(res.error || 'Nao foi possivel desinstalar.', 'err');
          else {
            toast(res.message || 'Build desinstalada.', 'ok');
            state.installedBuilds = [];
            await loadHome();
          }
        });
    };
  });
}

/* --------------------------- atualizacoes --------------------------- */

async function loadUpdates() {
  try {
    const data = await api('/api/updates');
    state.updates = data.updates || [];
    renderUpdates();
  } catch (e) { }
}

async function checkUpdates(force) {
  try {
    await api('/api/updates/check', { method: 'POST', body: {} });
    toast('Verificando atualizacoes das builds...');
    pollUpdates();
  } catch (e) { toast('Nao foi possivel verificar agora.', 'err'); }
}

function pollUpdates() {
  let tries = 0;
  const timer = setInterval(async () => {
    tries++;
    await loadUpdates();
    renderHomeBuilds(state.installedBuilds);
    const busy = (state.updates || []).some(u => u.updateState === 'downloading' || u.updateState === 'installing');
    if ((!busy && tries > 1) || tries > 60) clearInterval(timer);
  }, 1200);
}

function renderUpdates() {
  const box = document.getElementById('updateList');
  if (!box) return;
  const list = state.updates || [];
  if (!list.length) {
    box.innerHTML = '<div class="empty-state">Nenhuma build instalada para conferir ainda.</div>';
    return;
  }
  box.innerHTML = list.map(u => {
    let badge = '<span class="badge dim">sem info</span>';
    if (u.updateState === 'downloading') badge = '<span class="badge warn">baixando</span>';
    else if (u.updateState === 'installing') badge = '<span class="badge warn">instalando</span>';
    else if (u.updateState === 'done') badge = '<span class="badge ok">atualizada</span>';
    else if (u.updateState === 'error') badge = '<span class="badge bad">erro</span>';
    else if (u.state === 'update') badge = '<span class="badge warn">atualizacao disponivel</span>';
    else if (u.state === 'ok') badge = '<span class="badge ok">atualizado</span>';
    else if (u.state === 'no-repo') badge = '<span class="badge dim">sem repositorio</span>';
    else if (u.state === 'error') badge = '<span class="badge bad">erro ao consultar</span>';
    return `
    <div class="spec-row update-row">
      <span class="k">${esc(u.name || u.id)} ${badge}</span>
      <span class="v">${esc(u.message || '')}</span>
    </div>`;
  }).join('');
}

function renderHeroNote() {
  const selected = currentPlayableBuild();
  warmButtons.forEach(button => button.disabled = warmBusy || warmRunning || !selected);
  if (!warmRunning && selected !== cacheBuild) {
    resetCache();
    document.querySelectorAll('.cacheGraph').forEach(g => g.hidden = true);
  }
  const note = document.getElementById('heroNote');
  const build = (state.installedBuilds || []).find(b => b.id === state.selectedBuild);
  if (!build) {
    note.textContent = 'Nenhuma build instalada. Vá em Builds para instalar a recomendada.';
    return;
  }
  note.textContent = 'Jogando com: ' + build.name + (build.exeExists ? '' : ' (executavel ausente)');
}

function renderHeroCards(status) {
  const box = document.getElementById('heroCards');
  const ram = (status && status.ram) || {};
  const pipe = (status && status.pipelines) || {};
  const best = state.recommendation || {};
  const installed = (status && status.builds) || [];
  box.innerHTML = `
    <div class="hero-card"><span>Build recomendada</span><b class="hero-card-value">${esc(best.recommendedName || '—')}</b><span>${best.recommendedScore ? 'compatibilidade ' + best.recommendedScore : 'carregando'}</span></div>
    <div class="hero-card"><span>Builds instaladas</span><b class="hero-card-value">${installed.length}</b><span>pasta builds</span></div>
    <div class="hero-card"><span>Memória livre</span><b class="hero-card-value">${Math.round((ram.availableMb || 0) / 1024)} GB</b><span>de ${Math.round((ram.totalMb || 0) / 1024)} GB</span></div>
    <div class="hero-card"><span>Cache geral</span><b class="hero-card-value">${bytes(pipe.totalSize || 0)}</b><span>${pipe.totalFiles || 0} arquivos</span></div>`;

  const note = document.getElementById('heroNote');
  if (installed.length === 0) {
    note.textContent = 'Vá até Builds para instalar sua primeira build.';
  } else {
    const playable = installed.find(b => b.exeExists);
    if (!state.selectedBuild || !installed.some(b => b.id === state.selectedBuild)) {
      state.selectedBuild = playable ? playable.id : installed[0].id;
    }
  }
  updatePlayButtons();
}

function renderHomeTips(tips) {
  const box = document.getElementById('homeTips');
  if (!tips.length) { box.innerHTML = '<div class="empty-state">Sem dicas no momento.</div>'; return; }
  box.innerHTML = tips.slice(0, 4).map(t => `
    <div class="tip sev-${esc(t.severity)}"><div><b>${esc(t.title)}</b><p>${esc(t.body)}</p></div></div>`).join('');
}

function updatePlayButtons() {
  const online = document.getElementById('btnPlayOnline');
  if (state.multiplayer && state.multiplayer.length) {
    online.disabled = warmRunning;
    online.textContent = 'Jogar online (' + state.multiplayer.length + ' mod)';
  } else {
    online.disabled = true;
    online.textContent = 'Jogar online';
    online.title = 'Instale um mod de multiplayer para habilitar o modo online';
  }
}

/* ------------------------------ builds ------------------------------ */

async function loadBuilds(force) {
  const grid = document.getElementById('buildGrid');
  grid.classList.add('loading');
  try {
    const data = await api('/api/builds' + (force ? '/refresh' : ''));
    state.builds = data.catalog || [];
    state.installedBuilds = data.installed || [];
    state.recommendation = data.recommendation || {};
    state.buildsLoadedAt = Date.now();
    renderBuilds();
    loadBenchmark();
  } catch (e) {
    grid.innerHTML = '<div class="empty-state">Nao foi possivel carregar os repositorios. Sem conexao com os trackers?</div>';
  } finally {
    grid.classList.remove('loading');
  }
}

function renderBuilds() {
  const grid = document.getElementById('buildGrid');
  const vendorFilter = document.getElementById('buildFilterVendor').value;
  const sourceFilter = state.buildSourceFilter || 'all';
  const bestId = state.recommendation.recommendedId;

  document.querySelectorAll('[data-build-source]').forEach(btn => {
    const active = btn.getAttribute('data-build-source') === sourceFilter;
    btn.classList.toggle('active', active);
    btn.setAttribute('aria-selected', active ? 'true' : 'false');
  });

  const recBox = document.getElementById('buildRecommendation');
  if (bestId) {
    const best = state.builds.find(b => b.id === bestId);
    if (best) {
      recBox.classList.remove('hidden');
      recBox.innerHTML = `
        <div class="rec-icon">★</div>
        <div style="flex:1;min-width:240px">
          <h3>${esc(best.name)} · recomendação com base nos testes publicados</h3>
          <p>${esc((best.matchReasons || []).join(' · '))}</p>
        </div>
        <button class="primary-btn small" id="recInstall">Instalar</button>`;
      const btn = document.getElementById('recInstall');
      if (btn) {
        const installed = state.installedBuilds.some(build => build.id === best.id && build.exeExists);
        btn.textContent = installed ? 'Jogar' : canInstallAndPlay(best) ? 'Instalar e jogar' : best.source === 'portwatch' ? 'Baixar release' : 'Instalar';
        btn.onclick = () => installed ? launchBuild(best.id, false) : canInstallAndPlay(best)
          ? installFeaturedBuild(best) : best.source === 'portwatch' ? downloadBuildRelease(best) : installBuild(best);
      }
    }
  } else {
    recBox.classList.remove('hidden');
    recBox.textContent = 'Dados insuficientes para recomendar uma build para este PC.';
  }

  const sourceInfo = [
    { id: 'buildwatch', label: 'BuildWatch' },
    { id: 'portwatch', label: 'PortWatch' },
    { id: 'haru', label: 'Destaques Haru' }
  ];
  const sourceGroups = sourceInfo
    .filter(source => sourceFilter === 'all' || source.id === sourceFilter)
    .map(source => ({
      id: source.id,
      label: source.label,
      builds: state.builds.filter(build => build.source === source.id &&
        (!vendorFilter || (build.vendor || []).includes(vendorFilter)))
    }));

  if (!sourceGroups.some(group => group.builds.length)) {
    grid.innerHTML = '<div class="empty-state">Nenhum build encontrado para esse filtro.</div>';
    return;
  }

  const installedIds = state.installedBuilds.map(b => b.id);
  const downloadPick = state.builds.filter(b => b.recommendationEligible && !installedIds.includes(b.id))
    .sort((a, b) => b.matchScore - a.matchScore)[0];
  const renderBuildCard = build => {
    const sourceLabel = build.source === 'buildwatch' ? 'BuildWatch' : (build.source === 'portwatch' ? 'PortWatch' : (build.source === 'haru' ? 'Destaque Haru' : build.source || ''));
    const vendors = (build.vendor || []).map(v => `<span class="badge vendor-${esc(v)}">${esc(vendorLabel(v))}</span>`).join('');
    const fps = build.fps ? Number(build.fps) : null;
    let stabilityText = '';
    if (build.stability !== null && build.stability !== undefined && build.stability !== '') {
      const st = Number(build.stability);
      stabilityText = Number.isFinite(st) ? (st <= 1 && st > 0 ? Math.round(st * 100) : st) + '%' : esc(build.stability);
    }
    const metrics = [
      build.sourceRank ? `<span class="badge">#${build.sourceRank}</span>` : '',
      fps ? `<span class="badge pink">${fps} FPS</span>` : '',
      stabilityText ? `<span class="badge">estabilidade ${stabilityText}</span>` : '',
      build.score ? `<span class="badge">nota ${build.score}</span>` : ''
    ].join('');
    const isInstalled = installedIds.includes(build.id);
    const installed = state.installedBuilds.find(item => item.id === build.id);
    const pros = (build.pros || []).slice(0, 2).map(p => `<li>${esc(p)}</li>`).join('');
    const cons = (build.cons || []).slice(0, 1).map(c => `<li>${esc(c)}</li>`).join('');

    return `
    <div class="card ${build.id === bestId ? 'best' : ''}" data-id="${esc(build.id)}">
      <div class="card-head">
        <div>
          <div class="card-title">${esc(build.name)}</div>
          <div class="card-author">${esc(build.author || '')} · ${esc(sourceLabel)}</div>
        </div>
        ${build.verified ? '<span class="badge ok">verificado</span>' : '<span class="badge dim">estimado</span>'}
      </div>
      <div class="chip-row">${vendors}${metrics}</div>
      ${downloadPick === build ? '<div class="chip-row"><span class="badge ok">Candidata a baixar · dados publicados</span></div>' : ''}
      <p class="card-desc">${esc((build.summary || build.details || '').slice(0, 220))}</p>
      ${build.testGpu ? `<div class="spec-row"><span class="k">Testado em</span><span class="v">${esc(build.testGpu)}</span></div>` : ''}
      ${pros ? `<ul class="card-desc" style="padding-left:16px">${pros}</ul>` : ''}
      ${cons ? `<ul class="card-desc" style="padding-left:16px;color:#e6a1a1">${cons}</ul>` : ''}
      <div>
        <div style="display:flex;justify-content:space-between;margin-top:5px">
          <span class="muted" style="font-size:11px">pontuação estimada ${build.matchScore || 0}</span>
          <span class="muted" style="font-size:11px">${esc((build.matchReasons || [])[0] || '')}</span>
        </div>
      </div>
      <div class="card-actions">
        ${isInstalled
          ? '<button class="ghost-btn small" disabled>Instalado</button>'
          : (canInstallAndPlay(build) ? '<button class="primary-btn small js-install">Instalar e jogar</button>' : build.source === 'portwatch'
            ? '<button class="primary-btn small js-release">Baixar release</button>'
            : '<button class="primary-btn small js-install">Instalar</button>')}
        ${build.repoUrl ? `<a class="ghost-btn small" href="${esc(build.repoUrl)}" target="_blank" style="text-decoration:none">Repositorio</a>` : ''}
        ${build.videoUrl ? `<a class="ghost-btn small" href="${esc(build.videoUrl)}" target="_blank" style="text-decoration:none">Video</a>` : ''}
        ${isInstalled ? `<button class="ghost-btn small js-play">Jogar</button>` : ''}
        ${installed && installed.previousVersion ? `<button class="ghost-btn small js-rollback">Voltar para ${esc(installed.previousVersion)}</button>` : ''}
      </div>
    </div>`;
  };
  grid.innerHTML = sourceGroups.filter(group => group.builds.length).map(group => `
    <section class="build-source-section" aria-label="Builds ${esc(group.label)}">
      <h3 class="build-source-title">${esc(group.label)} <span>${group.builds.length}</span></h3>
      <div class="card-grid">${group.builds.map(renderBuildCard).join('')}</div>
    </section>`).join('');

  grid.querySelectorAll('.js-install').forEach(btn => {
    btn.onclick = () => {
      const id = btn.closest('.card').dataset.id;
      const build = state.builds.find(b => b.id === id);
      if (build && canInstallAndPlay(build)) installFeaturedBuild(build);
      else if (build) installBuild(build);
    };
  });
  grid.querySelectorAll('.js-release').forEach(btn => {
    btn.onclick = () => {
      const id = btn.closest('.card').dataset.id;
      const build = state.builds.find(b => b.id === id);
      if (build) downloadBuildRelease(build);
    };
  });
  grid.querySelectorAll('.js-play').forEach(btn => {
    btn.onclick = () => {
      const id = btn.closest('.card').dataset.id;
      launchBuild(id, false);
    };
  });
  grid.querySelectorAll('.js-rollback').forEach(btn => {
    const id = btn.closest('.card').dataset.id;
    btn.onclick = () => confirmDialog('Restaurar versão anterior', 'Trocar os arquivos da build pela versão guardada?', async () => {
      const res = await api('/api/updates/rollback', { method: 'POST', body: { id } });
      toast(res.ok ? res.message : res.error, res.ok ? 'ok' : 'err');
      if (res.ok) { await loadBuilds(); await loadHome(); }
    });
  });
}

function canInstallAndPlay(build) {
  const repo = String(build.repo || build.repoUrl || '').replace(/\/$/, '').toLowerCase();
  return build.id === 'clancy' || /^(?:https:\/\/(?:github\.com|git\.larpcity\.xyz)\/)?larpcity\/larp$/.test(repo);
}

async function downloadBuildRelease(build) {
  try {
    const res = await api('/api/builds/release', { method: 'POST', body: { id: build.id } });
    if (!res.ok) { toast(res.error || 'Nao foi possivel iniciar o download.', 'warn'); return; }
    toast('Download de ' + build.name + ' ' + (res.version || '') + ' iniciado. Arquivo: ' + res.filename, 'ok');
    startPolling();
  } catch (e) {
    toast('Falha ao buscar a release deste build.', 'err');
  }
}

async function installFeaturedBuild(build) {
  if (state.pendingBuild) { toast('Aguarde a instalação em andamento.', 'warn'); return; }
  state.pendingBuild = { id: build.id };
  try {
    const res = await api('/api/builds/release', { method: 'POST', body: { id: build.id, install: true } });
    if (!res.ok) { state.pendingBuild = null; toast(res.error || 'Não foi possível preparar a build.', 'warn'); return; }
    state.pendingBuild = Object.assign({}, build, { autoPlay: true, version: res.version || '', repoUrl: res.repoUrl || build.repoUrl, archiveSha256: res.sha256 || '' });
    state.pendingJobId = (res.job && res.job.id) || '';
    state.pendingArchive = res.archive || '';
    toast('Baixando ' + build.name + ' ' + (res.version || '') + ' para instalar e jogar.', 'ok');
    startPolling();
  } catch (e) {
    state.pendingBuild = null;
    toast('Falha ao buscar a release da build.', 'err');
  }
}

async function loadBenchmark() {
  const box = document.getElementById('benchmarkPanel');
  try {
    const data = await api('/api/benchmark');
    const clancy = state.installedBuilds.find(build => build.id === 'clancy' && build.exeExists);
    box.innerHTML = `
      <p>${data.best ? 'Melhor desempenho medido: ' + esc(data.best.name) : 'São necessárias medições de duas builds para comparar.'}</p>
      ${data.active ? '<button class="primary-btn small" data-action="save">Salvar medição</button> <button class="ghost-btn small" data-action="discard">Descartar</button>'
        : clancy ? '<button class="primary-btn small" data-action="start">Testar Clancy Larp</button>'
        : '<p class="muted">Instale uma build com coleta de métricas integrada. A coleta está disponível para o Clancy Larp.</p>'}
      ${state.installedBuilds.some(build => build.exeExists) ? `<label>Build medida <select class="select" id="benchmarkImportBuild">${state.installedBuilds.filter(build => build.exeExists).map(build => `<option value="${esc(build.id)}">${esc(build.name)}</option>`).join('')}</select></label> <button class="ghost-btn small" data-action="import">Importar CSV de benchmark</button>` : ''}
      ${(data.runs || []).map(run => `<div class="spec-row"><span>${esc(run.name)} · ${esc(run.origin || 'Clancy')} · ${esc(new Date(run.at).toLocaleString('pt-BR'))}</span>
        <span>${esc(run.fps)} FPS médios · ${esc(run.fps99)} FPS no P99 · pico RAM ${esc(run.ramMb)} MB · pico VRAM ${esc(run.vramMb)} MB</span></div>`).join('')}`;
    box.querySelectorAll('[data-action]').forEach(button => {
      button.onclick = async () => {
        const action = button.dataset.action;
        if (action === 'import') {
          const id = document.getElementById('benchmarkImportBuild').value;
          const input = document.createElement('input');
          input.type = 'file';
          input.accept = '.csv,text/csv';
          input.onchange = async () => {
            const file = input.files[0];
            if (!file) return;
            if (file.size > 4000000) { toast('O limite do CSV é de 4 MB.', 'warn'); return; }
            try {
              const result = await api('/api/benchmark/import', { method: 'POST', body: { id, csv: await file.text() } });
              if (!result.ok) toast(result.error, 'warn');
              else await loadBenchmark();
            } catch { toast('Não foi possível importar a medição.', 'err'); }
          };
          input.click();
          return;
        }
        box.querySelectorAll('button').forEach(b => b.disabled = true);
        try {
          const result = await api(action === 'start' ? '/api/benchmark/start' : '/api/benchmark/finish', {
            method: 'POST', body: action === 'start' ? { id: 'clancy' } : { discard: action === 'discard' }
          });
          if (!result.ok) toast(result.error, 'warn');
          else if (action === 'start') document.getElementById('gameConsole').open = true;
        } catch {
          toast('Não foi possível concluir a operação do benchmark.', 'err');
        } finally {
          await loadBenchmark();
        }
      };
    });
  } catch {
    box.textContent = 'Benchmark indisponível.';
  }
}

async function installBuild(build) {
  if (state.pendingBuild) { toast('Aguarde a instalação em andamento.', 'warn'); return; }
  const url = build.releasesUrl || (build.repoUrl ? build.repoUrl + '/archive/refs/heads/main.zip' : '');
  if (!url) { toast('Esse build nao tem link de download direto.', 'warn'); return; }

  const isArchive = url.endsWith('.zip');
  const dest = isArchive
    ? 'cache/build-' + build.id + '.zip'
    : 'cache/build-' + build.id + '-' + build.name.replace(/[^a-z0-9]+/gi, '-').toLowerCase() + '.zip';

  const res = await api('/api/downloads/start', {
    method: 'POST',
    body: { label: build.name + ' (' + (build.version || 'build') + ')', url: url, dest: dest, kind: 'build' }
  });

  if (!res.ok) { toast(res.error || 'Falha ao iniciar o download.', 'err'); return; }

  if (isArchive) {
    toast('Download do build ' + build.name + ' iniciado.', 'ok');
  } else {
    toast('Download do build ' + build.name + ' iniciado. Ao terminar, extraia na pasta builds.', 'ok');
  }
  state.pendingBuild = build;
  state.pendingJobId = (res.job && res.job.id) || '';
  state.pendingArchive = dest;
  startPolling();
}

async function launchBuild(buildId, online) {
  if (!buildId) { toast('Selecione um build instalado primeiro.', 'warn'); return; }
  const res = await api('/api/launch', { method: 'POST', body: { buildId: buildId, online: !!online } });
  if (!res.ok) toast(res.error || 'Nao foi possivel iniciar o jogo.', 'err');
  else {
    toast('Processo do jogo iniciado.', 'ok');
    const consolePanel = document.getElementById('gameConsole');
    consolePanel.open = true;
    refreshGameConsole();
  }
}

let readinessRequest = 0;
async function refreshReadiness() {
  const id = currentPlayableBuild();
  const line = document.getElementById('gameReadiness');
  const request = ++readinessRequest;
  if (!id) { line.textContent = ''; return; }
  try {
    const data = await api('/api/launch/readiness?id=' + encodeURIComponent(id));
    if (request !== readinessRequest) return;
    const checks = [data.game ? 'Arquivos do jogo encontrados' : 'Arquivos do jogo ausentes',
      data.build ? 'Executável encontrado' : 'Executável ausente'];
    if (data.clancy) checks.push(data.directX ? 'DirectX Agility instalado' : 'DirectX Agility ausente');
    line.textContent = checks.join(' · ');
  } catch {
    if (request === readinessRequest) line.textContent = 'Diagnóstico indisponível.';
  }
}
document.getElementById('homeBuilds').addEventListener('click', () => setTimeout(refreshReadiness, 0));

async function refreshGameConsole() {
  const panel = document.getElementById('gameConsole');
  if (!panel.open) return;
  try {
    const data = await api('/api/launch/console');
    const output = document.getElementById('gameConsoleOutput');
    document.getElementById('gameConsoleTitle').textContent = data.build ? 'Console do jogo · ' + data.build : 'Console do jogo';
    const text = (data.lines || []).join('\n') || 'Aguardando o jogo.';
    if (output.textContent === text) return;
    const follow = output.scrollHeight - output.scrollTop - output.clientHeight < 24;
    output.textContent = text;
    if (follow) output.scrollTop = output.scrollHeight;
  } catch { /* The launcher may be closing. */ }
}

document.getElementById('gameConsole').addEventListener('toggle', refreshGameConsole);
setInterval(refreshGameConsole, 1000);

/* ------------------------------ markdown ------------------------------ */

function mdToHtml(md) {
  if (!md) return '';
  const esc = (s) => String(s)
    .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');

  // blocos de codigo
  const blocks = [];
  md = String(md).replace(/```([\s\S]*?)```/g, (m, code) => {
    blocks.push('<pre><code>' + esc(code.trim()) + '</code></pre>');
    return ' BLOCK' + (blocks.length - 1) + ' ';
  });

  let html = esc(md);

  // imagens, links, negrito, itálico, código inline
  html = html.replace(/!\[([^\]]*)\]\(([^)\s]+)[^)]*\)/g, (m, alt, src) =>
    '<img src="' + src + '" alt="' + alt + '" loading="lazy" />');
  html = html.replace(/\[([^\]]+)\]\(([^)\s]+)[^)]*\)/g, (m, text, href) =>
    '<a href="' + href + '" target="_blank" rel="noreferrer">' + text + '</a>');
  html = html.replace(/`([^`]+)`/g, '<code>$1</code>');
  html = html.replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>');
  html = html.replace(/(^|[^*])\*([^*\n]+)\*/g, '$1<em>$2</em>');
  html = html.replace(/^### (.*)$/gm, '<h3>$1</h3>');
  html = html.replace(/^## (.*)$/gm, '<h2>$1</h2>');
  html = html.replace(/^# (.*)$/gm, '<h1>$1</h1>');
  html = html.replace(/^&gt; (.*)$/gm, '<blockquote>$1</blockquote>');

  // listas
  html = html.replace(/(^|\n)([-*]) (.*)/g, (m, p, mark, text) => p + '<li>' + text + '</li>');
  html = html.replace(/(<li>[\s\S]*?<\/li>)(?!\s*<li>)/g, '$1</ul>');
  html = html.replace(/(<ul>)/g, '<ul>');

  // paragrafos
  html = html.split(/\n{2,}/).map(part => {
    const t = part.trim();
    if (!t) return '';
    if (/^<(h\d|ul|ol|li|pre|blockquote|img)/.test(t)) return t;
    return '<p>' + t.replace(/\n/g, '<br />') + '</p>';
  }).join('\n');

  html = html.replace(/ BLOCK(\d+) /g, (m, i) => blocks[Number(i)]);
  return html;
}

/* ------------------------------ mods ------------------------------ */

async function loadMods() {
  const grid = document.getElementById('modGrid');
  grid.classList.add('loading');
  try {
    const data = await api('/api/mods');
    state.mods = data.catalog || [];
    populateModCategories();
    state.multiplayer = data.multiplayer || [];
    const local = await api('/api/local-mods');
    state.localMods = local.mods || [];
    state.Workspace = local;
    state.installedMods = state.localMods.filter(m => m.origin === 'catalogo');
    renderMods();
    updatePlayButtons();
  } catch (e) {
    grid.innerHTML = '<div class="empty-state">Nao foi possivel carregar o catalogo de mods.</div>';
  } finally {
    grid.classList.remove('loading');
  }
}

function modCategoryLabel(value) {
  const labels = {
    menus: 'Menus', multiplayer: 'Multiplayer', graphics: 'Gráficos',
    launchers: 'Launchers', hooks: 'Hooks', fun: 'Diversão', other: 'Outros'
  };
  const key = String(value || '').trim().toLowerCase();
  return labels[key] || key.replace(/[-_]+/g, ' ').replace(/\b\w/g, letter => letter.toUpperCase()) || 'Outros';
}

function populateModCategories() {
  const select = document.getElementById('modFilterCategory');
  const selected = select.value;
  const categories = Array.from(new Set((state.mods || [])
    .map(mod => String(mod.category || '').trim().toLowerCase())
    .filter(Boolean))).sort((a, b) => modCategoryLabel(a).localeCompare(modCategoryLabel(b), 'pt-BR'));
  select.innerHTML = '<option value="">Todas as categorias</option>' + categories
    .map(category => `<option value="${esc(category)}">${esc(modCategoryLabel(category))}</option>`).join('');
  if (categories.includes(selected)) select.value = selected;
}

function normalizeModSearch(value) {
  return String(value || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().trim();
}

function modImageSources(mod, iconOnly) {
  const repo = String(mod.repo || '').replace(/^https?:\/\/(www\.)?github\.com\//i, '').replace(/\.git$/i, '');
  const owner = repo.split('/')[0];
  const ownerAvatar = owner ? `https://github.com/${encodeURIComponent(owner)}.png?size=480` : '';
  const sources = iconOnly
    ? [mod.icon, mod.avatar, ownerAvatar]
    : [mod.banner, mod.icon, mod.avatar, ownerAvatar];
  return sources.map(source => String(source || '').trim()).filter((source, index, all) =>
    source && all.indexOf(source) === index);
}

function modCategoryHue(category) {
  const value = String(category || 'other').toLowerCase();
  let hash = 0;
  for (let i = 0; i < value.length; i++) hash = ((hash << 5) - hash + value.charCodeAt(i)) | 0;
  return Math.abs(hash) % 360;
}

function modImageMarkup(mod, variant) {
  const sources = modImageSources(mod, variant === 'icon');
  const category = String(mod.category || 'other').toLowerCase().replace(/[^a-z0-9-]/g, '') || 'other';
  const label = modCategoryLabel(mod.category);
  const hue = modCategoryHue(mod.category);
  const artClass = variant === 'icon' ? 'mod-art-icon' : (variant === 'detail' ? 'mod-art-detail' : 'mod-art-card');
  if (!sources.length) return `<div class="mod-art-placeholder ${artClass} cat-${esc(category)}" style="--art-hue:${hue}"><b>${esc(label)}</b><span>Imagem indisponível</span></div>`;
  return `<img class="mod-art-image ${artClass}" src="${esc(sources[0])}" data-mod-fallbacks="${esc(JSON.stringify(sources.slice(1)))}" data-mod-category="${esc(category)}" data-mod-label="${esc(label)}" data-mod-hue="${hue}" alt="Arte de ${esc(mod.name || 'mod')}" loading="lazy" />`;
}

function wireModImages(root) {
  root.querySelectorAll('[data-mod-fallbacks]').forEach(img => {
    img.onerror = () => {
      let fallbacks = [];
      try { fallbacks = JSON.parse(img.getAttribute('data-mod-fallbacks') || '[]'); } catch (_) { }
      const next = fallbacks.shift();
      if (next) {
        img.setAttribute('data-mod-fallbacks', JSON.stringify(fallbacks));
        img.src = next;
        return;
      }
      const placeholder = document.createElement('div');
      placeholder.className = `mod-art-placeholder ${img.classList.contains('mod-art-icon') ? 'mod-art-icon' : (img.classList.contains('mod-art-detail') ? 'mod-art-detail' : 'mod-art-card')} cat-${img.getAttribute('data-mod-category') || 'other'}`;
      placeholder.style.setProperty('--art-hue', img.getAttribute('data-mod-hue') || '285');
      placeholder.innerHTML = `<b>${esc(img.getAttribute('data-mod-label') || 'Mods')}</b><span>Imagem indisponível</span>`;
      img.replaceWith(placeholder);
    };
  });
}

function renderMods() {
  const grid = document.getElementById('modGrid');
  const cat = document.getElementById('modFilterCategory').value;
  const stateFilter = document.getElementById('modFilterState').value;
  const search = normalizeModSearch(document.getElementById('modFilterSearch').value);
  const compatibilityFilter = document.getElementById('modFilterCompatibility').value;
  const sort = document.getElementById('modFilterSort').value;
  const installedIds = state.installedMods.map(m => m.id);
  const selectedBuild = (state.installedBuilds || []).find(build => build.id === state.selectedBuild);

  const strip = document.getElementById('installedMods');
  if (state.installedMods.length) {
    strip.innerHTML = state.installedMods.map(m => `
      <div class="installed-chip ${m.enabled === false ? 'disabled' : ''}">
        <span>${esc(m.name)}</span>
        <span class="x" data-uninstall="${esc(m.id)}" title="Remover">✕</span>
      </div>`).join('');
    strip.querySelectorAll('[data-uninstall]').forEach(el => {
      el.onclick = () => {
        confirmDialog('Remover mod', 'Remover "' + el.getAttribute('data-uninstall') + '"? Os arquivos sao movidos para backups/mods-removed.', async () => {
          const res = await api('/api/mods/uninstall', { method: 'POST', body: { id: el.getAttribute('data-uninstall'), removeFiles: true } });
          toast(res.ok ? res.message : (res.error || 'Falha ao remover.'), res.ok ? 'ok' : 'err');
          loadMods();
        });
      };
    });
  } else {
    strip.innerHTML = '<span class="muted">Nenhum mod instalado ainda.</span>';
  }

  let list = state.mods.slice();
  if (cat) list = list.filter(m => String(m.category || '').trim().toLowerCase() === cat);
  if (stateFilter === 'installed') list = list.filter(m => installedIds.includes(m.id));
  if (stateFilter === 'available') list = list.filter(m => !installedIds.includes(m.id));
  if (search) list = list.filter(mod => normalizeModSearch([
    mod.name, mod.repo, mod.author, mod.summary, mod.description,
    ...(Array.isArray(mod.devs) ? mod.devs : []).map(dev => dev.name)
  ].filter(Boolean).join(' ')).includes(search));
  if (compatibilityFilter === 'selected') {
    if (!selectedBuild) list = [];
    else {
      const aliases = [selectedBuild.id, selectedBuild.name].map(normalizeModSearch).filter(Boolean);
      list = list.filter(mod => (Array.isArray(mod.works) ? mod.works : []).some(work => Number(work.yes) > 0 &&
        [work.build, work.name].map(normalizeModSearch).some(value => value && aliases.includes(value))));
    }
  }
  if (sort === 'name') {
    list.sort((a, b) => String(a.name || '').localeCompare(String(b.name || ''), 'pt-BR'));
  } else {
    const originalOrder = new Map(state.mods.map((mod, index) => [mod.id, index]));
    list.sort((a, b) => {
      const metrics = ['trending', 'likes', 'endorsePoints'];
      for (const key of metrics) {
        const diff = (Number(b[key]) || 0) - (Number(a[key]) || 0);
        if (diff) return diff;
      }
      return (originalOrder.has(a.id) ? originalOrder.get(a.id) : Number.MAX_SAFE_INTEGER) -
        (originalOrder.has(b.id) ? originalOrder.get(b.id) : Number.MAX_SAFE_INTEGER);
    });
  }

  if (!list.length) {
    grid.innerHTML = compatibilityFilter === 'selected' && !selectedBuild
      ? '<div class="empty-state">Selecione uma build instalada na aba Início para filtrar compatibilidade.</div>'
      : '<div class="empty-state">Nenhum mod encontrado com esses filtros.</div>';
    return;
  }

  grid.innerHTML = list.map(mod => {
    const isInstalled = installedIds.includes(mod.id);
    const badges = [
      `<span class="badge pink">${esc(mod.category || 'outros')}</span>`,
      mod.stars ? `<span class="badge">★ ${mod.stars}</span>` : '',
      mod.likes ? `<span class="badge">${mod.likes} likes</span>` : '',
      (mod.works || []).length ? `<span class="badge ok">${mod.works.length} build(s) testado(s)</span>` : '',
      mod.licence ? `<span class="badge dim">${esc(mod.licence)}</span>` : ''
    ].join('');
    const preview = (mod.summary || mod.description || 'Sem descricao no catalogo.').slice(0, 190);
    return `
    <div class="card js-modcard" data-id="${esc(mod.id)}" style="cursor:pointer">
      ${modImageMarkup(mod, 'card')}
      <div class="card-head">
        <div>
          <div class="card-title">${esc(mod.name)}</div>
          <div class="card-author">${esc(mod.repo || '')}</div>
        </div>
        ${isInstalled ? '<span class="badge ok">instalado</span>' : ''}
      </div>
      <div class="chip-row">${badges}</div>
      <p class="card-desc">${esc(preview)}${preview.length >= 190 ? '…' : ''}</p>
      <div class="card-actions">
        ${isInstalled
          ? `<button class="ghost-btn small js-toggle" data-id="${esc(mod.id)}" data-enabled="${mod.enabled === false ? '0' : '1'}">${mod.enabled === false ? 'Ativar' : 'Desativar'}</button>
             <button class="ghost-btn small danger js-remove" data-id="${esc(mod.id)}">Remover</button>`
          : `<button class="primary-btn small js-modinstall" data-id="${esc(mod.id)}">Instalar</button>`}
        <button class="ghost-btn small js-details" data-id="${esc(mod.id)}">Detalhes</button>
        ${mod.siteUrl ? `<a class="ghost-btn small" href="${esc(mod.siteUrl)}" target="_blank" style="text-decoration:none">Site</a>` : ''}
      </div>
    </div>`;
  }).join('');

  wireModImages(grid);

  grid.querySelectorAll('.js-details').forEach(btn => {
    btn.onclick = (e) => { e.stopPropagation(); openModDetail(btn.getAttribute('data-id')); };
  });
  grid.querySelectorAll('.js-modcard').forEach(card => {
    card.onclick = () => openModDetail(card.getAttribute('data-id'));
  });

  grid.querySelectorAll('.js-modinstall').forEach(btn => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-id');
      btn.disabled = true;
      const res = await api('/api/mods/install', { method: 'POST', body: { id: id, targetBuild: state.targetBuild } });
      toast(res.ok ? (res.message || 'Instalando...') : (res.error || 'Falha ao instalar.'), res.ok ? 'ok' : 'err');
      if (res.ok) startPolling();
      setTimeout(loadMods, 1500);
    };
  });
  grid.querySelectorAll('.js-toggle').forEach(btn => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-id');
      const enabled = btn.getAttribute('data-enabled') !== '1';
      const res = await api('/api/local-mods/toggle', { method: 'POST', body: { id: id, enabled: enabled } });
      toast(res.ok ? (enabled ? 'Mod ativado.' : 'Mod desativado.') : (res.error || 'Falha.'), res.ok ? 'ok' : 'err');
      loadMods();
      loadLocalMods();
    };
  });
  grid.querySelectorAll('.js-remove').forEach(btn => {
    btn.onclick = () => {
      const id = btn.getAttribute('data-id');
      confirmDialog('Remover mod', 'Remover "' + id + '"? Os arquivos vao para backups/mods-removed.', async () => {
        const res = await api('/api/local-mods/remove', { method: 'POST', body: { id: id } });
        toast(res.ok ? res.message : (res.error || 'Falha.'), res.ok ? 'ok' : 'err');
        loadMods();
        loadLocalMods();
      });
    };
  });
}

/* ------------------------------ detalhe do mod ------------------------------ */

let currentMod = null;

function openModDetail(id) {
  const mod = state.mods.find(m => m.id === id);
  if (!mod) return;
  currentMod = mod;

  const installedIds = state.installedMods.map(m => m.id);
  const isInstalled = installedIds.includes(mod.id);
  const gallery = mod.gallery || [];
  const devs = (mod.devs || []).filter(d => d.comment || d.name);
  const works = mod.works || [];

  const detail = document.getElementById('modDetail');
  detail.innerHTML = `
    ${modImageMarkup(mod, 'detail')}
    <div class="mod-head">
      ${modImageMarkup(mod, 'icon')}
      <div>
        <h3>${esc(mod.name)}</h3>
        <div class="mod-repo">${esc(mod.repo || '')} · ${esc(mod.category || 'outros')} ${mod.licence ? '· ' + esc(mod.licence) : ''}</div>
      </div>
    </div>
    <p class="mod-summary">${esc(mod.summary || mod.description || '')}</p>
    ${works.length ? `<div class="chip-row" style="margin-bottom:10px">${works.map(w =>
      `<span class="badge ${w.yes > 0 ? 'ok' : 'warn'}">${esc(w.name || w.build)}: ${w.yes}✓ / ${w.n||0}✗</span>`).join('')}</div>` : ''}
    ${gallery.length ? `<div class="mod-gallery">${gallery.map(g =>
      `<img src="${esc(g.src)}" alt="${esc(g.caption || '')}" title="${esc(g.caption || '')}" loading="lazy" />`).join('')}</div>` : ''}
    <div class="mod-body">${mdToHtml(mod.body || mod.description || '')}</div>
    ${devs.length ? `<div class="mod-devs">${devs.map(d =>
      `<div class="mod-dev">${d.avatar ? `<img src="${esc(d.avatar)}" alt="" />` : ''}<div><b>${esc(d.name || 'Mod Dev')}</b><br />${esc(d.comment || '')}</div></div>`).join('')}</div>` : ''}
  `;
  wireModImages(detail);

  document.getElementById('modInstall').textContent = isInstalled ? 'Instalado' : 'Instalar';
  document.getElementById('modInstall').disabled = isInstalled;
  document.getElementById('modBackdrop').classList.remove('hidden');
}

document.getElementById('modClose').onclick = () => document.getElementById('modBackdrop').classList.add('hidden');
document.getElementById('modBackdrop').onclick = (e) => {
  if (e.target.id === 'modBackdrop') document.getElementById('modBackdrop').classList.add('hidden');
};
document.getElementById('modSite').onclick = () => {
  if (currentMod && currentMod.siteUrl) window.open(currentMod.siteUrl, '_blank');
};
document.getElementById('modRepo').onclick = () => {
  if (currentMod && currentMod.repoUrl) window.open(currentMod.repoUrl, '_blank');
};
document.getElementById('modInstall').onclick = async () => {
  if (!currentMod) return;
  const id = currentMod.id;
  const res = await api('/api/mods/install', { method: 'POST', body: { id: id, targetBuild: state.targetBuild } });
  toast(res.ok ? (res.message || 'Instalando...') : (res.error || 'Falha ao instalar.'), res.ok ? 'ok' : 'err');
  if (res.ok) { startPolling(); document.getElementById('modBackdrop').classList.add('hidden'); }
};

/* ------------------------------ meus mods (locais) ------------------------------ */

async function loadLocalMods() {
  const grid = document.getElementById('localModsGrid');
  grid.classList.add('loading');
  try {
    const data = await api('/api/local-mods');
    state.localMods = data.mods || [];
    state.Workspace = data;
    renderLocalMods();
  } catch (e) {
    grid.innerHTML = '<div class="empty-state">Nao foi possivel ler os mods locais.</div>';
  } finally {
    grid.classList.remove('loading');
  }
}

function renderLocalMods() {
  const grid = document.getElementById('localModsGrid');
  const mods = state.localMods || [];
  if (!mods.length) {
    grid.innerHTML = `<div class="empty-state">
      Nenhum mod local ainda.<br />
      Use <b>Importar mod</b> para trazer um .zip ou uma pasta, ou rode a migracao para trazer os mods do Haru.
      <br /><span style="color:var(--ink-faint)">Pasta: ${esc(Workspace.localFolder || '')}</span>
    </div>`;
    return;
  }

  grid.innerHTML = mods.map(mod => `
    <div class="card local-mod-card">
      <div class="card-head">
        <div>
          <div class="card-title">${esc(mod.name)}</div>
          <div class="card-author">${esc(mod.origin === 'local' ? 'mod local' : 'do catalogo')} ${mod.version ? '· ' + esc(mod.version) : ''}</div>
        </div>
        <span class="badge ${mod.enabled ? 'ok' : 'dim'}">${mod.enabled ? 'ativo' : 'desativado'}</span>
      </div>
      ${mod.description ? `<p class="card-desc">${esc(mod.description.slice(0, 220))}</p>` : ''}
      <div class="chip-row">
        <span class="badge">${mod.files} arquivos</span>
        <span class="badge">${bytes(mod.size)}</span>
        ${mod.repo ? `<span class="badge dim">${esc(mod.repo)}</span>` : ''}
      </div>
      <div class="local-path">${esc(mod.path)}</div>
      <div class="card-actions">
        <button class="ghost-btn small js-local-toggle" data-id="${esc(mod.id)}" data-enabled="${mod.enabled ? '0' : '1'}">${mod.enabled ? 'Desativar' : 'Ativar'}</button>
        <button class="ghost-btn small danger js-local-remove" data-id="${esc(mod.id)}">Remover</button>
        <button class="ghost-btn small js-local-open" data-path="${esc(mod.path)}">Abrir pasta</button>
      </div>
    </div>`).join('');

  grid.querySelectorAll('.js-local-toggle').forEach(btn => {
    btn.onclick = async () => {
      const id = btn.getAttribute('data-id');
      const enabled = btn.getAttribute('data-enabled') !== '1';
      const res = await api('/api/local-mods/toggle', { method: 'POST', body: { id: id, enabled: enabled } });
      toast(res.ok ? (enabled ? 'Mod ativado.' : 'Mod desativado.') : (res.error || 'Falha.'), res.ok ? 'ok' : 'err');
      loadLocalMods();
    };
  });

  grid.querySelectorAll('.js-local-remove').forEach(btn => {
    btn.onclick = () => {
      const id = btn.getAttribute('data-id');
      confirmDialog('Remover mod', 'Remover "' + id + '"? O conteudo vai para backups/mods-removed (nao e apagado).', async () => {
        const res = await api('/api/local-mods/remove', { method: 'POST', body: { id: id } });
        toast(res.ok ? res.message : (res.error || 'Falha ao remover.'), res.ok ? 'ok' : 'err');
        loadLocalMods();
      });
    };
  });

  grid.querySelectorAll('.js-local-open').forEach(btn => {
    btn.onclick = async () => {
      const res = await api('/api/open-path', { method: 'POST', body: { path: btn.getAttribute('data-path') } });
      if (!res.ok) toast(res.error || 'Nao foi possivel abrir.', 'err');
    };
  });
}

document.getElementById('btnImportMod').onclick = async () => {
  const path = window.prompt('Caminho do .zip ou da pasta do mod:\n(ex: D:\\GTA VI\\Mods Haru\\HaruMenu\\release)');
  if (!path) return;
  const name = window.prompt('Nome do mod (opcional):') || '';
  const res = await api('/api/local-mods/import', { method: 'POST', body: { path: path, name: name, description: '' } });
  toast(res.ok ? res.message : (res.error || 'Falha ao importar.'), res.ok ? 'ok' : 'err');
  loadLocalMods();
};

document.getElementById('btnScanLocal').onclick = () => {
  toast('Os mods ficam em mods/local/<id>/ com o conteudo em payload/.', 'ok');
  loadLocalMods();
};

/* ------------------------------ migracao ------------------------------ */

async function loadMigration() {
  try {
    const sources = await api('/api/migration/sources');
    renderMigrationSources(sources.sources || []);
    const plan = await api('/api/migration/plan');
    renderMigrationPlan(plan.items || []);
    const map = await api('/api/workspace/map');
    renderFolderMap(map.folders || []);
  } catch (e) { console.error(e); }
}

function renderMigrationSources(sources) {
  const box = document.getElementById('migrationSources');
  box.innerHTML = sources.map(s => `
    <div class="spec-row">
      <span class="k">${esc(s.name)}<br /><span style="color:var(--ink-faint)">${esc(s.root || 'nao encontrado')}</span></span>
      <span class="v ${s.detected ? 'good' : 'warn'}">${s.detected ? 'detectado' : 'ausente'}</span>
    </div>
    ${s.notes ? `<div class="card-desc" style="padding:0 12px 8px">${esc(s.notes)}</div>` : ''}
  `).join('');
}

function renderMigrationPlan(items) {
  const box = document.getElementById('migrationPlan');
  if (!items.length) {
    box.innerHTML = '<div class="empty-state">Nada a migrar: nenhuma origem foi encontrada.</div>';
    return;
  }
  const groups = {};
  items.forEach(i => { (groups[i.group] = groups[i.group] || []).push(i); });
  const labels = { saves: 'Saves', mods: 'Mods', config: 'Teclas e perfil', build: 'Builds e graficos', backups: 'Backups' };
  box.innerHTML = Object.keys(groups).map(g => `
    <div class="spec-row" style="flex-direction:column;align-items:stretch;gap:6px">
      <span class="k" style="color:var(--pink-soft);letter-spacing:1.4px">${esc(labels[g] || g)}</span>
      ${groups[g].map(i => `
        <div style="display:flex;justify-content:space-between;gap:10px;font-size:12px">
          <span>${esc(i.kind)}</span>
          <span style="color:var(--ink-faint)">${bytes(i.bytes)} · ${i.files} arq${i.exists ? ' · ja existe' : ''}</span>
        </div>`).join('')}
    </div>`).join('');
}

function renderFolderMap(folders) {
  const box = document.getElementById('folderMap');
  box.innerHTML = folders.map(f => `
    <div class="map-card">
      <b>${esc(f.folder)}</b>
      <p>${esc(f.what)}</p>
      <div class="map-path">${esc(f.path)}</div>
      ${(f.inside || []).length ? `<div class="map-inside">${f.inside.map(x => esc(x)).join(' · ')}</div>` : ''}
    </div>`).join('');
}

document.getElementById('btnRunMigration').onclick = () => {
  confirmDialog('Executar migracao',
    'Vai copiar saves, mods, teclas e configuracoes do Haru Launcher para a organizacao nova. Nada e apagado na origem.',
    async () => {
      const res = await api('/api/migration/run', { method: 'POST', body: {} });
      const panel = document.getElementById('migrationResultPanel');
      panel.style.display = 'block';
      const box = document.getElementById('migrationResult');
      box.innerHTML = `
        <div class="spec-row"><span class="k">Copiados</span><span class="v good">${res.ok_count}</span></div>
        <div class="spec-row"><span class="k">Ignorados</span><span class="v">${res.skipped}</span></div>
        <div class="spec-row"><span class="k">Erros</span><span class="v ${res.failed ? 'bad' : 'good'}">${res.failed}</span></div>
        <div class="spec-row"><span class="k">Relatorio</span><span class="v accent">${esc(res.reportMd || '')}</span></div>
        ${(res.items || []).filter(i => i.status === 'erro').map(i => `
          <div class="spec-row"><span class="k">${esc(i.kind)}</span><span class="v bad">${esc(i.error || 'erro')}</span></div>`).join('')}`;
      toast(res.failed ? 'Migracao concluida com erros.' : 'Migracao concluida.', res.failed ? 'warn' : 'ok');
      loadMigration();
      loadLocalMods();
    });
};

document.getElementById('btnOpenMap').onclick = () => {
  api('/api/workspace/map').then(map => {
    api('/api/open-path', { method: 'POST', body: { path: map.doc } });
  });
};

/* ------------------------------ saves ------------------------------ */

async function loadSaves() {
  renderSaveTransfer();
  try {
    const data = await api('/api/saves');
    state.saves = data.roots || [];
    state.backups = data.backups || [];
    renderSaves();
    renderBackups();
  } catch (e) { console.error(e); }
}

function renderSaveTransfer() {
  const box = document.getElementById('saveTransfer');
  const builds = state.installedBuilds.filter(build => build.exeExists && build.saveTransfer);
  if (builds.length < 2) { box.textContent = 'Instale duas builds compatíveis para transferir saves.'; return; }
  const options = builds.map(build => `<option value="${esc(build.id)}">${esc(build.name)}</option>`).join('');
  box.innerHTML = `<label>Origem <select class="select" data-from>${options}</select></label>
    <label>Destino <select class="select" data-to>${options}</select></label>
    <button class="ghost-btn">Transferir saves</button>`;
  box.querySelector('[data-to]').selectedIndex = 1;
  box.querySelector('button').onclick = () => {
    const from = box.querySelector('[data-from]').value;
    const to = box.querySelector('[data-to]').value;
    if (from === to) { toast('Escolha duas builds diferentes.', 'warn'); return; }
    const label = builds.find(build => build.id === to).name;
    confirmDialog('Transferir saves', 'Substituir o perfil de ' + label + '? O perfil anterior será guardado em backup.', async () => {
      try {
        const result = await api('/api/saves/transfer', { method: 'POST', body: { from, to } });
        toast(result.ok ? result.message : result.error, result.ok ? 'ok' : 'err');
        if (result.ok) {
          await loadSaves();
          const open = document.createElement('button');
          open.className = 'ghost-btn';
          open.textContent = 'Abrir pasta do backup';
          open.onclick = () => api('/api/open-path', { method: 'POST', body: { path: result.backup } });
          box.appendChild(open);
        }
      } catch { toast('Não foi possível transferir os saves.', 'err'); }
    });
  };
}

function renderSaves() {
  const box = document.getElementById('saveList');
  if (!state.saves.length) {
    box.innerHTML = '<div class="empty-state">Nenhuma pasta de save encontrada. O launcher procura em Documents/Rockstar Games.</div>';
    return;
  }
  box.innerHTML = state.saves.map(group => `
    <div class="spec-row" style="flex-direction:column;align-items:stretch;gap:8px">
      <div style="display:flex;justify-content:space-between;align-items:center">
        <span class="k" title="${esc(group.root)}">${esc(group.root.split(/[\\/]/).slice(-3).join(' / '))}</span>
        <span class="v accent">${group.count || 0} arquivos</span>
      </div>
      ${(group.files || []).slice(0, 8).map(f => `
        <label style="display:flex;gap:9px;align-items:center;font-size:12.5px;color:var(--ink-dim)">
          <input type="checkbox" class="save-check" value="${esc(f.id)}" />
          <span style="flex:1">${esc(f.relative)}</span>
          <span style="color:var(--ink-faint)">${bytes(f.size)} · ${esc(f.modified)}</span>
        </label>`).join('')}
    </div>`).join('');
}

function renderBackups() {
  const box = document.getElementById('backupList');
  if (!state.backups.length) {
    box.innerHTML = '<div class="empty-state">Nenhum backup ainda.</div>';
    return;
  }
  box.innerHTML = state.backups.map(b => `
    <div class="spec-row">
      <span class="k">${esc(b.name)}<br /><span style="color:var(--ink-faint)">${esc(b.createdAt)}</span></span>
      <span style="display:flex;gap:8px;align-items:center">
        <span class="v">${bytes(b.size)}</span>
        <button class="ghost-btn small js-restore" data-name="${esc(b.name)}">Restaurar</button>
        <button class="ghost-btn small danger js-delbackup" data-name="${esc(b.name)}">✕</button>
      </span>
    </div>`).join('');

  box.querySelectorAll('.js-restore').forEach(btn => {
    btn.onclick = () => {
      const name = btn.getAttribute('data-name');
      confirmDialog('Restaurar backup', 'Restaurar "' + name + '"? O estado atual sera salvo antes.', async () => {
        const res = await api('/api/saves/restore', { method: 'POST', body: { name: name } });
        toast(res.ok ? res.message : (res.error || 'Falha ao restaurar.'), res.ok ? 'ok' : 'err');
        loadSaves();
      });
    };
  });
  box.querySelectorAll('.js-delbackup').forEach(btn => {
    btn.onclick = async () => {
      await api('/api/backups/delete', { method: 'POST', body: { name: btn.getAttribute('data-name') } });
      loadSaves();
    };
  });
}

/* ------------------------------ controls ------------------------------ */

const KEYBOARD_LAYOUT = [
  ['`', '1', '2', '3', '4', '5', '6', '7', '8', '9', '0', '-', '=', { label: 'Backspace', wide: true }],
  [{ label: 'Tab', wide: true }, 'Q', 'W', 'E', 'R', 'T', 'Y', 'U', 'I', 'O', 'P', '[', ']', { label: '\\', wide: true }],
  [{ label: 'Caps', wider: true }, 'A', 'S', 'D', 'F', 'G', 'H', 'J', 'K', 'L', ';', "'", { label: 'Enter', wider: true }],
  [{ label: 'Shift', wider: true }, 'Z', 'X', 'C', 'V', 'B', 'N', 'M', ',', '.', '/', { label: 'Shift', wider: true }],
  [{ label: 'Ctrl', wide: true }, { label: 'Win', wide: true }, { label: 'Alt', wide: true }, { label: 'Space', space: true }, { label: 'Alt', wide: true }, { label: 'Ctrl', wide: true }],
  [{ label: 'Insert' }, { label: 'Home' }, { label: 'PgUp' }, { label: 'Delete' }, { label: 'End' }, { label: 'PgDn' },
  { label: '←' }, { label: '↑' }, { label: '↓' }, { label: '→' }]
];

async function loadBinds() {
  try {
    const data = await api('/api/binds');
    state.binds = data.actions || [];
    renderBinds();
    renderPreview();
  } catch (e) { console.error(e); }
  try {
    const imported = await api('/api/binds/imported');
    renderImportedBinds(imported.schemes || []);
  } catch (e) { }
}

function renderImportedBinds(schemes) {
  const box = document.getElementById('importedBinds');
  if (!schemes.length) {
    box.innerHTML = '<div class="empty-state">Nenhum esquema importado ainda. Rode a migracao na aba Migracao.</div>';
    return;
  }
  box.innerHTML = schemes.map((s, i) => `
    <details class="imported-item" ${i === 0 ? 'open' : ''}>
      <summary>
        <span>${esc(s.name)}</span>
        <span class="muted">${esc(s.origin || '')}</span>
        <button class="ghost-btn small js-open-scheme" data-path="${esc(s.path)}">Abrir</button>
      </summary>
      <pre class="scheme-body">${esc(s.content)}</pre>
    </details>`).join('');

  box.querySelectorAll('.js-open-scheme').forEach(btn => {
    btn.onclick = async (e) => {
      e.preventDefault();
      const res = await api('/api/open-path', { method: 'POST', body: { path: btn.getAttribute('data-path') } });
      if (!res.ok) toast(res.error || 'Nao foi possivel abrir.', 'err');
    };
  });
}

function renderBinds() {
  const box = document.getElementById('bindList');
  const ctx = document.getElementById('bindContext').value;
  const list = state.binds.filter(b => (b.context || 'onfoot') === ctx);

  box.innerHTML = list.map(b => `
    <div class="bind-row" data-id="${esc(b.id)}">
      <div class="name">${esc(b.label)}<small>${esc(b.context)}</small></div>
      <button class="bind-btn js-bind ${b.keyboard ? '' : 'empty'}" data-id="${esc(b.id)}" data-type="keyboard">${esc(b.keyboard || 'vazio')}</button>
      <button class="bind-btn js-bind ${b.mouse ? '' : 'empty'}" data-id="${esc(b.id)}" data-type="mouse">${esc(b.mouse || 'vazio')}</button>
      <button class="bind-btn js-bind ${b.gamepad ? '' : 'empty'}" data-id="${esc(b.id)}" data-type="gamepad">${esc(b.gamepad || 'vazio')}</button>
    </div>`).join('');

  box.querySelectorAll('.js-bind').forEach(btn => {
    btn.onclick = () => startCapture(btn.getAttribute('data-id'), btn.getAttribute('data-type'));
  });
}

function startCapture(id, type) {
  if (state.capturing) {
    const prev = document.querySelector('.bind-btn.active');
    if (prev) prev.classList.remove('active');
  }
  state.capturing = { id: id, type: type };
  const btn = document.querySelector(`.bind-btn[data-id="${id}"][data-type="${type}"]`);
  if (btn) btn.classList.add('active');
  document.querySelectorAll('.bind-row').forEach(r => r.classList.remove('capturing'));
  const row = document.querySelector(`.bind-row[data-id="${id}"]`);
  if (row) row.classList.add('capturing');

  const hint = document.getElementById('captureHint');
  hint.classList.add('active');
  hint.textContent = type === 'keyboard'
    ? 'Pressione uma tecla (Esc cancela)'
    : type === 'mouse'
      ? 'Clique em um botao do mouse (Esc cancela)'
      : 'Pressione um botao do controle (Esc cancela)';
}

function keyLabel(code, key) {
  if (!code) return key;
  if (code === 'Space') return 'Space';
  if (code.startsWith('Key')) return code.slice(3);
  if (code.startsWith('Digit')) return code.slice(5);
  if (code.startsWith('Arrow')) return code.slice(5).toUpperCase();
  if (code === 'ControlLeft' || code === 'ControlRight') return 'Ctrl';
  if (code === 'ShiftLeft' || code === 'ShiftRight') return 'Shift';
  if (code === 'AltLeft' || code === 'AltRight') return 'Alt';
  return (key || code).toUpperCase();
}

document.addEventListener('keydown', (e) => {
  if (!state.capturing) return;
  if (e.code === 'Escape') { cancelCapture(); return; }
  e.preventDefault();
  const cap = state.capturing;
  if (cap.type !== 'keyboard' && cap.type !== 'gamepad') return;

  const label = keyLabel(e.code, e.key);
  applyBinding(cap.id, cap.type, label);
});

document.addEventListener('mousedown', (e) => {
  if (!state.capturing || state.capturing.type !== 'mouse') return;
  e.preventDefault();
  const names = { 0: 'Left Button', 1: 'Middle Button', 2: 'Right Button' };
  applyBinding(state.capturing.id, 'mouse', names[e.button] || 'Button ' + e.button);
});

function cancelCapture() {
  if (!state.capturing) return;
  const btn = document.querySelector('.bind-btn.active');
  if (btn) btn.classList.remove('active');
  document.querySelectorAll('.bind-row').forEach(r => r.classList.remove('capturing'));
  const hint = document.getElementById('captureHint');
  hint.classList.remove('active');
  hint.textContent = 'Selecione uma acao para recomecar.';
  state.capturing = null;
}

function applyBinding(id, type, value) {
  const action = state.binds.find(b => b.id === id);
  if (!action) return;
  action[type === 'keyboard' ? 'keyboard' : type === 'mouse' ? 'mouse' : 'gamepad'] = value;
  cancelCapture();
  renderBinds();
  renderPreview();
  saveBinds();
}

async function saveBinds() {
  await api('/api/binds', { method: 'POST', body: { bindings: state.binds } });
}

function renderPreview() {
  const box = document.getElementById('keyboardPreview');
  const lit = new Set();
  state.binds.forEach(b => {
    if (!b.keyboard) return;
    b.keyboard.split(/[\s,+]+/).filter(Boolean).forEach(k => lit.add(k.toUpperCase()));
  });

  box.innerHTML = KEYBOARD_LAYOUT.map(row => `
    <div class="kb-row">${row.map(k => {
      const spec = typeof k === 'string' ? { label: k } : k;
      const cls = (spec.space ? 'space ' : spec.wider ? 'wider ' : spec.wide ? 'wide ' : '') +
        (lit.has(spec.label.toUpperCase()) ? 'lit' : '');
      return `<div class="key ${cls}">${esc(spec.label)}</div>`;
    }).join('')}</div>`).join('');

  const mouse = document.getElementById('mousePreview');
  const mouseLit = { left: false, right: false, wheel: false };
  state.binds.forEach(b => {
    if (!b.mouse) return;
    const m = b.mouse.toLowerCase();
    if (m.includes('left')) mouseLit.left = true;
    if (m.includes('right')) mouseLit.right = true;
    if (m.includes('wheel') || m.includes('scroll')) mouseLit.wheel = true;
  });

  mouse.innerHTML = `
    <div class="mouse-body">
      <div class="mouse-half left ${mouseLit.left ? 'lit' : ''}"></div>
      <div class="mouse-half right ${mouseLit.right ? 'lit' : ''}"></div>
      <div class="mouse-wheel ${mouseLit.wheel ? 'lit' : ''}"></div>
    </div>
    <div class="mouse-label">mouse</div>`;
}

/* ------------------------------ graphics ------------------------------ */

async function loadGraphics() {
  try {
    const data = await api('/api/graphics');
    state.presets = data.presets || [];
    state.suggestedPreset = data.suggested || '';
    renderPresets();
    renderBuildSelect();
  } catch (e) { console.error(e); }
}

function renderPresets() {
  const box = document.getElementById('presetGrid');
  box.innerHTML = state.presets.map(p => {
    const suggested = p.id === state.suggestedPreset;
    return `
    <div class="card ${suggested ? 'best' : ''}">
      <div class="card-head">
        <div>
          <div class="card-title">${esc(p.label)}</div>
          <div class="card-author">${p.width} x ${p.height} · escala ${p.renderScale}%</div>
        </div>
        ${suggested ? '<span class="badge pink">sugerido</span>' : '<span class="badge">preset</span>'}
      </div>
      <div class="chip-row">
        <span class="badge">${esc(p.shadowQuality)} sombras</span>
        <span class="badge">${esc(p.reflectionQuality)} reflexos</span>
        <span class="badge">${p.rayTracing ? 'RT ligado' : 'RT desligado'}</span>
        <span class="badge">${esc(p.upscaler.toUpperCase())}</span>
        ${p.frameGen !== 'off' ? `<span class="badge ok">frame gen ${esc(p.frameGen)}</span>` : ''}
        <span class="badge">alvo ${p.targetFps} fps</span>
      </div>
      <p class="card-desc">${esc(p.notes)}</p>
      <div class="card-actions">
        <button class="primary-btn small js-preset" data-id="${esc(p.id)}">Aplicar</button>
        <button class="ghost-btn small js-export-preset" data-id="${esc(p.id)}">Exportar preset</button>
      </div>
    </div>`;
  }).join('');

  box.querySelectorAll('.js-preset').forEach(btn => {
    btn.onclick = async () => {
      const res = await api('/api/graphics/apply', {
        method: 'POST',
        body: { preset: btn.getAttribute('data-id'), buildId: document.getElementById('graphicsTargetBuild').value }
      });
      toast(res.ok ? res.message : (res.error || 'Nao foi possivel aplicar.'), res.ok ? 'ok' : 'warn');
    };
  });
  box.querySelectorAll('.js-export-preset').forEach(btn => {
    btn.onclick = () => exportProfile('graphics-preset', { preset: btn.dataset.id });
  });
}

function renderBuildSelect() {
  const sel = document.getElementById('graphicsTargetBuild');
  const options = ['<option value="">Sem build (usa a pasta de saves)</option>']
    .concat(state.installedBuilds.map(b => `<option value="${esc(b.id)}">${esc(b.name)}</option>`));
  sel.innerHTML = options.join('');
  if (state.selectedBuild) sel.value = state.selectedBuild;
}

/* ------------------------------ optimizer ------------------------------ */

async function loadOptimizer() {
  try {
    const data = await api('/api/optimizer');
    state.optimizer = data;
    renderOptimizer(data);
    refreshWarmup();
  } catch (e) { console.error(e); }
}

function renderOptimizer(data) {
  const ram = data.ram || {};
  document.getElementById('ramPanel').innerHTML = `
    <div class="spec-row"><span class="k">Total</span><span class="v">${Math.round((ram.totalMb || 0) / 1024)} GB</span></div>
    <div class="spec-row"><span class="k">Em uso</span><span class="v ${ram.loadPercent > 85 ? 'bad' : ram.loadPercent > 70 ? 'warn' : 'good'}">${ram.loadPercent || 0}%</span></div>
    <div class="spec-row"><span class="k">Livre</span><span class="v accent">${Math.round((ram.availableMb || 0) / 1024)} GB</span></div>
    <div class="spec-row"><span class="k">Arquivo de paginacao</span><span class="v">${Math.round((ram.pageFileTotalMb || 0) / 1024)} GB</span></div>
    <div class="spec-row"><span class="k">Plano de energia</span><span class="v ${data.power && data.power.highPerformance ? 'good' : 'warn'}">${data.power && data.power.highPerformance ? 'Alto desempenho' : 'Equilibrado'}</span></div>
    <div class="spec-row"><span class="k">Game Mode</span><span class="v ${data.gameMode ? 'good' : 'warn'}">${data.gameMode ? 'Ligado' : 'Desligado'}</span></div>`;

  renderPipelinePanel(data.pipelines || {});
  document.getElementById('optimizeTips').innerHTML = (data.tips || []).map(t => `
    <div class="tip sev-${esc(t.severity)}"><div><b>${esc(t.title)}</b><p>${esc(t.body)}</p></div></div>`).join('');
}

function renderPipelinePanel(pipe, warm = {}) {
  document.getElementById('pipelinePanel').innerHTML = `
    <div class="spec-row"><span class="k">Cache de pipelines</span><span class="v accent">${bytes(pipe.totalSize || 0)}</span></div>
    <div class="spec-row"><span class="k">Arquivos</span><span class="v">${pipe.totalFiles || 0}</span></div>
    <div class="spec-row"><span class="k">Pré-compilação</span><span class="v ${warm.running ? 'warn' : ''}">${esc(warm.status || 'aguardando')}${warm.running ? ' · ' + Math.floor(warm.elapsedSeconds || 0) + ' s' : ''}</span></div>
    <div class="spec-row"><span class="k">Última gravação no cache</span><span class="v">${pipe.lastActivity ? new Date(pipe.lastActivity).toLocaleString('pt-BR') : 'sem registro'}</span></div>
    ${(pipe.folders || []).slice(0, 3).map(f => `<div class="spec-row"><span class="k" title="${esc(f.path)}">${esc(f.path.split(/[\\/]/).slice(-2).join('/'))}</span><span class="v">${bytes(f.size)}</span></div>`).join('')}`;

}

/* ------------------------------ downloads ------------------------------ */

async function loadDownloads() {
  try {
    const data = await api('/api/downloads');
    state.downloads = data.downloads || [];
    renderDownloads();
  } catch (e) { console.error(e); }
}

function renderDownloads() {
  const box = document.getElementById('downloadList');
  if (!state.downloads.length) {
    box.innerHTML = '<div class="empty-state">Nenhum download por aqui ainda.</div>';
    return;
  }
  box.innerHTML = state.downloads.map(d => `
    <div class="download">
      <div>
        <div class="dl-name">${esc(d.label)}</div>
        <div class="dl-meta">${bytes(d.bytes)}${d.total ? ' de ' + bytes(d.total) : ''}${d.speed ? ' · ' + bytes(d.speed) + '/s' : ''}${d.etaSeconds ? ' · faltam ' + Math.round(d.etaSeconds) + 's' : ''}</div>
      </div>
      <div class="progress"><i style="width:${d.percent || 0}%"></i></div>
      <div class="dl-status ${esc(d.status)}">${esc(d.status)}${d.status === 'downloading' || d.status === 'queued' ? ` <button class="ghost-btn small js-cancel" data-id="${esc(d.id)}">✕</button>` : ''}</div>
    </div>`).join('');

  box.querySelectorAll('.js-cancel').forEach(btn => {
    btn.onclick = async () => {
      await api('/api/downloads/cancel', { method: 'POST', body: { id: btn.getAttribute('data-id') } });
      loadDownloads();
    };
  });
}

function startPolling() {
  if (state.pollTimer) return;
  state.pollTimer = setInterval(async () => {
    try {
      const data = await api('/api/downloads');
      state.downloads = data.downloads || [];
      renderDownloads();
      const active = state.downloads.find(d => d.status === 'downloading' || d.status === 'queued');
      if (!active) {
        clearInterval(state.pollTimer);
        state.pollTimer = null;
        try { await registerPendingBuild(); }
        catch { toast('A instalação não pôde ser concluída.', 'err'); }
        loadMods();
        loadBuilds();
      }
    } catch (e) {}
  }, 900);
}

async function registerPendingBuild() {
  const build = state.pendingBuild;
  if (!build || !state.pendingJobId) return;
  const job = state.downloads.find(d => d.id === state.pendingJobId);
  if (!job || job.status !== 'done') {
    if (job && ['error', 'canceled'].includes(job.status)) {
      state.pendingBuild = null;
      state.pendingJobId = '';
      toast('Download interrompido. Você pode tentar novamente.', 'warn');
    }
    return;
  }

  state.pendingBuild = null;
  state.pendingJobId = '';

  const res = await api('/api/builds/install', {
    method: 'POST',
    body: {
      id: build.id,
      name: build.name,
      archive: state.pendingArchive,
      sourceUrl: build.repoUrl || '',
      repoUrl: build.repoUrl || '',
      version: build.version || '',
      archiveSha256: build.archiveSha256 || ''
    }
  });
  if (res.ok && res.warning) toast(res.warning, 'warn');
  else if (res.ok) toast('Build registrada: ' + res.message, 'ok');
  else toast(res.error || 'Nao foi possivel registrar a build.', 'err');
  if (res.ok && !res.warning && build.autoPlay) await launchBuild(res.id, false);
}

/* ------------------------------ actions ------------------------------ */

function currentPlayableBuild() {
  const list = state.installedBuilds || [];
  const sel = list.find(b => b.id === state.selectedBuild);
  if (sel && sel.exeExists) return sel.id;
  const playable = list.find(b => b.exeExists);
  return playable ? playable.id : (state.selectedBuild || (list[0] && list[0].id));
}

document.getElementById('btnPlay').onclick = () => {
  launchBuild(currentPlayableBuild(), false);
};

document.getElementById('btnPlayOnline').onclick = () => {
  launchBuild(currentPlayableBuild(), true);
};

document.getElementById('btnOpenBuilds').onclick = () => {
  const tab = document.querySelector('.tab[data-view="builds"]');
  if (tab) tab.click();
};

document.getElementById('btnRefreshAll').onclick = async () => {
  toast('Atualizando trackers...');
  await loadBuilds(true);
  await loadMods();
  toast('Atualizado.', 'ok');
};

document.getElementById('btnRefreshBuilds').onclick = () => loadBuilds(true);
document.getElementById('btnCheckUpdates').onclick = () => checkUpdates(true);

document.getElementById('btnOpenFolder').onclick = async () => {
  const res = await api('/api/open-folder', { method: 'POST' });
  toast(res.ok ? 'Pasta aberta.' : (res.error || 'Nao foi possivel abrir a pasta.'), res.ok ? 'ok' : 'err');
};

document.getElementById('buildFilterVendor').onchange = renderBuilds;
document.getElementById('modFilterCategory').onchange = renderMods;
document.getElementById('modFilterState').onchange = renderMods;
document.getElementById('modFilterCompatibility').onchange = renderMods;
document.getElementById('modFilterSort').onchange = renderMods;
document.getElementById('modFilterSearch').oninput = renderMods;
document.querySelectorAll('[data-build-source]').forEach(btn => {
  btn.onclick = () => {
    state.buildSourceFilter = btn.getAttribute('data-build-source') || 'all';
    renderBuilds();
  };
});
document.getElementById('bindContext').onchange = renderBinds;

document.getElementById('btnExportBinds').onclick = async () => {
  try {
    const data = await api('/api/binds');
    exportProfile('bindings', data.actions || []);
  } catch { toast('Não foi possível exportar os atalhos.', 'err'); }
};
document.getElementById('btnImportBinds').onclick = () => importProfile('bindings', async bindings => {
  if (!Array.isArray(bindings) || !bindings.length || bindings.length > 100) throw new Error();
  const keys = ['keyboard', 'mouse', 'gamepad'];
  if (bindings.some(row => !row || typeof row.id !== 'string' || keys.some(key => typeof row[key] !== 'string' || row[key].length > 80))) throw new Error();
  const ids = new Set(state.binds.map(action => action.id));
  if (bindings.some(row => !ids.has(row.id)) || new Set(bindings.map(row => row.id)).size !== bindings.length) throw new Error();
  const imported = new Map(bindings.map(row => [row.id, row]));
  const merged = state.binds.map(row => {
    const replacement = imported.get(row.id);
    return replacement ? { id: row.id, keyboard: replacement.keyboard, mouse: replacement.mouse, gamepad: replacement.gamepad } : row;
  });
  const result = await api('/api/binds', { method: 'POST', body: { bindings: merged } });
  if (!result.ok) throw new Error();
  await loadBinds();
  toast('Atalhos importados.', 'ok');
});
document.getElementById('btnImportGraphics').onclick = () => importProfile('graphics-preset', async data => {
  if (!state.presets.some(item => item.id === data.preset)) throw new Error();
  const result = await api('/api/graphics/apply', {
    method: 'POST', body: { preset: data.preset, buildId: document.getElementById('graphicsTargetBuild').value }
  });
  toast(result.ok ? result.message : result.error, result.ok ? 'ok' : 'err');
});

document.getElementById('btnBackupSaves').onclick = async () => {
  const ids = [...document.querySelectorAll('.save-check:checked')].map(el => el.value);
  const label = document.getElementById('saveBackupLabel').value || 'backup';
  const res = await api('/api/saves/backup', { method: 'POST', body: { label: label, ids: ids } });
  toast(res.ok ? res.message : (res.error || 'Falha ao criar o backup.'), res.ok ? 'ok' : 'err');
  if (res.ok) loadSaves();
};

document.getElementById('btnTrimRam').onclick = async () => {
  const res = await api('/api/optimizer/trim', { method: 'POST', body: { browsers: false, launchers: false } });
  toast(res.message, res.ok ? 'ok' : 'err');
  loadOptimizer();
};

document.getElementById('btnTrimAll').onclick = async () => {
  const res = await api('/api/optimizer/trim', { method: 'POST', body: { browsers: true, launchers: true } });
  toast(res.message, res.ok ? 'ok' : 'err');
  loadOptimizer();
};

const warmButtons = ['btnWarmup', 'btnWarmupHome'].map(id => document.getElementById(id));
let warmRunning = false;
let warmBusy = false;
let warmStatusRequest = false, warmTimer;
async function refreshWarmup() {
  if (warmStatusRequest) return;
  if (warmBusy) return;
  warmStatusRequest = true;
  try {
    const id = currentPlayableBuild() || '';
    const result = await api('/api/optimizer/warmup?id=' + encodeURIComponent(id));
    if (warmBusy || (!result.running && id !== (currentPlayableBuild() || ""))) return;
    showCache(result, id, warmRunning);
    warmRunning = result.running;
    document.getElementById('btnPlay').disabled = warmRunning;
    updatePlayButtons();
    warmButtons.forEach(button => {
      button.disabled = warmBusy || warmRunning || !id;
      button.textContent = warmRunning ? 'Compilando…' : 'Pré-compilar pipelines';
    });
    document.getElementById('btnStopWarmup').disabled = !warmRunning;
    if (result.pipelines) renderPipelinePanel(result.pipelines, result);
    else document.getElementById('pipelinePanel').textContent = '';
  } catch (e) { console.error(e); }
  finally { warmStatusRequest = false; clearTimeout(warmTimer); if (warmRunning) warmTimer = setTimeout(refreshWarmup, 1500); }
}
async function startWarmup() {
  const id = currentPlayableBuild();
  if (!id || warmBusy || warmRunning) return;
  warmBusy = true;
  warmButtons.forEach(button => { button.disabled = true; });
  try {
    const result = await api('/api/optimizer/warmup', { method: 'POST', body: { buildId: id } });
    toast(result.ok ? result.message : result.error, result.ok ? 'ok' : 'err');
    if (result.ok) {
      warmRunning = true;
      resetCache();
    }
  } catch { toast('Falha ao iniciar a pré-compilação.', 'err'); }
  finally { warmBusy = false; await refreshWarmup(); }
}
warmButtons.forEach(button => { button.onclick = startWarmup; });
setInterval(() => {
  if (!warmRunning && document.querySelector('#view-optimize.active')) refreshWarmup();
}, 4000);

document.getElementById('btnStopWarmup').onclick = async () => {
  try {
    const res = await api('/api/optimizer/warmup/stop', { method: 'POST' });
    toast(res.ok ? res.message : res.error, res.ok ? 'ok' : 'err');
    await refreshWarmup();
  } catch { toast('Falha ao cancelar a pré-compilação.', 'err'); }
};

/* ------------------------------ boot ------------------------------ */

(async function boot() {
  await loadHome();
  refreshReadiness();
  refreshWarmup();
  await loadBuilds();
  await loadMods();
  await loadLocalMods();
  setInterval(loadHome, 20000);
})();
