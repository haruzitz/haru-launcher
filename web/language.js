(() => {
  const picker = document.getElementById('launcherLanguage');
  const labels = new Map([
    ...Object.entries({
  "Pasta do jogo": "Game folder",
  "Onde o GTA VI está instalado?": "Where is GTA VI installed?",
  "Selecione o arquivo game_scarlett_master.exe ou cole o caminho da pasta. O Six Apples salva apenas a localização.": "Choose game_scarlett_master.exe or paste its folder path. Six Apples saves only the location.",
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
  "Compila os pipelines registrados em segundo plano. Mantenha o Six Apples aberto.": "Compile recorded pipelines in the background. Keep Six Apples open.",
  "Clancy e LarpCity usam a lista registrada em sessões anteriores. Mantenha o Six Apples aberto até terminar.": "Clancy and LarpCity use pipelines recorded in earlier sessions. Keep Six Apples open until the queue finishes.",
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
    ['Entrar no Discord','Join our Discord'],['Acompanhe as notícias e atualizações do Six Apples.','Stay up to date with Six Apples news and updates.'],
    ['⚙ Preferências','⚙ Preferences'],['Preferências','Preferences'],['Tema','Theme'],['Limpar RAM','Clean RAM'],['Mordidas de maçã','Apple bite clicks'],['Sons dos botões','Button sounds'],['Animações','Animations'],['Modo econômico durante o jogo','Low-power mode while playing'],['Idioma','Language'],['Oceano','Ocean'],['Meia-noite','Midnight'],['Pré-compilar pipelines','Precompile pipelines'],['Compilando…','Compiling…'],
    ['Início', 'Home'], ['Meus mods', 'My mods'], ['Migração', 'Migration'],
    ['Controles', 'Controls'], ['Gráficos', 'Graphics'], ['Otimizar', 'Optimize'],
    ['Recarregar catálogo','Refresh catalog'], ['Atualizar', 'Refresh'], ['Pasta', 'Folder'], ['Jogar', 'Play'], ['Jogar online', 'Play online'],
    ['Ver builds', 'Browse builds'], ['Todas', 'All'], ['Todos', 'All'], ['Destaques Six Apples', 'Six Apples picks'],
    ['Hardware detectado', 'Detected hardware'], ['Dicas de otimização', 'Optimization tips'],
    ['Repositórios e builds', 'Repositories and builds'], ['Todos os fabricantes', 'All GPU vendors'],
    ['Verificar atualizações', 'Check for updates'], ['Benchmark no seu PC', 'Benchmark on your PC'],
    ['Atualizações das builds instaladas', 'Installed build updates'], ['Todas as categorias', 'All categories'],
    ['Instalados', 'Installed'], ['Instalado', 'Installed'], ['Disponíveis', 'Available'],
    ['Qualquer compatibilidade', 'Any compatibility'], ['Novidades não vistas','Unseen mods'], ['Marcar todos como vistos','Mark all as seen'], ['Todas as fontes','All sources'], ['Baixar no site','Download on site'], ['Mais populares', 'Most popular'], ['Em alta','Trending'], ['Recém-atualizados','Recently updated'],
    ['Mais novos','Newest'], ['Mais curtidos','Most liked'], ['Mais estrelas','Most stars'],
    ['Todos os recursos','All features'], ['Com release','Has release'], ['Ativos nos últimos 60 dias','Active in the last 60 days'],
    ['Com captura de tela','Has screenshot'], ['Desenvolvedor verificado','Verified mod developer'],
    ['Compatível com a build selecionada', 'Compatible with the selected build'],
    ['Nome A-Z', 'Name A–Z'], ['Reorganizar pastas', 'Organize folders'], ['Importar mod', 'Import mod'],
    ['Migração e organização', 'Migration and organization'], ['Mapa de pastas', 'Folder map'],
    ['Executar migração', 'Run migration'], ['Origens detectadas', 'Detected sources'],
    ['Plano de migração', 'Migration plan'], ['Organização das pastas', 'Folder layout'], ['Resultado', 'Result'],
    ['Saves e backups', 'Saves and backups'], ['Criar backup', 'Create backup'], ['Arquivos de save', 'Save files'],
    ['Conquistas', 'Achievements'], ['Conquistas locais · Steam Mode', 'Local Achievements · Steam Mode'], ['Ativo nos ports', 'Active on ports'], ['Instalar Local Achievements', 'Install Local Achievements'], ['Todas', 'All'], ['Desbloqueadas', 'Unlocked'], ['Bloqueadas', 'Locked'], ['Em progresso', 'In progress'], ['Revelar secretas', 'Reveal secrets'], ['Salvar e aplicar em todos os ports', 'Save and apply to all ports'],
    ['Teclas', 'Key bindings'],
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
    ['Use o mesmo preset e trecho de jogo em cada build. Aguarde os shaders, jogue por pelo menos 60 segundos e volte ao Six Apples sem fechar o jogo para salvar a medição.', 'Use the same preset and gameplay route for each build. Wait for shaders, play for at least 60 seconds, then return to Six Apples to save the measurement while the game is still open.'],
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
  for(const [key,value] of [
    ["nivel detectado","Detected tier"],
    ["Detectando hardware...","Detecting hardware…"],
    ["baixando atualizacao...","Downloading update…"],
    ["sem repositorio","No repository"],
    ["Jogar com esta","Play this build"],
    ["sem info","No information"],
    ["atualizacao disponivel","Update available"],
    ["erro ao consultar","Check failed"],
    ["Sem dicas no momento.","No tips available."],
    ["Nao foi possivel carregar os repositorios. Sem conexao com os trackers?","Could not load repositories. Check your connection to the trackers."],
    ["Testado em","Tested on"],
    ["Instale uma build com coleta de métricas integrada. A coleta está disponível para o Clancy Larp.","Install a build with integrated metrics. Clancy Larp supports this feature."],
    ["Build medida","Measured build"],
    ["Importar CSV de benchmark","Import benchmark CSV"],
    ["Nao foi possivel carregar o catalogo de mods.","Could not load the mod catalog."],
    ["Imagem indisponível","Image unavailable"],
    ["Nenhum mod instalado ainda.","No mods installed yet."],
    ["Selecione uma build instalada na aba Início para filtrar compatibilidade.","Select an installed build on Home to filter by compatibility."],
    ["Nenhum mod encontrado com esses filtros.","No mods match these filters."],
    ["Nao foi possivel ler os mods locais.","Could not read local mods."],
    ["Nenhum mod local ainda.","No local mods yet."],
    ["para trazer um .zip ou uma pasta, ou rode a migracao para trazer os mods do Six Apples.","to add a ZIP file or folder, or run migration to import your Six Apples mods."],
    ["Nada a migrar: nenhuma origem foi encontrada.","No migration sources found."],
    ["Transferir saves","Transfer saves"],
    ["Nenhuma pasta de save encontrada. O launcher procura em Documents/Rockstar Games.","No saves found under Documents/Rockstar Games."],
    ["Nenhum backup ainda.","No backups yet."],
    ["Nenhum esquema importado ainda. Rode a migracao na aba Migracao.","No layouts imported yet. Open Migration to import them."],
    ["Sem build (usa a pasta de saves)","No build selected (uses the saves folder)"],
    ["Em uso","In use"],
    ["Arquivo de paginacao","Page file"],
    ["Plano de energia","Power plan"],
    ["Nenhum download por aqui ainda.","No downloads yet."],
    ["Não foi possível aplicar este perfil.","Could not apply this profile."],
    ["Perfil do Clancy salvo.","Clancy profile saved."],
    ["Não foi possível acessar o perfil do Clancy.","Could not open the Clancy profile."],
    ["Não foi possível exportar o perfil do Clancy.","Could not export the Clancy profile."],
    ["Placa de video","Graphics card"],
    ["Nucleos / threads","Cores / threads"],
    ["Nao suportado","Unsupported"],
    ["executavel ausente","Missing executable"],
    ["Nao foi possivel atualizar.","Update failed."],
    ["Atualizacao iniciada.","Update started."],
    ["Cole o link do repositorio.","Paste the repository URL."],
    ["Nao foi possivel vincular.","Could not link the repository."],
    ["Repositorio vinculado. Verificando...","Repository linked. Checking for updates…"],
    ["Nao foi possivel desinstalar.","Could not uninstall."],
    ["Build desinstalada.","Build uninstalled."],
    ["Nao foi possivel verificar agora.","Could not check right now."],
    ["Instale um mod de multiplayer para habilitar o modo online","Install a multiplayer mod to enable online play"],
    ["Destaque Six Apples","Six Apples pick"],
    ["Restaurar versão anterior","Restore previous version"],
    ["Trocar os arquivos da build pela versão guardada?","Replace this build with its previous version?"],
    ["Nao foi possivel iniciar o download.","Could not start the download."],
    ["Falha ao buscar a release deste build.","Could not retrieve the build release."],
    ["Aguarde a instalação em andamento.","Wait for the current installation to finish."],
    ["Não foi possível preparar a build.","Could not prepare this build."],
    ["Falha ao buscar a release da build.","Could not retrieve the build release."],
    ["O limite do CSV é de 4 MB.","CSV files must be 4 MB or smaller."],
    ["Não foi possível importar a medição.","Could not import benchmark data."],
    ["Não foi possível concluir a operação do benchmark.","Could not complete the benchmark."],
    ["Benchmark indisponível.","Benchmark unavailable."],
    ["Esse build nao tem link de download direto.","No direct download is available for this build."],
    ["Falha ao iniciar o download.","Could not start the download."],
    ["Selecione um build instalado primeiro.","Select an installed build first."],
    ["Nao foi possivel iniciar o jogo.","Could not start the game."],
    ["Processo do jogo iniciado.","Game process started."],
    ["Diagnóstico indisponível.","Diagnostics unavailable."],
    ["Remover mod","Remove mod"],
    ["Falha ao remover.","Removal failed."],
    ["Sem descricao no catalogo.","No catalog description."],
    ["Falha ao instalar.","Installation failed."],
    ["Mod ativado.","Mod enabled."],
    ["Mod desativado.","Mod disabled."],
    ["mod local","Local mod"],
    ["do catalogo","From catalog"],
    ["Nao foi possivel abrir.","Could not open."],
    ["Nome do mod (opcional):","Mod name (optional)"],
    ["Falha ao importar.","Import failed."],
    ["nao encontrado","Not found"],
    ["Teclas e perfil","Keys and profile"],
    ["Builds e graficos","Builds and graphics"],
    ["ja existe","Already exists"],
    ["Executar migracao","Run migration"],
    ["Vai copiar saves, mods, teclas e configuracoes do Haru Launcher para a organizacao nova. Nada e apagado na origem.","Copy saves, mods, key bindings and settings to the new layout? The original files will be kept."],
    ["Migracao concluida com erros.","Migration finished with errors."],
    ["Migracao concluida.","Migration complete."],
    ["Instale duas builds compatíveis para transferir saves.","Install two compatible builds to transfer saves."],
    ["Escolha duas builds diferentes.","Choose two different builds."],
    ["Abrir pasta do backup","Open backup folder"],
    ["Não foi possível transferir os saves.","Could not transfer saves."],
    ["Restaurar backup","Restore backup"],
    ["Falha ao restaurar.","Restore failed."],
    ["Pressione uma tecla (Esc cancela)","Press a key (Esc to cancel)"],
    ["Clique em um botao do mouse (Esc cancela)","Press a mouse button (Esc to cancel)"],
    ["Pressione um botao do controle (Esc cancela)","Press a controller button (Esc to cancel)"],
    ["Selecione uma acao para recomecar.","Select an action to start over."],
    ["RT ligado","RT on"],
    ["RT desligado","RT off"],
    ["Nao foi possivel aplicar.","Could not apply changes."],
    ["Alto desempenho","High performance"],
    ["A instalação não pôde ser concluída.","Installation could not be completed."],
    ["Download interrompido. Você pode tentar novamente.","Download interrupted. You can try again."],
    ["Nao foi possivel registrar a build.","Could not register the build."],
    ["Atualizando trackers...","Refreshing trackers…"],
    ["Pasta aberta.","Folder opened."],
    ["Nao foi possivel abrir a pasta.","Could not open the folder."],
    ["Não foi possível exportar os atalhos.","Could not export key bindings."],
    ["Falha ao criar o backup.","Could not create a backup."],
    ["Falha ao iniciar a pré-compilação.","Could not start precompilation."],
    ["Falha ao cancelar a pré-compilação.","Could not stop precompilation."],
    ["atualizada","Up to date"],
    ["falhou","Failed"],
    ["Vincular","Link"],
    ["Desinstalar","Uninstall"],
    ["baixando","Downloading"],
    ["instalando","Installing"],
    ["atualizado","Up to date"],
    ["verificado","Verified"],
    ["estimado","Estimated"],
    ["Repositorio","Repository"],
    ["Detalhes","Details"],
    ["Copiados","Copied"],
    ["Ignorados","Skipped"],
    ["Erros","Errors"],
    ["Relatorio","Report"],
    ["sugerido","Suggested"],
    ["Livre","Free"],
    ["Fabricante","Manufacturer"],
    ["Processador","Processor"],
    ["Suportado","Supported"],
    ["Memoria","Memory"],
    ["Disco","Disk"],
    ["Sistema","System"],
    ["pronta","Ready"],
    ["catalogo","Catalog"],
    ["Diversão","Fun"],
    ["Outros","Other"],
    ["ativo","Enabled"],
    ["desativado","Disabled"],
    ["vazio","Empty"],
    ["Equilibrado","Balanced"],
    ["Ligado","On"],
    ["Desligado","Off"],
    ["recomendação com base nos testes publicados","Recommendation based on published test results"],
    ["Build sem executavel proprio","Missing build executable"],
    ["Performance (1080p nativo)","Performance (native 1080p)"],
    ["Alta Qualidade (1440p nativo)","High quality (native 1440p)"],
    ["4K Nativo","Native 4K"],
    ["Mover","Move"],
    ["Olhar","Look"],
    ["Mirar / Interagir","Aim / Interact"],
    ["Pular / Escalar","Jump / Climb"],
    ["Corpo a corpo","Melee"],
    ["Olhar para tras","Look behind"],
    ["Mapa","Map"],
    ["Celular","Phone"],
    ["Objetivo / Minimapa","Objective / Minimap"],
    ["Detonar explosivos","Detonate explosives"],
    ["Pausar","Pause"],
    ["Entrar no veiculo","Enter vehicle"],
    ["Acelerar","Accelerate"],
    ["Frear / Re","Brake / Reverse"],
    ["Dirigir","Steer"],
    ["Buzina","Horn"],
    ["Recarregar","Reload"],
    ["O launcher confere sozinho a release mais recente de cada build (a cada 20 minutos e na abertura). Ao atualizar, os arquivos trocados ficam guardados em","Six Apples checks each build for updates on startup and every 20 minutes. Replaced files are saved in"],
    ["Mods que você fez para uso pessoal ou que vieram de outra fonte. Ficam em","Your own mods and mods from other sources are stored in"],
    [", com o conteudo em",", with their files in"],
    ["Importa o que esta no Haru Launcher (builds, saves, mods e teclas) para a organização nova. Nada e movido ou apagado na origem: a migração so copia.","Copy builds, saves, mods and key bindings into the new layout. The original files stay in place."],
    ["preservados na migração. Sao os atalhos que você ja usava: sensibilidade, WASD/IJKL, mouse e atalhos de menu.","preserved during migration, including sensitivity, WASD/IJKL, mouse and menu shortcuts."],
    ["Pré-compilação iniciada em segundo plano.","Background precompilation started."],
    ["A build ainda não registrou pipelines. Inicie o jogo uma vez para gerar a lista.","No pipelines recorded yet. Start the game once to generate the list."],
    ["Sem modo de pré-compilação confirmado para esta build. Nenhum jogo foi aberto.","This build does not support background precompilation. No game was launched."],
    ["Feche o jogo antes de continuar.","Close the game before continuing."],
    ["Verifique a instalação e a pasta do jogo.","Check the build installation and game folder."],
    ["cancelado","Canceled"],
    ["cancelando","Canceling"],
    ["concluído","Completed"],
    ["Selecionar pasta","Select folder"],
    ["Buscar mods por nome, repositório ou autor","Search mods by name, repository or author"],
    ["Fixe o preset de graficos antes de jogar","Choose a graphics preset before playing"],
    ["Trocar resolucao, sombras ou upscaler invalida os pipelines ja compilados e o jogo recompila tudo de novo. Escolha um preset, jogue com ele e so mude quando sair uma atualizacao do build.","Changing resolution, shadows or upscaling may require pipeline recompilation. Stick to one preset across sessions."],
    ["Nao limpe a pasta de shaders/pipelines","Keep your shader and pipeline cache"],
    ["O cache de pipelines e o que evita o travamento. Apagar essa pasta faz o jogo recompilar tudo na sua frente. O launcher nunca a remove.","Deleting the cache forces the game to compile pipelines again. Six Apples preserves it."],
    ["Pré-compilação em segundo plano","Background precompilation"],
    ["Use a lista registrada pela build.","Use the list recorded by your build."],
    ["Use SSD para o build e o cache","Use an SSD for builds and cache"],
    ["Compilar pipelines em HD Mecanico gera travamentos de varios segundos. Mova o build e a pasta de cache para o SSD.","A mechanical drive can cause stutter. Move the build and cache to an SSD."],
    ["Mantenha o cache no SSD","Keep the cache on your SSD"],
    ["Seu disco ja e SSD: garanta que o build e o cache de pipelines fiquem nele e nao em pastas de rede ou HD externo.","Store your build and cache on your SSD rather than on a network share or external hard drive."],
    ["Feche o que nao for necessario antes de jogar","Close unused apps before playing"],
    ["Mantenha 32 GB ou mais","Keep memory available"],
    ["Sua RAM e suficiente, mas o streaming de texturas ainda compete com o sistema: deixar o launcher fechado durante o jogo ajuda.","Texture streaming competes with other apps for memory. Closing unused apps can help."],
    ["DLSS em modo Quality","DLSS Quality mode"],
    ["FSR 3.1 e o caminho natural","FSR on AMD graphics cards"],
    ["Em placas AMD use FSR no lugar de DLSS: o launcher mantem o preset Performance 1080p com FSR Balanced como padrao.","Try FSR instead of DLSS on AMD. The 1080p Performance preset uses FSR Balanced."],
    ["CPU sem AVX2","AVX2 unavailable"],
    ["Os builds de Xbox Series X exigem AVX2 no processador. Sem ele, o build pode nao inicializar ou rodar muito lento.","Xbox Series X builds require AVX2 and may fail to start without it."],
    ["Desative overlays antes de jogar","Disable overlays before playing"],
    ["Game Bar, Discord e GeForce Overlay competing por GPU causam quedas de quadro. Use a aba Otimizar para desligar o Game Bar.","Game Bar, Discord and GeForce overlays can compete for GPU resources and reduce frame rates."],
    ["Plano de energia Alto Desempenho","High performance power plan"],
    ["O plano 'Equilibrado' reduz o clock da CPU durante o jogo. A aba Otimizar ativa o plano 'Alto Desempenho' com um clique.","Balanced mode can lower CPU clock speeds. Try High performance while playing."]
  ]) labels.set(key,value);
  const normalized = s => s.normalize('NFD').replace(/[\u0300-\u036f]/g,'').replace(/\s+/g,' ').trim().toLowerCase();
  for (const [key,val] of Object.entries({
    'Filtrar builds por fonte':'Filter builds by source','Filtrar compatibilidade':'Filter by compatibility','Ordenar mods':'Sort mods',
    'https://github.com/dono/repo':'https://github.com/owner/repo','Jogo iniciado.':'Game started.','Jogando online.':'Playing online.',
    'Perfil do Clancy atualizado.':'Clancy profile updated.','Perfil desconhecido.':'Unknown profile.',
    'Origem':'Source','Destino':'Destination','Selecionada':'Selected','Instaladas':'Installed','Atualização disponível':'Update available',
    'Falha':'Failure','Dados insuficientes':'Insufficient data','Recomendado':'Recommended','Não instalado':'Not installed',
    'Iniciar':'Start','Nenhum':'None','Sim':'Yes','Não':'No','Usuário':'User','Visitar':'Visit','Presets gráficos':'Graphics presets',
    'Aguardando':'Waiting','Arquivo':'File','Configurações':'Settings','Ação':'Action','Teclado':'Keyboard','Controle':'Controller',
    'Baixando...':'Downloading…','Baixar ZIP':'Download ZIP','Última versão':'Latest version','Selecionado':'Selected','Não disponível':'Unavailable',
    'Versão':'Version','Sem dados':'No data','Não encontrado':'Not found','erro':'Error','Link do repositório':'Repository link',
    'Todos os mods':'All mods','Sem descrição':'No description','Categoria':'Category','Sem categoria':'Uncategorized',
    'Filtros':'Filters','Ordem':'Sort','Nome':'Name','Autor':'Author','Popularidade':'Popularity','Copiar':'Copy','Atalhos':'Key bindings',
    'Teclas':'Keys','Limpar':'Clear','Adicionar':'Add','Usar':'Use','Configurar':'Configure','Salvar':'Save','Restaurar padrão':'Restore defaults',
    'Instalando...':'Installing…','Abrir site':'Open site','Repositório GitHub':'GitHub repository','Versão anterior':'Previous version',
    'Sem atualizações':'No updates','Aguardando o jogo.':'Waiting for the game.','Pronto':'Ready','Atualizando...':'Updating…',
    'Baixar atualização':'Download update','Instalar atualização':'Install update','Pasta de instalação':'Installation folder','Voltar':'Back',
    'Baixar e instalar':'Download and install','Jogar agora':'Play now','Última atividade':'Last activity','Desconhecido':'Unknown',
    'Falha ao iniciar o jogo.':'Could not launch the game.','Perfil salvo.':'Profile saved.','Backup criado.':'Backup created.',
    'Selecione uma build instalada.':'Select an installed build.','Selecione uma build primeiro.':'Select a build first.',
    'Caminho do arquivo ZIP ou da pasta do mod':'Path to the ZIP file or mod folder',
    'Selecione a pasta do jogo com game_scarlett_master.exe antes de iniciar o Clancy.':'Select the folder containing game_scarlett_master.exe before launching Clancy.',
    'Executavel do build nao encontrado.':'Build executable not found.','Aguardando download':'Waiting to download',
    'Pré-compilação em andamento':'Precompilation in progress','Já existe uma pré-compilação em andamento.':'Precompilation is already running.',
    'aguardando log':'Waiting for log','sem fila registrada':'No recorded queue','iniciando':'Starting','compilando':'Compiling','finalizando':'Finishing',
    'fila vazia':'Empty queue','encerrado sem confirmação':'No completion signal','Falha ao verificar atualizações.':'Could not check for updates.'
  })) labels.set(key,val);
  for(const [key,val] of Object.entries({
  "Titulo do jogo (GTA VI Xbox)": "Game files (GTA VI Xbox)",
  "Para GPUs de 4-6 GB de VRAM. Mantém o jogo estável acima de 30 FPS.": "For GPUs with 4–6 GB of VRAM. Targets a stable 30 FPS or higher.",
  "1080p com FSR em modo Balanced. Ponto de partida seguro para RTX 3060 / RX 6700.": "1080p with FSR Balanced. A starting point for RTX 3060 or RX 6700.",
  "1440p com escala interna reduzida. Recomendado para 8-12 GB de VRAM.": "1440p at reduced internal resolution. Recommended for 8–12 GB of VRAM.",
  "Sombras e reflexos altos, 1440p nativo. Para 12 GB+ de VRAM.": "High shadows and reflections at native 1440p. For 12 GB or more of VRAM.",
  "Qualidade máxima com ray tracing. Exige 16 GB de VRAM e CPU de 8 núcleos.": "Maximum quality with ray tracing. Requires 16 GB of VRAM and an eight-core CPU.",
  "RT ligado com DLSS e frame generation. Requer GPU NVIDIA RTX.": "Ray tracing with DLSS and frame generation. Requires an NVIDIA RTX GPU.",
  "Download iniciado. Acompanhe em Downloads.": "Download started. Track progress in Downloads.",
  "Mod removido (backup guardado em backups/mods-removed).": "Mod removed. A backup is stored in backups/mods-removed.",
  "Plano de energia 'Alto Desempenho' ativado.": "High performance power plan enabled.",
  "Arquivo de configurações do jogo não encontrado. Selecione um build instalado ou configure o caminho manualmente.": "Game settings file not found. Select an installed build or set the path manually.",
  "Pasta do titulo. Nao e copiada: o launcher apenas registra o caminho.": "Game folder. Six Apples records its path without copying it.",
  "Nenhuma build instalada.": "No builds installed.",
  "Operação cancelada.": "Operation canceled.",
  "Não foi possível iniciar o download.": "Could not start the download.",
  "Selecione uma build.": "Select a build.",
  "Abra a pasta": "Open the folder",
  "Use": "Use",
  "Clique em": "Click",
  "Encontrado": "Found",
  "Pasta não encontrada.": "Folder not found.",
  "Em andamento": "In progress",
  "Desconhecida": "Unknown",
  "Baixado": "Downloaded",
  "Instalado em": "Installed in",
  "Removido": "Removed",
  "Concluído": "Completed",
  "Nenhum arquivo encontrado.": "No files found.",
  "Builds baixadas e gerenciadas pelo launcher, com perfil, saves e manifestos.": "Managed builds with profiles, saves and manifests.",
  "Pasta de dados auxiliares do launcher; game.json aponta para a instalacao do jogo.": "Game metadata. The game.json file points to your installation.",
  "Mods instalados pelo catalogo do site (PortWatch).": "Mods installed from the PortWatch catalog.",
  "Seus mods pessoais ou instalados de outra fonte.": "Your own mods and mods from other sources.",
  "Saves organized por build.": "Save files organized by build.",
  "Backups em ZIP dos saves.": "ZIP backups of saves.",
  "Teclas, graficos e preferencias do launcher.": "Key bindings, graphics settings and launcher preferences.",
  "Snapshots dos trackers (builds e mods) para funcionar offline.": "Offline snapshots of build and mod catalogs.",
  "Estado interno do launcher (mods instalados, indice de saves, cache do WebView2).": "Internal state, including installed mods, save index and WebView2 cache.",
  "Migracoes, remocoes e snapshots de seguranca.": "Migration, removal and recovery snapshots.",
  "Log do launcher.": "Launcher logs."
})) labels.set(key,val);
  labels.set('Instale o Clancy Larp para editar gráficos e controles.', 'Install Clancy Larp to edit graphics and controls.');
  labels.set('para adicionar um ZIP ou uma pasta.', 'to add a ZIP file or folder.');
  labels.set('Gerenciar build','Manage build');
  labels.set('Ajustes do jogo','Game settings');
  labels.set('Pasta do Six Apples','Six Apples folder');
  labels.set('Build selecionada','Selected build');
  for (const [k, v] of Object.entries({
    'Vínculo em tempo real': 'Real-time Live Sync',
    'Fechar': 'Close',
    'Saves, gráficos, teclas e mods permanecem vinculados entre o jogo, o launcher e todos os ports instalados.': 'Saves, graphics, keys and mods stay linked across the game, launcher and every installed port.',
    'Sincronizar gráficos e saves automaticamente em todos os ports': 'Automatically sync graphics and saves across all ports',
    'Sincronizar tudo agora': 'Sync everything now',
    'Atividade em tempo real': 'Real-time activity',
    'Comunidade ativa na cena': 'Active community',
    'Dar estrela no GitHub': 'Star on GitHub',
    'Ver status ao vivo e vínculo em tempo real': 'View live status and real-time sync',
    'Vínculo ativo': 'Live Sync ready',
    'Entrar no Discord do Six Apples': 'Join Six Apples Discord',
    'Alternar idioma / Switch language': 'Switch language / Alternar idioma',
    'Port em uso': 'Active port',
    'Save ativo': 'Active save',
    'Vínculo': 'Live Sync',
    'Sua placa': 'Your GPU',
    'Trocar port': 'Switch port',
    '📁 Escolher a pasta do jogo': '📁 Choose game folder',
    'Aponte a pasta onde está o seu dump do GTA VI (game_scarlett_master.exe).': 'Point to the folder containing your GTA VI dump (game_scarlett_master.exe).',
    'Port pronto · saves, teclas e mods vinculados automaticamente': 'Port ready · saves, keys and mods linked automatically',
    'Funções padrão vinculadas & acesso rápido': 'Linked built-in features & quick access',
    'Ports instalados neste PC': 'Installed ports on this PC',
    '— clique para alternar (saves, mods e gráficos acompanham sozinhos)': '— click to switch (saves, mods and graphics follow automatically)',
    'em uso': 'in use',
    'vinculada': 'linked',
    'Instale qualquer port: seus saves, teclas, gráficos e mods ativos já entram vinculados automaticamente.': 'Install any port: your saves, keys, graphics and active mods are provisioned automatically.',
    'Mods instalados & vinculados': 'Installed & linked mods',
    'Ative ou desative com um clique — o Six Apples aplica em todos os seus ports automaticamente.': 'Enable or disable in one click — Six Apples applies across all your ports automatically.',
    'Abrir pasta de mods': 'Open mods folder',
    '+ Importar mod': '+ Import mod',
    'Catálogo automático · PortWatch VI': 'Automatic catalog · PortWatch VI',
    'PortWatch VI · instalação automática em 1 clique': 'PortWatch VI · automatic 1-click install',
    'Baixar e ativar': 'Download & enable',
    'Backup automático ao clicar em JOGAR': 'Auto-backup when clicking PLAY',
    'Vinculado em tempo real': 'Real-time linked',
    'Importar ZIP': 'Import ZIP',
    'Nome do backup (opcional)': 'Backup name (optional)',
    'Fazer backup agora': 'Back up now',
    'Save ativo neste momento': 'Currently active save',
    'Presets de saves prontos': 'Ready save presets',
    '1 clique · faz backup do seu save atual antes': '1-click · backs up your current save first',
    'Quem joga neste PC': 'Who plays on this PC',
    '+ Novo jogador': '+ New player',
    'Mais de uma pessoa joga neste PC? Cada perfil guarda seus próprios saves sem misturar, sincronizado em todos os ports.': 'Multiple players on this PC? Each profile keeps its own saves without mixing, synced across all ports.',
    'Pastas & backups salvos': 'Folders & saved backups',
    'Pasta de saves': 'Saves folder',
    'Pasta de backups': 'Backups folder',
    'Ver arquivos brutos por pasta': 'View raw files by folder',
    'RECOMENDADO PARA A SUA PLACA': 'RECOMMENDED FOR YOUR GPU',
    'Verificar meu PC': 'Check my PC',
    'Voltar ao padrão': 'Reset to default',
    'Muda várias opções gráficas de uma vez. Depois você pode refinar cada item abaixo ou apertando F10 dentro do jogo.': 'Changes multiple graphics options at once. Refine individual settings below or press F10 in-game.',
    'QUALIDADE': 'QUALITY',
    'Series X · 60 FPS · Nitidez e sombras altas': 'Series X · 60 FPS · Sharp image & high shadows',
    'EQUILÍBRIO': 'BALANCED',
    'Ajustado pela placa · 40–60 FPS · Upscaler equilibrado': 'Tuned to your GPU · 40–60 FPS · Balanced upscaling',
    'DESEMPENHO': 'PERFORMANCE',
    'Series S · Mais FPS · Menor consumo de VRAM': 'Series S · Higher FPS · Lower VRAM usage',
    'Usar e sincronizar estas configurações em todos os ports (atuais e novos que você instalar)': 'Use and sync these settings across all ports (current and newly installed)',
    'Ajustes principais de imagem e desempenho': 'Core image & performance settings',
    'Jogo ↔ Launcher em tempo real': 'Game ↔ Launcher real-time',
    'Ajustes avançados in-game · Native Settings / F10': 'Advanced in-game settings · Native Settings / F10'
  })) labels.set(k, v);
  const lookup = new Map([...labels].map(([k,v])=>[normalized(k),v]));
  function english(value) {
    const direct = labels.get(value) || lookup.get(normalized(value));
    if (direct) return direct;
    return value.split(' · ').map(p=>lookup.get(normalized(p)) || p
      .replace(/^Build instalada em /,'Build installed in ').replace(/^Preset aplicado em /,'Preset applied to ')
      .replace(/^Backup criado com (\d+) arquivo\(s\)\./,'Backup created with $1 file(s).').replace(/^(\d+) arquivo\(s\) restaurado\(s\)\./,'$1 file(s) restored.')
      .replace(/' removido\. Copia guardada em /,"' removed. Backup saved in ").replace(/' importado\.$/,"' imported.")
      .replace(/^Jogando com: /,'Playing with: ').replace(/ arquivos$/, ' files').replace(/^compatibilidade /,'compatibility ').replace(/^de (\d+ GB)$/, 'of $1')
      .replace(/^Jogar online /,'Play online ').replace(/^Testado em /,'Tested on ').replace(/^Atualizado /i,'Up to date ').replace(/^Selecionada$/i,'Selected')
      .replace(/^Desinstalar /,'Uninstall ').replace(/^Todos os arquivos desta build serao apagados de verdade para liberar espaco /,'Permanently delete all files in this build to free up space ')
      .replace(/\n\nPasta: /,'\n\nFolder: ').replace(/O jogo e os saves desta build nao voltam sozinhos. Continuar\?/,'The game and saves for this build cannot be restored automatically. Continue?')
      .replace(/^Remover "/,'Remove "').replace(/\? (Os arquivos (sao movidos|vao)|O conteudo vai) para backups\/mods-removed.*$/,'? Files will be moved to backups/mods-removed.')
      .replace(/^Restaurar "/,'Restore "').replace(/O estado atual sera salvo antes\./,'The current state will be backed up first.')
      .replace(/^Substituir o perfil de /,'Replace the profile for ').replace(/O perfil anterior será guardado em backup\./,'The previous profile will be backed up.')
      .replace(/^Aplicar o perfil de /,'Apply the profile from ').replace(/^Melhor desempenho medido:/,'Best measured performance:')
      .replace(/^pontuação estimada /,'Estimated score ').replace(/^estabilidade /,'Stability ').replace('FPS médios','average FPS').replace('FPS no P99','P99 FPS')
      .replace(/^pico /,'Peak ').replace(/^Build registrada:/,'Build registered:').replace(/^Download d[eo] /,'Download of ').replace(' iniciado. Arquivo: ',' started. File: ')
      .replace(' iniciado. Ao terminar, extraia na pasta builds.',' started. Extract it into the builds folder when complete.')
      .replace(/^(\d+)% em uso/i,'$1% in use').replace('GB (livre','GB (free').replace('executavel ausente','missing executable')
      .replace(/^Com (\d+) GB de RAM,.*$/,'With $1 GB of RAM, close unused apps to free memory for texture streaming.')
      .replace(/^Com (\d+) GB de VRAM,.*$/,'With $1 GB of VRAM, try Balanced 1440p with DLSS for a balance of clarity and frame rate.')
      .replace(/^falhou · código /,'Failed · code ').replace(/^código /,'Code ').replace(/^Erro: /,'Error: ')
    ).join(' · ');
  }
  const moreEnglish={'Notas originais do autor':'Original author notes','Descrição original do mod':'Original mod description','Multijogador':'Multiplayer','Método de ampliação':'Upscaler','Modo de ampliação':'Upscaling mode'};
  window.haruText = text => picker.value === 'en' ? (Object.hasOwn(moreEnglish,text)?moreEnglish[text]:english(text)) : text;
  const attrs = new WeakMap();
  function attributes(element) {
    if (!element || element.nodeType !== 1) return;
    const saved = attrs.get(element) || {};
    for(const key of ['title','placeholder','aria-label']) {
      const current = element.getAttribute(key);
      if(!current) continue;
      const raw = saved[key]?.rendered === current ? saved[key].raw : current;
      const rendered = window.haruText(raw);
      saved[key] = {raw,rendered};
      if(rendered !== current) element.setAttribute(key,rendered);
    }
    attrs.set(element,saved);
  }
  const originals = new WeakMap();
  function translate(node) {
    if (node.nodeType !== Node.TEXT_NODE || !node.parentElement ||
        node.parentElement.closest('script, style, pre, code, textarea, #nativeSettings, #essentials, #onlineDesk, #quick, #welcome, #tk, #tkEdit, #gameVideo, #launcherLanguage, #gfxQuickRows, #savePresetsGrid, #activeSaveCard, #savePlayersList, #liveSyncSummary, #liveSyncEvents, #liveCommunityPorts, #heroMetaStrip, #optimizerDashboard, #ramPanel')) return;
    const previous = originals.get(node);
    const raw = previous && node.data === previous.rendered ? previous.raw : node.data;
    const rendered = raw.replace(/\S[\s\S]*\S|\S/, window.haruText);
    originals.set(node, { raw, rendered });
    if (node.data !== rendered) node.data = rendered;
  }
  function walk(node) {
    if (node.nodeType === Node.TEXT_NODE) { translate(node); return; }
    attributes(node);
    node.querySelectorAll?.("[title],[placeholder],[aria-label]").forEach(attributes);
    const walker = document.createTreeWalker(node, NodeFilter.SHOW_TEXT);
    while (walker.nextNode()) translate(walker.currentNode);
  }
  function apply() {
    document.documentElement.lang = picker.value;
    walk(document.body);
    window.dispatchEvent(new Event('language-ready'));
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
      if (record.type === 'attributes') attributes(record.target);
      else if (record.type === 'characterData') translate(record.target);
      else record.addedNodes.forEach(walk);
  }).observe(document.body, { subtree: true, childList: true, characterData: true, attributeFilter: ["title","placeholder","aria-label"] });
})();
