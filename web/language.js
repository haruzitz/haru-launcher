(() => {
  const picker = document.getElementById('launcherLanguage');
  const labels = new Map([
    ...Object.entries({
  "Pasta do jogo": "Game folder",
  "Onde o GTA VI está instalado?": "Where is GTA VI installed?",
  "Selecione o arquivo game_scarlett_master.exe ou cole o caminho da pasta. O Haru salva apenas a localização.": "Choose game_scarlett_master.exe or paste its folder path. Haru saves only the location.",
  "Procurar arquivo": "Browse files",
  "Buscar no PC": "Search this PC",
  "Agora não": "Not now",
  "Confirmar pasta": "Confirm folder",
  "Buscando nas pastas mais comuns…": "Searching common game folders…",
  "Selecione uma pasta para confirmar.": "Select a folder to confirm.",
  "Nenhuma instalação encontrada. Selecione o arquivo manualmente.": "No installation found. Choose the file manually.",
  "Arquivo game_scarlett_master.exe ausente. Confira a pasta.": "Could not find game_scarlett_master.exe. Check the folder.",
  "Não foi possível verificar a pasta. Feche o jogo e tente novamente.": "Unable to check the folder. Close the game and try again.",
  "Nenhuma build instalada ainda.": "No builds installed yet.",
  "Vá em": "Go to",
  "para instalar a build recomendada para a sua máquina.": "to install the recommended build for your PC.",
  "Nenhuma build instalada. Vá em Builds para instalar a recomendada.": "No builds installed. Open Builds to install a recommended build.",
  "Vá até Builds para instalar sua primeira build.": "Open Builds to install your first build.",
  "Build recomendada": "Recommended build",
  "carregando": "loading",
  "pasta builds": "builds folder",
  "Memória livre": "Free memory",
  "Cache geral": "Total cache",
  "Atualizar builds e mods": "Refresh builds and mods",
  "Abrir pasta do launcher": "Open launcher folder",
  "Nome, repositório ou autor": "Name, repository or author",
  "Nome do backup": "Backup name",
  "Compila os pipelines registrados em segundo plano. Mantenha o Haru aberto.": "Compile recorded pipelines in the background. Keep Haru open.",
  "Clancy e LarpCity usam a lista registrada em sessões anteriores. Mantenha o Haru aberto até terminar. A estimativa varia com o ritmo da compilação.": "Clancy and LarpCity use pipelines recorded in earlier sessions. Keep Haru open until the queue finishes. Estimates vary with compilation speed.",
  "Catálogo do PortWatch VI. Instalação em um clique, com desinstalação limpa.": "PortWatch VI catalog. One-click installation and clean removal.",
  "Nenhuma build instalada para conferir ainda.": "No installed builds to check.",
  "Nenhum build encontrado para esse filtro.": "No builds match this filter.",
  "Verificando atualizações das builds…": "Checking for build updates…",
  "Instalar e jogar": "Install and play",
  "Melhor para você": "Best for you",
  "Pronta": "Ready",
  "Selecionada": "Selected",
  "Verificar": "Check",
  "Selecionar": "Select",
  "Baixar": "Download",
  "Atualizado": "Up to date",
  "Abrir pasta": "Open folder",
  "Pré-compilação": "Precompilation",
  "aguardando": "waiting",
  "Arquivos": "Files",
  "Última gravação no cache": "Last cache write",
  "sem registro": "not recorded",
  "Cache de pipelines": "Pipeline cache"
}),
    ['⚙ Preferências','⚙ Preferences'],['Preferências','Preferences'],['Tema','Theme'],['Sons dos botões','Button sounds'],['Animações','Animations'],['Idioma','Language'],['Oceano','Ocean'],['Meia-noite','Midnight'],['Pré-compilar pipelines','Precompile pipelines'],['Compilando…','Compiling…'],
    ['Início', 'Home'], ['Meus mods', 'My mods'], ['Migração', 'Migration'],
    ['Controles', 'Controls'], ['Gráficos', 'Graphics'], ['Otimizar', 'Optimize'],
    ['Atualizar', 'Refresh'], ['Pasta', 'Folder'], ['Jogar', 'Play'], ['Jogar online', 'Play online'],
    ['Ver builds', 'Browse builds'], ['Todas', 'All'], ['Todos', 'All'], ['Destaques Haru', 'Haru picks'],
    ['Hardware detectado', 'Detected hardware'], ['Dicas de otimização', 'Optimization tips'],
    ['Repositórios e builds', 'Repositories and builds'], ['Todos os fabricantes', 'All GPU vendors'],
    ['Verificar atualizações', 'Check for updates'], ['Benchmark no seu PC', 'Benchmark on your PC'],
    ['Atualizações das builds instaladas', 'Installed build updates'], ['Todas as categorias', 'All categories'],
    ['Instalados', 'Installed'], ['Instalado', 'Installed'], ['Disponíveis', 'Available'],
    ['Qualquer compatibilidade', 'Any compatibility'], ['Mais populares', 'Most popular'],
    ['Compatível com a build selecionada', 'Compatible with the selected build'],
    ['Nome A-Z', 'Name A–Z'], ['Reorganizar pastas', 'Organize folders'], ['Importar mod', 'Import mod'],
    ['Migração e organização', 'Migration and organization'], ['Mapa de pastas', 'Folder map'],
    ['Executar migração', 'Run migration'], ['Origens detectadas', 'Detected sources'],
    ['Plano de migração', 'Migration plan'], ['Organização das pastas', 'Folder layout'], ['Resultado', 'Result'],
    ['Saves e backups', 'Saves and backups'], ['Criar backup', 'Create backup'], ['Arquivos de save', 'Save files'],
    ['Perfil de controles do Clancy Larp', 'Clancy Larp controls profile'],
    ['Perfil gráfico do Clancy Larp', 'Clancy Larp graphics profile'],
    ['Salvar perfil', 'Save profile'], ['Importar perfil', 'Import profile'], ['Exportar perfil', 'Export profile'],
    ['Importar atalhos', 'Import key bindings'], ['Exportar atalhos', 'Export key bindings'],
    ['Importar preset', 'Import preset'], ['Exportar preset', 'Export preset'], ['Aplicar', 'Apply'],
    ['Esquema de controles', 'Control layout'], ['Ações', 'Actions'], ['Pré-visualização', 'Preview'],
    ['A pé', 'On foot'], ['Em veículo', 'In vehicle'], ['Geral', 'General'],
    ['Esquemas importados (do launcher antigo)', 'Imported layouts (old launcher)'],
    ['Otimização da máquina', 'PC optimization'], ['Memória', 'Memory'], ['Limpar RAM', 'Free RAM'],
    ['Limpar RAM (tudo)', 'Free RAM (all)'], ['Pipelines e shaders', 'Pipelines and shaders'],
    ['Pré-compilar pipelines', 'Precompile pipelines'], ['Parar', 'Stop'], ['Dicas para o seu hardware', 'Tips for your hardware'],
    ['Confirmar', 'Confirm'], ['Cancelar', 'Cancel'], ['Ver no site', 'View website'],
    ['Repositório', 'Repository'], ['Instalar', 'Install'], ['Abrir', 'Open'], ['Desativar', 'Disable'],
    ['Ativar', 'Enable'], ['Remover', 'Remove'], ['Restaurar', 'Restore'], ['Baixar release', 'Download release'],
    ['Console do jogo', 'Game console'], ['Salvar medição', 'Save measurement'], ['Descartar', 'Discard'],
    ['Testar Clancy Larp', 'Benchmark Clancy Larp'], ['Aguardando o jogo.', 'Waiting for the game.'],
    ['Selecione uma build para jogar.', 'Select a build to play.'],
    ['Escolha um preset e aplique antes de entrar no jogo.', 'Choose and apply a preset before launching the game.'],
    ['Builds, mods e pacotes em andamento.', 'Build, mod and package downloads in progress.'],
    ['Candidata a baixar · dados publicados', 'Download candidate · published data'],
    ['Dados insuficientes para recomendar uma build para este PC.', 'Insufficient data to recommend a build for this PC.'],
    ['Pronto para Vice City', 'Ready for Vice City'],
    ['Builds instaladas', 'Installed builds'],
    ['— clique para escolher com qual jogar', '— choose a build to play'],
    ['Consulte cada fonte na ordem publicada. Em Todas, as listas ficam separadas.', 'Browse each source in its published order. All keeps each source in its own section.'],
    ['Clique em uma ação e pressione a tecla, botão do mouse ou controle que quiser usar.', 'Select an action and press the keyboard, mouse or controller button you want to use.'],
    ['Selecione uma ação para configurar.', 'Select an action to configure.'],
    ['Gerencie a memória e prepare os shaders antes de jogar.', 'Manage memory and prepare shaders before playing.'],
    ['Organize, faça backup e restaure seus saves.', 'Organize, back up and restore your saves.'],
    ['Use o mesmo preset e trecho de jogo em cada build. Aguarde os shaders, jogue por pelo menos 60 segundos e volte ao Haru sem fechar o jogo para salvar a medição.', 'Use the same preset and gameplay route for each build. Wait for shaders, play for at least 60 seconds, then return to Haru to save the measurement while the game is still open.'],
    ['São necessárias medições de duas builds para comparar.', 'Measure two builds before comparing results.'],
    ['Resolução', 'Resolution'], ['Limite de FPS', 'FPS cap'], ['Modo do upscaler', 'Upscaling mode'],
    ['Geração de quadros', 'Frame generation'], ['Frente', 'Forward'], ['Trás', 'Back'],
    ['Esquerda', 'Left'], ['Direita', 'Right'], ['Pular', 'Jump'], ['Correr', 'Sprint'],
    ['Agachar', 'Crouch'], ['Entrar no veículo', 'Enter vehicle'], ['Cobertura', 'Cover'],
    ['Roda de armas', 'Weapon wheel'], ['Visão', 'View'], ['Menu', 'Menu'], ['Pausa', 'Pause'],
    ['Atirar', 'Shoot'], ['Mirar', 'Aim'], ['Padrão do jogo', 'Game default'],
    ['Perfil importado.', 'Profile imported.'], ['Atalhos importados.', 'Key bindings imported.'],
    ['Arquivo inválido ou incompatível com esta tela.', 'This file is invalid or incompatible with this page.'],
    ['Arquivos do jogo encontrados', 'Game files found'], ['Arquivos do jogo ausentes', 'Game files missing'],
    ['Executável encontrado', 'Build executable found'], ['Executável ausente', 'Build executable missing'],
    ['DirectX Agility instalado', 'DirectX Agility installed'], ['DirectX Agility ausente', 'DirectX Agility missing']
  ]);
  const originals = new WeakMap();
  function translate(node) {
    if (node.nodeType !== Node.TEXT_NODE || !node.parentElement ||
        node.parentElement.closest('script, style, pre, code, textarea, #launcherLanguage')) return;
    const previous = originals.get(node);
    const raw = previous && node.data === previous.rendered ? previous.raw : node.data;
    const rendered = picker.value === 'en' ? raw.split(' · ').map(part =>
      part.replace(/\S(?:.*\S)?/, value => labels.get(value) || value.replace(/^Jogando com: /,'Playing with: ').replace(/ arquivos$/, ' files').replace(/^compatibilidade /,'compatibility ').replace(/^de (\d+ GB)$/, 'of $1'))).join(' · ') : raw;
    originals.set(node, { raw, rendered });
    if (node.data !== rendered) node.data = rendered;
  }
  function walk(node) {
    if (node.nodeType === Node.TEXT_NODE) { translate(node); return; }
    const walker = document.createTreeWalker(node, NodeFilter.SHOW_TEXT);
    while (walker.nextNode()) translate(walker.currentNode);
  }
  function apply() {
    document.documentElement.lang = picker.value;
    walk(document.body);
    for(const el of document.querySelectorAll('[title],[placeholder]')) {
      for(const key of ['title','placeholder']) if(el.hasAttribute(key)){
        const raw = el.dataset[key] ||= el.getAttribute(key);
        el.setAttribute(key,picker.value==='en' ? labels.get(raw)||raw : raw);
      }
    }
  }
  apply();
  let changed = false;
  picker.onchange = () => {
    changed = true;
    apply();
    fetch('/api/ui/language', { method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ language: picker.value }) }).catch(console.error);
  };
  fetch('/api/ui/language').then(response => response.json()).then(data => {
    if (changed) return;
    picker.value = data.language === 'pt-BR' ? 'pt-BR' : 'en';
    apply();
  }).catch(console.error);
  new MutationObserver(records => {
    for (const record of records)
      if (record.type === 'characterData') translate(record.target);
      else record.addedNodes.forEach(walk);
  }).observe(document.body, { subtree: true, childList: true, characterData: true });
})();
