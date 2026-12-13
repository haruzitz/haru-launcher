(() => {
  const get = id => document.getElementById(id);
  const dialog = get('gameSetup'), input = get('gameInput'), message = get('gameMessage');
  const matches = get('gameMatches');
  let current = '';
  function open() {
    input.value = current;
    matches.replaceChildren();
    message.textContent = '';
    dialog.showModal();
  }
  get('chooseGame').onclick = open;
  get('gameSkip').onclick = () => dialog.close();
  async function request(action) {
    const buttons = dialog.querySelectorAll('button');
    buttons.forEach(b => b.disabled = true);
    matches.replaceChildren();
    message.textContent = action === 'detect' ? 'Buscando nas pastas mais comuns…' : '';
    try {
      const result = await api('/api/game/'+action,{method:'POST',body:{path:input.value}});
      if (action === 'detect') {
        message.textContent = result.matches.length ? 'Selecione uma pasta para confirmar.' : 'Nenhuma instalação encontrada. Selecione o arquivo manualmente.';
        for(const path of result.matches) {
          const button = document.createElement('button');
          button.className = 'outline-btn small';
          button.textContent = path;
          button.onclick = () => { input.value = path; input.focus(); };
          matches.append(button);
        }
      } else if (action === 'browse') {
        if (result.path) input.value = result.path;
      } else if (result.valid) {
        get('gamePath').textContent = current = result.path;
        dialog.close();
        refreshReadiness();
      } else message.textContent = 'Arquivo game_scarlett_master.exe ausente. Confira a pasta.';
    } catch { message.textContent = 'Não foi possível verificar a pasta. Feche o jogo e tente novamente.'; }
    finally { buttons.forEach(b => b.disabled = false); }
  }
  get('gameBrowse').onclick = () => request('browse');
  get('gameDetect').onclick = () => request('detect');
  get('gameSave').onclick = () => request('location');
  window.addEventListener('six-start',()=>api('/api/game/location').then(data => {
    current = data.path;
    if (data.valid) get('gamePath').textContent = current;
    else if (!dialog.open) open();
  }).catch(open),{once:true});
})();
