# Haru Launcher — continuidade para assistentes e mantenedores

## Objetivo e limites

O usuário fala português. O produto é um launcher Windows x64 com inglês inicial e português do Brasil opcional. O nome continua Haru Launcher, com o ícone do Jason e a maçã. A integração de IA no produto não foi solicitada. Não redistribua arquivos do jogo, builds, mods, saves, perfis, tokens, dumps, logs ou caminhos pessoais. Não apague ou mova dados do jogador para testar. Use uma instalação descartável em uma pasta exclusiva. Não rode migração, restauração ou limpeza na instalação real durante testes.

## Arquitetura

- src/Program.cs inicia WinForms com WebView2. src/Server.cs serve web/ e a API local em 127.0.0.1 com porta aleatória. O argumento --headless --port=PORT inicia apenas o servidor.
- src/GameSetup.cs e web/setup.js implementam a primeira abertura. O usuário escolhe game_scarlett_master.exe, cola a pasta ou pede uma busca limitada. A confirmação grava game/game.json. Builds.GameFolder lê o caminho. Não copie o jogo.
- src/Builds.cs, Catalog.cs, Downloads.cs e Updates.cs gerenciam fontes, instalação, rollback e execução. Builds e mods são software de terceiros. Preserve a ordem de cada site. LocalMods.cs, Mods.cs, Saves.cs e Settings.cs gerenciam dados do jogador. Não sobreponha ViceHook de outra build.
- src/Optimizer.cs e PipelineProcess.cs iniciam PRELOAD nativo em desktop separado quando a build permite. Nunca substitua por leituras de disco ou um jogo visível. A fila vem do log. Não exiba previsão de tempo restante. Apenas Clancy foi testado durante parte da fila. Benchmark.cs usa Clancy ou CSV compatível.
- web/index.html, style.css, app.js, appearance.js, language.js e setup.js compõem a interface. Há texto dinâmico ainda em português. Não mude o idioma salvo. AppUpdate.cs verifica o próprio launcher, separado das atualizações de builds.
- build.ps1 enumera explicitamente os arquivos C#. Adicione fontes novas à lista. Ele pode encerrar apenas a instância do Haru desse diretório. Não execute durante um download ou compilação nativa.

## Verificação

1. Confira git status e os arquivos antes de editar. Rode node --check em cada arquivo web/*.js e .\build.ps1. Confirme o carregamento dos recursos Haru.AppIcon e Haru.PublicKey na versão ofuscada.
2. Para gerar pacote de teste, use .\release\package.ps1 -Version 1.0.0 com uma versão de teste distinta das versões publicadas. Requer Windows x64, Windows PowerShell, Node/npm e Inno Setup 6 instalado por usuário. O script obtém Obfuscar e Terser na primeira vez. A pasta .pack contém ferramentas, staging e mapas privados. Não publique seu conteúdo.
3. Teste diretório com espaços, atalho, inicialização limpa em inglês, rejeição de caminho inválido, busca somente após clique, confirmação, persistência de caminho e idioma, e desinstalação preservando saves. Testes locais anteriores usaram Edge com Playwright. Não use mídia pessoal para capturas públicas.

## Publicação e recuperação

- Origin privado https://github.com/haruzitz/haru-launcher-source.git. O clone aninhado distribution/ aponta para https://github.com/haruzitz/haru-launcher.git e contém apenas material público. A documentação bilíngue é mantida em release/public/README.md.
- Apenas nesta máquina e conta de assinatura, o hook local release/hooks/pre-push configurado com git config core.hooksPath release/hooks publica no envio de main. Alterações pelo site, outros clones e branches de trabalho não geram release. Um push da main deve ocorrer só com aprovação de publicação. O hook executa antes da confirmação final do servidor privado. Verifique os dois remotos se um push falhar.
- A versão é incrementada com base em distribution/update.json. O hook chama release/publish.ps1, package.ps1 e sign.ps1. A chave RSA local não exportável do Windows chama-se HaruLauncher-Updates-v1. Apenas a chave pública fica no Git. Nunca substitua a chave automaticamente. Em caso de perda, planeje uma atualização manual com nova cadeia de confiança.
- O workflow público .github/workflows/windows.yml verifica SHA-256 e publica instalador, manifesto e SHA256SUMS no GitHub Releases. Confira o status do workflow, a release latest e os hashes. Antes de repetir um push interrompido confira git -C distribution status e se há commits locais pendentes. Em clone novo, clone o repositório público para distribution e configure o hook somente na máquina com a chave correta.
- A atualização automática exige haru.version na instalação. O aplicativo verifica versões ao abrir e a cada seis horas e pede confirmação. A assinatura do manifesto não equivale a Authenticode. Não há garantia de impedir engenharia reversa. Nunca envie a pasta de trabalho inteira ao repositório público.
- Na entrega inicial foram validados o instalador, atalho, servidor ofuscado, tela de localização em inglês, persistência do português e desinstalação. Ainda é necessário testar uma atualização real entre versões instaladas quando existir uma segunda release e ampliar traduções de mensagens técnicas.

## 1.0.3
- src/Essentials.cs e web/essentials.js gerenciam os mods padrão. A instalação automática no primeiro lançamento offline pode ser desativada no Início. TrueKeys usa a pasta comum do jogo. ScriptHook VI, Native Settings e Controller Icons usam bin da build. Não inclua os pacotes de terceiros no instalador.
- web/keys.js e src/TrueKeys.cs monitoram o perfil. Em src/Mods.cs, a lista de novidades é persistida em state/mods-seen.json. web/app.js consulta as fontes ao abrir e a cada 30 min.
- O monitor em src/Optimizer.cs é iniciado na janela principal. O modo automático é opcional e exige 3 amostras de pressão durante a partida. Não esvazie memória do jogo ou cache de pipelines. web/appearance.js controla áudio e RAM. Inclua os nove arquivos apple-*.mp3 na distribuição.
- Testar partidas longas em hardware real antes de fazer afirmações de desempenho. O fluxo de publicação depende da máquina com a chave local.

## Native Settings e mods essenciais
- A pasta bin de cada build vem do campo `exe` em build.json, e não do nome do executável. Qualquer build registrada recebe os mods padrão; builds sem `exe` válido ficam de fora.
- O Native Settings tem duas edições com o mesmo XML: ScriptHook VI instala em shvi/plugins; VISE instala na pasta plugins ao lado do larp.exe. A edição é escolhida pela presença de VISE.dll na build ou na pasta do jogo, e apenas uma fica instalada por build (o README do mod exige um provedor por instalação).
- O mod verifica o título original e recusa a inicialização quando o host executa imagem modificada. O Clancy roda a cópia patchada de cache/images, então nenhuma edição inicializa ali; o menu F10 do próprio Clancy grava os mesmos INI. Não contorne a verificação nem altere o .asi.
- GET /api/native-settings devolve `state` (installed, active, reason, edition) a partir do log do host, e cada linha traz `available=false` quando a build não tem valor salvo para a chave. Gravação exige a chave existente e o hash atual do arquivo.
- A aba Ajustes do jogo mostra as abas do XML (Display, Graphics, Controller, UI) com busca, filtro por seção e leitura a cada 2,5 s. Alterações do jogo chegam sem recarregar a página; alterações do launcher exigem o jogo fechado e, para linhas com mode="restart", reinício.
- Para testar a interface use playwright-core com channel msedge apontando para o servidor headless; o painel só sincroniza com a aba Ajustes do jogo ativa.
