## Six Apples Launcher v1.0.45

**English**

Six Apples Launcher's official public repository is now [`haruzitz/six-apples-launcher`](https://github.com/haruzitz/six-apples-launcher) (with automatic GitHub redirects from previous releases and seamless auto-updates) containing the full C# / WebView2 / UI source code, automated regression tests, and signed Windows x64 releases (`SixApplesLauncherSetup.exe`):

- **VIctory Bogdy 8 GB AMD VRAM & Streaming Fix:** Removed forced `BOGDY_MIP_BIAS=-0.5` (+40–60% texture VRAM bloat), aligned `BOGDY_VRAM_TARGET_PCT=88` and `BOGDY_SUBRENDER_WORKERS=6` with `v2.6.0`, and capped `BOGDY_DSTORAGE_WORKERS` (`Environment.ProcessorCount / 2`, 4–8) to stop main-thread CPU starvation and VRAM thrashing hitches.

- **GTA6-Mods.fr Embedded Downloader Fix (`0x8007139F`):** Reuses the launcher's active WebView2 environment (with isolated fallback) so downloading mods directly from GTA6-Mods.fr opens and installs cleanly, plus direct `.luau` script download support.

- **Official Repository Renamed (`haruzitz/six-apples-launcher`):** Updated all repository URLs, installer metadata, auto-updater endpoints, and community links to `haruzitz/six-apples-launcher`.

- **Updated Branding & Official Installer:** Renamed the official Windows x64 installer to `SixApplesLauncherSetup.exe` and cleaned remaining legacy text across the app and docs (with seamless automatic updates from previous versions).

- **Real-Time Live Sync Engine:** Keeps saves, mods, graphics settings, controls, and achievements synchronized automatically across every installed GTA VI PC port.
- **Universal 1-Click Port & Mod Management:** Full support for **BuildWatch**, **PortWatch VI**, **actiVIty**, **Kelvaroq**, and **GTA6-Mods.fr** (`.zip`, split `.zip.001..N`, `.7z`, `.rar`, portable `.exe`, Gitea/Forgejo & HTTP 308 mirrors), plus **"Update all"** batch updates and GitHub API rate-limit fallback.
- **Fast Multi-Threaded Pipeline Pre-Compilation:** Safe hardware-capped shader/pipeline warmup (`Essential`, `Full`, `Shaders-Only`), cross-port discovery list seeding, Kelvaroq CLI support, and live ETA display.
- **VISE v0.7.1 + Deadlock Shield & Crash Doctor:** Upgrades bundled VISE to `v0.7.1`, automatically shields the deadlocking GTA VI `1.0.2.1` native `TASK::IS_PED_IN_WRITHE` (`0xD91829BF21492ADE`), tightens 8 GB GPU VRAM budgets, and adds watchdog deadlock & `0xC00000FD` diagnostics to Crash Doctor.
- **Smart Session Optimizer & Local Achievements:** Discord-safe RAM/Standby cleaner, GPU-tuned presets, and Steam/PS5/Xbox-style achievements with interactive Leonida map (`F7`).

**Português**

O repositório público oficial do Six Apples Launcher agora é [`haruzitz/six-apples-launcher`](https://github.com/haruzitz/six-apples-launcher) (com redirecionamento automático do GitHub e atualização contínua para versões anteriores), reunindo o código-fonte completo em C# / WebView2 / UI, suíte de testes automatizados e instalador Windows x64 assinado (`SixApplesLauncherSetup.exe`):

- **Correção de VRAM & Streaming AMD 8 GB no VIctory Bogdy:** removido `BOGDY_MIP_BIAS=-0.5` (que inflava texturas em +40–60%), alinhado `BOGDY_VRAM_TARGET_PCT=88` e `BOGDY_SUBRENDER_WORKERS=6` com a `v2.6.0`, e limitado `BOGDY_DSTORAGE_WORKERS` (`ProcessorCount / 2`, entre 4 e 8) para evitar sobrecarga de CPU e travamentos de streaming.

- **Correção no Download do GTA6-Mods.fr (`0x8007139F`):** a janela embutida de download agora reutiliza o ambiente WebView2 principal (com fallback isolado) para evitar erro de estado ao baixar mods diretamente do site, além de suporte direto a arquivos `.luau`.

- **Novo Endereço Oficial (`haruzitz/six-apples-launcher`):** atualizados todos os links do repositório, metadados do instalador, endpoints de atualização automática e documentação para `haruzitz/six-apples-launcher`.

- **Instalador Oficial & Marca Atualizada:** o instalador Windows x64 oficial agora se chama `SixApplesLauncherSetup.exe` e todas as referências restantes ao nome antigo foram atualizadas, mantendo atualização automática contínua para versões anteriores.

- **Vínculo em Tempo Real (Live Sync):** mantém saves, mods, gráficos, controles e conquistas sincronizados automaticamente entre todos os ports instalados.
- **Instalador Universal & "Atualizar tudo" em Mods:** suporte completo para **BuildWatch**, **PortWatch VI**, **actiVIty**, **Kelvaroq** e **GTA6-Mods.fr** (`.zip`, `.zip.001..N`, `.7z`, `.rar`, `.exe` portátil e mirrors Gitea), além de botão para atualizar todos os mods com 1 clique e fallback contra `403` do GitHub.
- **Pré-compilação Acelerada de Shaders/Pipelines:** modos `Essencial`, `Completo` e `Só shaders`, limite seguro de threads para AMD/NVIDIA, reaproveitamento seguro de listas entre ports, suporte ao `kelvaroq-cli.exe` e estimativa de tempo (ETA).
- **VISE v0.7.1 + Escudo Anti-Deadlock & Crash Doctor:** runtime VISE `0.7.1`, proteção automática contra travamento na native `TASK::IS_PED_IN_WRITHE` (`0xD91829BF21492ADE`), ajuste de VRAM em placas de 8 GB e diagnósticos completos no Crash Doctor.
